using Miarr.Api;

namespace Miarr.Telegram;

/// <summary>Fake session: a login state machine plus a fixed set of chats, no network involved.</summary>
public sealed class FakeTelegramSession : ITelegramSession
{
    private static readonly ChatInfo[] Chats =
    [
        new(2001, "Alice", ChatKind.User),
        new(3001, "Groupe de test", ChatKind.Group),
        new(4001, "Canal de test", ChatKind.Channel),
    ];

    // Ids above what a JavaScript number holds, like the real ones.
    private static readonly StickerInfo[] FakeStickers =
        [new(9_000_000_000_000_000_011, "😎"), new(9_000_000_000_000_000_012, "🔥")];

    private readonly long _botId;
    private readonly string _witnessPath;
    private readonly FakeTelegramHub _hub;
    private readonly bool _backup;
    private LoginStep _step;
    private string _phone = "";
    private bool _phoneEntered;

    internal FakeTelegramSession(long botId, string witnessPath, FakeTelegramHub hub, bool backup)
    {
        _backup = backup;
        _botId = botId;
        _witnessPath = witnessPath;
        _hub = hub;
        _step = LoginStep.CodeRequired;
    }

    public Func<IncomingMessage, Task>? OnMessage { get; set; }

    public long SelfId => _step == LoginStep.Connected ? 1000 + _botId : 0;

    public string DisplayName => $"Compte simulé {_botId}";

    public Task<LoginStep> LoginAsync(string value)
    {
        switch (_step)
        {
            case LoginStep.Connected:
                break;
            case LoginStep.CodeRequired:
                if (!_phoneEntered)
                {
                    _phone = value;
                    _phoneEntered = true;
                    if (File.Exists(_witnessPath))
                    {
                        Connect();
                    }
                    else
                    {
                        _hub.RecordLoginCode(_botId);
                    }

                    break;
                }

                if (value == "12345")
                {
                    if (_phone.EndsWith("99", StringComparison.Ordinal))
                    {
                        _step = LoginStep.PasswordRequired;
                    }
                    else
                    {
                        Connect();
                    }
                }
                else
                {
                    throw new TelegramException("Code incorrect");
                }

                break;
            case LoginStep.PasswordRequired:
                if (value != "secret")
                {
                    throw new TelegramException("Mot de passe incorrect");
                }

                Connect();
                break;
        }

        return Task.FromResult(_step);
    }

    public Task<bool> ResumeAsync()
    {
        if (!File.Exists(_witnessPath))
        {
            return Task.FromResult(false);
        }

        _step = LoginStep.Connected;
        return Task.FromResult(true);
    }

    /// <summary>A deleted witness file stands for a session closed by Telegram.</summary>
    public Task PingAsync() =>
        _step == LoginStep.Connected && !File.Exists(_witnessPath)
            ? Task.FromException(new SessionLostException())
            : Task.CompletedTask;

    public Task<IReadOnlyList<ChatInfo>> GetChatsAsync() =>
        Task.FromResult<IReadOnlyList<ChatInfo>>(Chats.Select(WithLastMessage).ToList());

    public Task<string?> GetLastIncomingTextAsync(long chatId, int minLength)
    {
        var injected = _hub.LastIncoming(_botId, chatId);
        if (injected is not null && injected.Length >= minLength)
        {
            return Task.FromResult<string?>(injected);
        }

        if (chatId == 2001 && injected is null)
        {
            return Task.FromResult<string?>("Salut, comment vas-tu aujourd'hui ?");
        }

        return Task.FromResult<string?>(null);
    }

    public Task<IReadOnlyList<ChatMessage>> GetMessagesAsync(long chatId, int limit) =>
        Task.FromResult(_hub.History(_botId, chatId, limit));

    public Task<MediaFile?> GetMediaAsync(long chatId, int messageId) => Task.FromResult<MediaFile?>(null);

    public Task<MediaFile?> GetPhotoAsync(long peerId) => Task.FromResult<MediaFile?>(null);

    public Task<int> SendTextAsync(long chatId, string text, int replyToMessageId = 0)
    {
        if (Chats.All(chat => chat.Id != chatId))
        {
            throw new TelegramException($"Chat inconnu : {chatId}");
        }

        _hub.RecordSent(_botId, new SentDto(chatId, text, false));
        var id = _hub.NextMessageId();
        _hub.RecordHistory(_botId, chatId, new ChatMessage(id, SelfId, DisplayName, text, false, false, _hub.Now));
        return Task.FromResult(id);
    }

    public Task SendRandomStickerAsync(long chatId)
    {
        _hub.RecordSent(_botId, new SentDto(chatId, "", true));
        _hub.RecordHistory(_botId, chatId, new ChatMessage(_hub.NextMessageId(), SelfId, DisplayName, "", false, false, _hub.Now, MediaKind.Other, "🙂"));
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<StickerPack>> GetStickerPacksAsync() =>
        Task.FromResult<IReadOnlyList<StickerPack>>([new StickerPack(9_000_000_000_000_000_001, "Pack simulé", FakeStickers.Length)]);

    public Task<IReadOnlyList<StickerInfo>> GetStickersAsync(long packId) =>
        Task.FromResult<IReadOnlyList<StickerInfo>>(FakeStickers);

    public Task SendStickerAsync(long chatId, long stickerId)
    {
        var sticker = Array.Find(FakeStickers, s => s.Id == stickerId) ?? throw new TelegramException("Sticker inconnu");
        _hub.RecordSent(_botId, new SentDto(chatId, sticker.Emoji, true));
        _hub.RecordHistory(_botId, chatId, new ChatMessage(_hub.NextMessageId(), SelfId, DisplayName, "", false, false, _hub.Now, MediaKind.Other, sticker.Emoji));
        return Task.CompletedTask;
    }

    public void Dispose() => _hub.Detach(_botId, this);

    private ChatInfo WithLastMessage(ChatInfo chat)
    {
        if (_hub.History(_botId, chat.Id, 1) is not [var last])
        {
            return chat;
        }

        return chat with { Preview = last.Text.Length > 0 ? last.Text : last.Label, LastAt = last.SentAt };
    }

    private void Connect()
    {
        File.WriteAllText(_witnessPath, _phone);
        _step = LoginStep.Connected;
        if (!_backup)
        {
            _hub.Attach(_botId, this);
        }
    }
}
