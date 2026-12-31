using System.Collections.Concurrent;
using System.Globalization;
using Miarr.Data;
using Miarr.Llm;
using Miarr.Telegram;

namespace Miarr.Bots;

/// <summary>Makes a connected bot act in a chat. One job runs at a time.</summary>
public sealed class JobRunner(
    JobRepository jobs,
    BotRepository bots,
    PersonaRepository personas,
    ActivityRepository activity,
    BotSupervisor supervisor,
    PersonaResponder responder,
    TimeProvider time,
    ILogger<JobRunner> logger) : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Job id to the last received text it answered: the same message is answered once.</summary>
    private readonly ConcurrentDictionary<long, string> _answered = new();

    /// <summary>Runs the job now. Throws BotNotConnectedException when its bot is not connected.</summary>
    public async Task RunAsync(BotJob job)
    {
        await _gate.WaitAsync();
        try
        {
            await ExecuteAsync(job);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Plans the enabled jobs of the connected bots and runs those that are due.</summary>
    public async Task RunDueAsync()
    {
        await _gate.WaitAsync();
        try
        {
            // Read inside the gate: a previous pass may just have planned them.
            foreach (var job in jobs.GetEnabled())
            {
                await RunIfDueAsync(job);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();

    private async Task RunIfDueAsync(BotJob job)
    {
        try
        {
            if (supervisor.GetConnection(job.BotId).State != nameof(ConnectionState.Connected))
            {
                return;
            }

            if (job.NextRunAt is null)
            {
                jobs.SetRun(job.Id, Format(NextRun(job, time.GetUtcNow())), job.LastRunAt, job.LastError);
            }
            else if (DateTimeOffset.Parse(job.NextRunAt, CultureInfo.InvariantCulture) <= time.GetUtcNow())
            {
                await ExecuteAsync(job);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Scheduled job {JobId} failed", job.Id);
        }
    }

    private async Task ExecuteAsync(BotJob job)
    {
        var runtime = supervisor.GetConnected(job.BotId);
        var bot = bots.Get(job.BotId);
        if (bot is null)
        {
            return;
        }

        string? error;
        try
        {
            error = job.Kind == JobKinds.Sticker
                ? await SendStickerAsync(runtime, job)
                : await ReplyAsync(runtime, bot, job);
        }
        catch (Exception ex)
        {
            // Every failure ends here, so that the job is planned again later instead of retried at once.
            if (ex is not (LlmException or TelegramException or FloodWaitException))
            {
                logger.LogError(ex, "Job {JobId} failed", job.Id);
            }

            error = ex.Message;
        }

        if (error is not null)
        {
            activity.Add(job.BotId, "error", "Job en échec", job.ChatId, error);
        }

        var now = time.GetUtcNow();
        var next = job.Enabled ? Format(NextRun(job, now)) : null;
        jobs.SetRun(job.Id, next, Format(now), error);
    }

    /// <summary>Returns the error to show, or null.</summary>
    private async Task<string?> ReplyAsync(BotRuntime runtime, Bot bot, BotJob job)
    {
        var incoming = await runtime.Session.GetLastIncomingTextAsync(job.ChatId, job.MinMessageLength);
        if (incoming is null || (_answered.TryGetValue(job.Id, out var previous) && previous == incoming))
        {
            activity.Add(bot.Id, "job", "Rien à quoi répondre", job.ChatId);
            return null;
        }

        var persona = bot.PersonaId is { } id ? personas.Get(id) : null;
        if (persona is null)
        {
            return "Aucun persona configuré";
        }

        var reply = await responder.ReplyAsync(persona, incoming, CancellationToken.None);
        if (!await runtime.SendTextAsync(job.ChatId, reply, bot.CommandPrefix))
        {
            return "Envoi refusé (limite atteinte)";
        }

        _answered[job.Id] = incoming;
        activity.Add(bot.Id, "job", reply, job.ChatId);
        return null;
    }

    private async Task<string?> SendStickerAsync(BotRuntime runtime, BotJob job)
    {
        if (!await runtime.SendStickerAsync(job.ChatId))
        {
            return "Envoi refusé (limite atteinte)";
        }

        activity.Add(job.BotId, "job", "Sticker envoyé", job.ChatId);
        return null;
    }

    private static DateTimeOffset NextRun(BotJob job, DateTimeOffset now) =>
        now.AddMinutes(Random.Shared.Next(job.MinMinutes, job.MaxMinutes + 1));

    private static string Format(DateTimeOffset value) => value.ToString("O", CultureInfo.InvariantCulture);
}
