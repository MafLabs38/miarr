using System.Collections.Concurrent;
using Miarr.Data;
using Miarr.Llm;
using Miarr.Telegram;

namespace Miarr.Bots;

/// <summary>What the last turn of an aquarium left. Note: why nothing was said. Error: what failed.</summary>
public sealed record AquariumStatus(DateTimeOffset? NextTurnAt, string? Note, string? Error, DateTimeOffset? NextStickerAt, string? StickerError);

/// <summary>Gives the floor to one bot at a time. One turn runs at a time: there is one model.</summary>
public sealed class AquariumRunner(
    AquariumRepository aquariums,
    BotRepository bots,
    PersonaRepository personas,
    ActivityRepository activity,
    BotSupervisor supervisor,
    PersonaResponder responder,
    TimeProvider time,
    ILogger<AquariumRunner> logger) : IDisposable
{
    private const int HistoryRead = 50;
    private const int MaxReplyTokens = 160;
    private const int Attempts = 3;

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly ConcurrentDictionary<long, AquariumStatus> _status = new();

    public AquariumStatus Status(long id) => _status.GetValueOrDefault(id) ?? new AquariumStatus(null, null, null, null, null);

    /// <summary>Forgets the planned turn: after a change, the next one happens at once.</summary>
    public void Reset(long id) => _status.TryRemove(id, out _);

    /// <summary>Plays one turn now, even when the aquarium is stopped.</summary>
    public async Task RunAsync(long id, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (aquariums.Get(id) is { } aquarium)
            {
                await PlayAsync(aquarium, manual: true, cancellationToken);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Sends one sticker now, even when the aquarium is stopped.</summary>
    public async Task SendStickerNowAsync(long id, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (aquariums.Get(id) is { } aquarium)
            {
                await StickerAsync(aquarium, manual: true);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Plays the turns and sends the stickers that are due.</summary>
    public async Task RunDueAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            foreach (var aquarium in aquariums.GetAll().Where(a => a.Enabled))
            {
                if (Status(aquarium.Id).NextTurnAt is not { } next || next <= time.GetUtcNow())
                {
                    await PlayAsync(aquarium, manual: false, cancellationToken);
                }

                await StickerIfDueAsync(aquarium);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();

    private async Task PlayAsync(Aquarium aquarium, bool manual, CancellationToken cancellationToken)
    {
        var previous = Status(aquarium.Id);
        string? note = null;
        string? error = null;
        try
        {
            note = await TurnAsync(aquarium, manual, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (ex is not (LlmException or TelegramException or FloodWaitException or BotNotConnectedException))
            {
                logger.LogError(ex, "Aquarium {AquariumId} failed", aquarium.Id);
            }

            error = ex.Message;

            LogFailure(aquarium, error, previous.Error);
        }

        var delay = Random.Shared.Next(aquarium.MinSeconds, aquarium.MaxSeconds + 1);
        var next = aquarium.Enabled ? time.GetUtcNow().AddSeconds(delay) : (DateTimeOffset?)null;
        _status[aquarium.Id] = Status(aquarium.Id) with { NextTurnAt = next, Note = note, Error = error };
    }

    private async Task StickerIfDueAsync(Aquarium aquarium)
    {
        if (!aquarium.Stickers)
        {
            return;
        }

        // The first sticker waits too: starting an aquarium must not throw one at once.
        if (Status(aquarium.Id).NextStickerAt is not { } next)
        {
            PlanSticker(aquarium, Status(aquarium.Id).StickerError);
        }
        else if (next <= time.GetUtcNow())
        {
            await StickerAsync(aquarium, manual: false);
        }
    }

    private async Task StickerAsync(Aquarium aquarium, bool manual)
    {
        var previous = Status(aquarium.Id).StickerError;
        string? error = null;
        try
        {
            var members = Members(aquarium);
            if (members.Count == 0)
            {
                error = "Aucun bot connecté avec un persona";
            }
            else if (manual || !await IsWaitingForHumanAsync(aquarium, members))
            {
                var sender = members[Random.Shared.Next(members.Count)];
                if (await sender.Runtime.SendStickerAsync(aquarium.ChatId))
                {
                    activity.Add(sender.Bot.Id, "aquarium", "Sticker envoyé", aquarium.ChatId);
                }
                else
                {
                    error = "Envoi refusé (limite atteinte)";
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (ex is not (TelegramException or FloodWaitException or BotNotConnectedException))
            {
                logger.LogError(ex, "Sticker of aquarium {AquariumId} failed", aquarium.Id);
            }

            error = ex.Message;
            LogFailure(aquarium, error, previous);
        }

        PlanSticker(aquarium, error);
    }

    private void PlanSticker(Aquarium aquarium, string? error)
    {
        var minutes = Random.Shared.Next(aquarium.StickerMinMinutes, aquarium.StickerMaxMinutes + 1);
        var next = aquarium is { Enabled: true, Stickers: true } ? time.GetUtcNow().AddMinutes(minutes) : (DateTimeOffset?)null;
        _status[aquarium.Id] = Status(aquarium.Id) with { NextStickerAt = next, StickerError = error };
    }

    /// <summary>The same failure every turn is logged once.</summary>
    private void LogFailure(Aquarium aquarium, string error, string? previous)
    {
        if (error != previous && aquariums.Members(aquarium.Id) is [var first, ..])
        {
            activity.Add(first, "error", $"Aquarium « {aquarium.Name} » en échec", aquarium.ChatId, error);
        }
    }

    private static async Task<bool> IsWaitingForHumanAsync(Aquarium aquarium, List<Member> members)
    {
        if (aquarium.MaxInRow == 0)
        {
            return false;
        }

        var history = await members[0].Runtime.Session.GetHistoryAsync(aquarium.ChatId, HistoryRead);
        return InRow(history, members) >= aquarium.MaxInRow;
    }

    private static int InRow(IReadOnlyList<HistoryMessage> history, List<Member> members) =>
        history.Where(m => !m.Automated).Reverse().TakeWhile(m => members.Exists(x => x.Participant.UserId == m.SenderId)).Count();

    /// <summary>Returns why nothing was said, or null when a message was sent.</summary>
    private async Task<string?> TurnAsync(Aquarium aquarium, bool manual, CancellationToken cancellationToken)
    {
        var members = Members(aquarium);
        if (members.Count == 0)
        {
            return "Aucun bot connecté avec un persona";
        }

        var participants = members.Select(m => m.Participant).ToList();
        var history = await members[0].Runtime.Session.GetHistoryAsync(aquarium.ChatId, HistoryRead);
        if (!manual && aquarium.MaxInRow > 0 && InRow(history, members) >= aquarium.MaxInRow)
        {
            return "Les bots attendent qu'un humain parle";
        }

        var messages = AquariumTranscript.Select(history, aquarium, participants, members.ConvertAll(m => m.Bot.CommandPrefix));
        var last = messages.Count > 0 ? messages[^1] : null;
        var candidates = members.Where(m => m.Participant.UserId != last?.SenderId).ToList();
        if (candidates.Count == 0)
        {
            return "Le seul bot présent attend une réponse";
        }

        var mentioned = candidates.Where(m => last is not null && AquariumTranscript.Mentions(last.Text, m.Participant.Name)).ToList();
        var pool = mentioned.Count > 0 ? mentioned : candidates;
        var speaker = pool[Random.Shared.Next(pool.Count)];

        var turns = AquariumTranscript.Build(speaker.Persona, aquarium, speaker.Participant, participants, messages);
        var reply = await ReplyAsync(speaker, participants, turns, messages, cancellationToken);
        if (reply is null)
        {
            return "Réplique vide ou répétée, ignorée";
        }

        // The model can take a while: the aquarium may have been stopped meanwhile.
        if (!manual && aquariums.Get(aquarium.Id) is not { Enabled: true })
        {
            return "Arrêté";
        }

        if (!await speaker.Runtime.SendTextAsync(aquarium.ChatId, reply, speaker.Bot.CommandPrefix))
        {
            return "Envoi refusé (limite atteinte)";
        }

        activity.Add(speaker.Bot.Id, "aquarium", reply, aquarium.ChatId);
        return null;
    }

    /// <summary>Asks again when the model repeats itself; null when no attempt gave something to say.</summary>
    private async Task<string?> ReplyAsync(
        Member speaker, List<Participant> participants, IReadOnlyList<ChatTurn> turns, IReadOnlyList<HistoryMessage> messages, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            var raw = await responder.CompleteAsync(speaker.Persona, Math.Min(speaker.Persona.MaxTokens, MaxReplyTokens), turns, cancellationToken);
            var reply = AquariumTranscript.Clean(raw, speaker.Participant, participants.Select(p => p.Name));
            if (reply.Length > 0 && !Repetition.Loops(reply) && !messages.Any(m => m.Text.Equals(reply, StringComparison.OrdinalIgnoreCase)))
            {
                return reply;
            }
        }

        return null;
    }

    private List<Member> Members(Aquarium aquarium)
    {
        var members = new List<Member>();
        foreach (var botId in aquariums.Members(aquarium.Id))
        {
            if (supervisor.GetConnection(botId).State != nameof(ConnectionState.Connected)
                || bots.Get(botId) is not { PersonaId: { } personaId } bot
                || personas.Get(personaId) is not { } persona)
            {
                continue;
            }

            var runtime = supervisor.GetConnected(botId);
            members.Add(new Member(bot, persona, runtime, new Participant(runtime.Session.SelfId, persona.Name)));
        }

        return members;
    }

    private sealed record Member(Bot Bot, Persona Persona, BotRuntime Runtime, Participant Participant);
}
