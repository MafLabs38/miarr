using System.Collections.Concurrent;
using Miarr.Api;
using Miarr.Data;
using Miarr.Telegram;

namespace Miarr.Bots;

/// <summary>One independent Telegram session per bot: a failing bot does not affect the others.</summary>
public sealed class BotSupervisor(
    ITelegramSessionFactory factory,
    BotRepository bots,
    ActivityRepository activity,
    IMessageHandler handler,
    TimeProvider time,
    ILogger<BotSupervisor> logger) : IHostedService
{
    private readonly ConcurrentDictionary<long, BotRuntime> _runtimes = new();
    private readonly Lock _gate = new();

    public ConnectionDto GetConnection(long botId) =>
        _runtimes.TryGetValue(botId, out var runtime)
            ? runtime.ToDto()
            : new ConnectionDto(nameof(ConnectionState.Stopped), null, null, null);

    public async Task<ConnectionDto> ConnectAsync(Bot bot)
    {
        BotRuntime runtime;
        Task login;

        // Two sessions for the same bot would fight over one session file.
        lock (_gate)
        {
            if (_runtimes.TryGetValue(bot.Id, out var existing))
            {
                if (existing.State is ConnectionState.Connected or ConnectionState.Connecting)
                {
                    return existing.ToDto();
                }

                Disconnect(bot.Id);
            }

            runtime = new BotRuntime(bot.Id, factory.Create(bot.Id, bot.ApiId, bot.ApiHash), time);
            runtime.Session.OnMessage = message => HandleSafelyAsync(runtime, message);
            _runtimes[bot.Id] = runtime;
            login = runtime.ConnectAsync(bot.PhoneNumber);
        }

        await login;
        if (runtime.State == ConnectionState.Connected)
        {
            activity.Add(bot.Id, "connect", "Connecté");
        }

        return runtime.ToDto();
    }

    public async Task<ConnectionDto> LoginAsync(long botId, string value)
    {
        if (!_runtimes.TryGetValue(botId, out var runtime))
        {
            throw new BotNotConnectedException();
        }

        var wasConnected = runtime.State == ConnectionState.Connected;
        await runtime.LoginAsync(value);
        if (!wasConnected && runtime.State == ConnectionState.Connected)
        {
            activity.Add(botId, "connect", "Connecté");
        }

        return runtime.ToDto();
    }

    public ConnectionDto Disconnect(long botId)
    {
        if (_runtimes.TryRemove(botId, out var runtime))
        {
            runtime.Dispose();
        }

        return GetConnection(botId);
    }

    /// <summary>Disconnects and erases the stored sessions: the next connection asks for a code again.</summary>
    public void Forget(long botId)
    {
        Disconnect(botId);
        factory.DeleteSession(botId);
        factory.DeleteSession(botId, backup: true);
    }

    /// <summary>Opens a new session for the bot, keeping or erasing the stored main one.</summary>
    public Task<ConnectionDto> ReopenAsync(Bot bot, bool eraseSession)
    {
        Disconnect(bot.Id);
        if (eraseSession)
        {
            factory.DeleteSession(bot.Id);
        }

        return ConnectAsync(bot);
    }

    /// <summary>Null when the bot was never connected, or was disconnected by the user.</summary>
    public BotRuntime? Find(long botId) => _runtimes.GetValueOrDefault(botId);

    public bool HasBackup(long botId) => factory.HasBackup(botId);

    public void DropBackup(long botId) => factory.DeleteSession(botId, backup: true);

    public BotRuntime GetConnected(long botId) =>
        _runtimes.TryGetValue(botId, out var runtime) && runtime.State == ConnectionState.Connected
            ? runtime
            : throw new BotNotConnectedException();

    public async Task AutoConnectAsync()
    {
        foreach (var bot in bots.GetAll().Where(b => b.AutoConnect))
        {
            try
            {
                await ConnectAsync(bot);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Auto connect failed for bot {BotId}", bot.Id);
            }
        }
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _ = AutoConnectAsync(); // the site must not wait for Telegram
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        foreach (var botId in _runtimes.Keys)
        {
            Disconnect(botId);
        }

        return Task.CompletedTask;
    }

    private async Task HandleSafelyAsync(BotRuntime runtime, IncomingMessage message)
    {
        try
        {
            await handler.HandleAsync(runtime, message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Message not handled for bot {BotId}", runtime.BotId);
            activity.Add(runtime.BotId, "error", "Message non traité", message.ChatId, ex.Message);
        }
    }
}
