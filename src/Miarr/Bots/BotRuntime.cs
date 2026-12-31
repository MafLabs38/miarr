using Miarr.Api;
using Miarr.Telegram;

namespace Miarr.Bots;

/// <summary>One Telegram account at run time: the login steps, then the rate limited sends.</summary>
public sealed class BotRuntime(long botId, ITelegramSession session, TimeProvider time) : IDisposable
{
    private const int MaxSendsPerMinute = 20;
    private const int OwnMessagesKept = 100;

    private readonly SemaphoreSlim _loginGate = new(1, 1);
    private readonly Lock _sendGate = new();
    private readonly Queue<DateTimeOffset> _recentSends = new();
    private readonly Queue<(long ChatId, int MessageId)> _ownMessages = new();
    private DateTimeOffset _mutedUntil;

    public long BotId { get; } = botId;

    public ITelegramSession Session { get; } = session;

    public ConnectionState State { get; private set; } = ConnectionState.Stopped;

    public string? Error { get; private set; }

    /// <summary>When Telegram was last asked to send a code.</summary>
    public DateTimeOffset CodeRequestedAt { get; private set; }

    public ConnectionDto ToDto()
    {
        var connected = State == ConnectionState.Connected;
        return new ConnectionDto(State.ToString(), connected ? Session.DisplayName : null, connected ? Session.SelfId : null, Error);
    }

    /// <summary>First step: the phone number.</summary>
    public Task ConnectAsync(string phoneNumber) => StepAsync(phoneNumber, isCodeOrPassword: false);

    /// <summary>Next steps: the code, then the 2FA password.</summary>
    public Task LoginAsync(string value) => StepAsync(value, isCodeOrPassword: true);

    /// <summary>False when nothing was sent: empty text, or rate limit reached.</summary>
    public async Task<bool> SendTextAsync(long chatId, string text, string commandPrefix, int replyToMessageId = 0)
    {
        EnsureConnected();

        // A bot must never trigger its own commands.
        while (commandPrefix.Length > 0 && text.StartsWith(commandPrefix, StringComparison.Ordinal))
        {
            text = text[commandPrefix.Length..];
        }

        if (string.IsNullOrWhiteSpace(text) || !TryReserveSend())
        {
            return false;
        }

        var id = await MuteOnFloodAsync(() => Session.SendTextAsync(chatId, text, replyToMessageId));
        lock (_sendGate)
        {
            _ownMessages.Enqueue((chatId, id));
            while (_ownMessages.Count > OwnMessagesKept)
            {
                _ownMessages.Dequeue();
            }
        }

        return true;
    }

    /// <summary>A sticker of the account: the given one, else one at random. False when the rate limit is reached.</summary>
    public async Task<bool> SendStickerAsync(long chatId, long? stickerId = null)
    {
        EnsureConnected();
        if (!TryReserveSend())
        {
            return false;
        }

        await MuteOnFloodAsync(async () =>
        {
            await (stickerId is { } id ? Session.SendStickerAsync(chatId, id) : Session.SendRandomStickerAsync(chatId));
            return true;
        });
        return true;
    }

    /// <summary>The pair, not the id alone: each Telegram channel numbers its own messages.</summary>
    public bool IsOwnMessage(long chatId, int messageId)
    {
        lock (_sendGate)
        {
            return _ownMessages.Contains((chatId, messageId));
        }
    }

    public void Dispose()
    {
        Session.Dispose();

        // A login may still be waiting for Telegram: it releases the gate afterwards, so only try to take it.
        if (_loginGate.Wait(0))
        {
            _loginGate.Dispose();
        }
    }

    private async Task StepAsync(string value, bool isCodeOrPassword)
    {
        await _loginGate.WaitAsync();
        try
        {
            if (isCodeOrPassword && State is not (ConnectionState.CodeRequired or ConnectionState.PasswordRequired))
            {
                return;
            }

            if (!isCodeOrPassword)
            {
                State = ConnectionState.Connecting;
            }

            var requestedAt = time.GetUtcNow();
            var step = await Session.LoginAsync(value);
            if (!isCodeOrPassword)
            {
                CodeRequestedAt = requestedAt;
            }

            State = step switch
            {
                LoginStep.Connected => ConnectionState.Connected,
                LoginStep.CodeRequired => ConnectionState.CodeRequired,
                _ => ConnectionState.PasswordRequired,
            };
            Error = null;
        }
        catch (TelegramException ex) when (isCodeOrPassword)
        {
            Error = ex.Message; // wrong code or password: stay on the same step
        }
        catch (Exception ex)
        {
            State = ConnectionState.Error;
            Error = ex.Message;
        }
        finally
        {
            _loginGate.Release();
        }
    }

    private void EnsureConnected()
    {
        if (State != ConnectionState.Connected)
        {
            throw new BotNotConnectedException();
        }
    }

    private bool TryReserveSend()
    {
        lock (_sendGate)
        {
            var now = time.GetUtcNow();
            while (_recentSends.Count > 0 && now - _recentSends.Peek() >= TimeSpan.FromSeconds(60))
            {
                _recentSends.Dequeue();
            }

            if (now < _mutedUntil || _recentSends.Count >= MaxSendsPerMinute)
            {
                return false;
            }

            _recentSends.Enqueue(now);
            return true;
        }
    }

    private async Task<T> MuteOnFloodAsync<T>(Func<Task<T>> send)
    {
        try
        {
            return await send();
        }
        catch (FloodWaitException ex)
        {
            _mutedUntil = time.GetUtcNow().AddSeconds(ex.Seconds);
            throw;
        }
    }
}
