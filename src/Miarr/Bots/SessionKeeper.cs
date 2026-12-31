using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using Miarr.Api;
using Miarr.Data;
using Miarr.Telegram;

namespace Miarr.Bots;

/// <summary>
/// Keeps the accounts connected without anyone typing a code: each account gets a second session,
/// and whichever one is alive receives the login code asked for the other.
/// Every automatic login is limited in frequency: asking Telegram for codes in a loop gets an account blocked.
/// </summary>
public sealed partial class SessionKeeper(
    ITelegramSessionFactory factory,
    BotSupervisor supervisor,
    BotRepository bots,
    ActivityRepository activity,
    TimeProvider time,
    ILogger<SessionKeeper> logger) : IDisposable
{
    private const long TelegramServiceChat = 777000;
    private const int CodeReadAttempts = 15;
    private const int FailuresBeforeReopen = 3;

    private static readonly TimeSpan CodeReadDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ClockTolerance = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan NewSessionDelay = TimeSpan.FromHours(1);
    private static readonly TimeSpan BackupCheckDelay = TimeSpan.FromHours(24);

    private readonly ConcurrentDictionary<long, Watch> _watches = new();

    // A tick and a check asked from the screen must not open the same session file together.
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>What is remembered about one account between two ticks.</summary>
    private sealed class Watch
    {
        public int Failures { get; set; }

        public DateTimeOffset NextRetry { get; set; }

        public DateTimeOffset NextNewSession { get; set; }

        public DateTimeOffset NextBackupCheck { get; set; }

        public DateTimeOffset? CheckedAt { get; set; }

        public DateTimeOffset? BackupCheckedAt { get; set; }

        /// <summary>The code request already answered: a code is tried once.</summary>
        public DateTimeOffset AnsweredRequest { get; set; }
    }

    [GeneratedRegex(@"(?<!\d)\d{5,6}(?!\d)")]
    private static partial Regex CodeRegex();

    public async Task TickAsync()
    {
        foreach (var bot in bots.GetAll())
        {
            await KeepSafelyAsync(bot);
        }
    }

    /// <summary>Checks one account at once, its backup included.</summary>
    public Task CheckNowAsync(Bot bot)
    {
        _watches.GetOrAdd(bot.Id, _ => new Watch()).NextBackupCheck = default;
        return KeepSafelyAsync(bot);
    }

    public SessionsDto Describe(Bot bot)
    {
        var watch = _watches.GetValueOrDefault(bot.Id);
        return new SessionsDto(
            bot.KeepBackup,
            factory.HasBackup(bot.Id),
            watch?.CheckedAt?.ToString("O", CultureInfo.InvariantCulture),
            watch?.BackupCheckedAt?.ToString("O", CultureInfo.InvariantCulture));
    }

    public void Dispose() => _gate.Dispose();

    private async Task KeepSafelyAsync(Bot bot)
    {
        await _gate.WaitAsync();
        try
        {
            await KeepAsync(bot);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Session keeping failed for bot {BotId}", bot.Id);
            activity.Add(bot.Id, "error", "Reconnexion automatique", error: ex.Message);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task KeepAsync(Bot bot)
    {
        var watch = _watches.GetOrAdd(bot.Id, _ => new Watch());
        var runtime = supervisor.Find(bot.Id);
        switch (runtime?.State)
        {
            case ConnectionState.Connected:
                await CheckAsync(bot, runtime, watch);
                break;
            case ConnectionState.CodeRequired:
                await AnswerCodeAsync(bot, runtime, watch);
                break;
            case ConnectionState.Error when bot.AutoConnect && time.GetUtcNow() >= watch.NextRetry:
                watch.NextRetry = time.GetUtcNow() + RetryDelay;
                await supervisor.ConnectAsync(bot);
                break;
        }
    }

    private async Task CheckAsync(Bot bot, BotRuntime runtime, Watch watch)
    {
        try
        {
            await runtime.Session.PingAsync();
            watch.Failures = 0;
            watch.CheckedAt = time.GetUtcNow();
        }
        catch (SessionLostException ex)
        {
            await ReplaceLostSessionAsync(bot, watch, ex.Message);
            return;
        }
        catch (Exception ex)
        {
            if (++watch.Failures >= FailuresBeforeReopen)
            {
                watch.Failures = 0;
                activity.Add(bot.Id, "error", "Connexion perdue, nouvelle tentative", error: ex.Message);
                await supervisor.ReopenAsync(bot, eraseSession: false);
            }

            return;
        }

        if (bot.KeepBackup)
        {
            await KeepBackupAsync(bot, runtime, watch);
        }
    }

    private async Task ReplaceLostSessionAsync(Bot bot, Watch watch, string reason)
    {
        activity.Add(bot.Id, "error", reason);
        if (time.GetUtcNow() < watch.NextNewSession)
        {
            // Closed twice in a short time: someone wants it closed, leave it to the user.
            supervisor.Disconnect(bot.Id);
            return;
        }

        watch.NextNewSession = time.GetUtcNow() + NewSessionDelay;
        await supervisor.ReopenAsync(bot, eraseSession: true);
        if (supervisor.Find(bot.Id) is { State: ConnectionState.CodeRequired } runtime)
        {
            await AnswerCodeAsync(bot, runtime, watch);
        }
    }

    /// <summary>Reads the code with the backup session and types it in place of the user.</summary>
    private async Task AnswerCodeAsync(Bot bot, BotRuntime runtime, Watch watch)
    {
        if (!bot.KeepBackup || !factory.HasBackup(bot.Id) || watch.AnsweredRequest == runtime.CodeRequestedAt)
        {
            return;
        }

        watch.AnsweredRequest = runtime.CodeRequestedAt;
        string? code = null;
        var alive = false;
        using (var backup = factory.Create(bot.Id, bot.ApiId, bot.ApiHash, backup: true))
        {
            alive = await backup.ResumeAsync();
            if (alive)
            {
                code = await ReadCodeAsync(backup, runtime.CodeRequestedAt);
            }
        }

        if (!alive)
        {
            factory.DeleteSession(bot.Id, backup: true);
        }

        if (code is null)
        {
            activity.Add(bot.Id, "error", "Code à saisir : la session de secours n'a pas pu le lire");
            return;
        }

        var connection = await supervisor.LoginAsync(bot.Id, code);
        if (connection.State == nameof(ConnectionState.Connected))
        {
            activity.Add(bot.Id, "connect", "Reconnecté automatiquement");
        }
        else if (connection.State == nameof(ConnectionState.PasswordRequired))
        {
            activity.Add(bot.Id, "error", "Mot de passe à deux facteurs à saisir pour finir la reconnexion");
        }
    }

    /// <summary>Creates the backup session, or checks once a day that it still works (which also keeps it in use).</summary>
    private async Task KeepBackupAsync(Bot bot, BotRuntime runtime, Watch watch)
    {
        if (time.GetUtcNow() < watch.NextBackupCheck)
        {
            return;
        }

        watch.NextBackupCheck = time.GetUtcNow() + BackupCheckDelay;
        if (factory.HasBackup(bot.Id))
        {
            bool alive;
            using (var existing = factory.Create(bot.Id, bot.ApiId, bot.ApiHash, backup: true))
            {
                alive = await existing.ResumeAsync();
            }

            if (alive)
            {
                watch.BackupCheckedAt = time.GetUtcNow();
            }
            else
            {
                factory.DeleteSession(bot.Id, backup: true);
                watch.NextBackupCheck = default; // created again at the next tick
            }

            return;
        }

        if (await CreateBackupAsync(bot, runtime))
        {
            watch.BackupCheckedAt = time.GetUtcNow();
        }
    }

    private async Task<bool> CreateBackupAsync(Bot bot, BotRuntime runtime)
    {
        var step = LoginStep.CodeRequired;
        try
        {
            using var backup = factory.Create(bot.Id, bot.ApiId, bot.ApiHash, backup: true);
            var requestedAt = time.GetUtcNow();
            step = await backup.LoginAsync(bot.PhoneNumber);
            if (step == LoginStep.CodeRequired && await ReadCodeAsync(runtime.Session, requestedAt) is { } code)
            {
                step = await backup.LoginAsync(code);
            }
        }
        finally
        {
            // A half open session would later pass for a backup.
            if (step != LoginStep.Connected)
            {
                factory.DeleteSession(bot.Id, backup: true);
            }
        }

        if (step == LoginStep.Connected)
        {
            activity.Add(bot.Id, "connect", "Session de secours créée");
        }
        else
        {
            activity.Add(bot.Id, "error", step == LoginStep.PasswordRequired
                ? "Pas de session de secours : ce compte a un mot de passe à deux facteurs"
                : "Pas de session de secours : le code n'est pas arrivé");
        }

        return step == LoginStep.Connected;
    }

    /// <summary>The latest code Telegram sent to the account since the request, or null.</summary>
    private async Task<string?> ReadCodeAsync(ITelegramSession reader, DateTimeOffset requestedAt)
    {
        for (var attempt = 0; attempt < CodeReadAttempts; attempt++)
        {
            var messages = await reader.GetMessagesAsync(TelegramServiceChat, 5);
            var code = messages
                .Where(m => m.SentAt >= requestedAt - ClockTolerance && m.Text.Contains("code", StringComparison.OrdinalIgnoreCase))
                .Reverse()
                .Select(m => CodeRegex().Match(m.Text))
                .FirstOrDefault(match => match.Success);
            if (code is not null)
            {
                return code.Value;
            }

            await Task.Delay(CodeReadDelay, time);
        }

        return null;
    }
}
