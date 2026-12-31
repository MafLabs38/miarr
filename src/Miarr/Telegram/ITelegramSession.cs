namespace Miarr.Telegram;

public enum LoginStep
{
    Connected,
    CodeRequired,
    PasswordRequired,
}

public enum ChatKind
{
    User,
    Group,
    Channel,
}

/// <summary>A chat of the account, with what the list shows: its last message and the unread ones.</summary>
public sealed record ChatInfo(long Id, string Title, ChatKind Kind, string? Preview = null, DateTimeOffset? LastAt = null, int Unread = 0);

public sealed record StickerPack(long Id, string Title, int Count);

public sealed record StickerInfo(long Id, string Emoji);

public sealed record IncomingMessage(long ChatId, long SenderId, int MessageId, string Text, bool Outgoing, DateTimeOffset SentAt);

/// <summary>A text message of a chat. Automated: forwarded, sent through or by a bot, or posted in the name of a channel.</summary>
public sealed record HistoryMessage(long SenderId, string SenderName, string Text, bool Automated, DateTimeOffset SentAt);

public enum MediaKind
{
    None,
    Photo,

    /// <summary>A still sticker (image).</summary>
    Sticker,

    /// <summary>A video sticker (webm).</summary>
    VideoSticker,

    /// <summary>A media that is only named: animated sticker, file, voice message...</summary>
    Other,
}

/// <summary>A message as the chat shows it. Label: the emoji of a sticker, or what an unshown media is.</summary>
public sealed record ChatMessage(int Id, long SenderId, string SenderName, string Text, bool Outgoing, bool Automated, DateTimeOffset SentAt, MediaKind Media = MediaKind.None, string? Label = null);

/// <summary>An image or a video sticker of a chat, or a profile photo.</summary>
public sealed record MediaFile(byte[] Content, string ContentType);

/// <summary>One Telegram user account. Nothing outside this folder may use the TL or WTelegram namespaces.</summary>
public interface ITelegramSession : IDisposable
{
    /// <summary>0 until connected.</summary>
    long SelfId { get; }

    string DisplayName { get; }

    /// <summary>Called for every new message, including the ones this account sends.</summary>
    Func<IncomingMessage, Task>? OnMessage { get; set; }

    /// <summary>First call: the phone number. Next calls: the code, then the 2FA password.</summary>
    Task<LoginStep> LoginAsync(string value);

    /// <summary>True when the stored session is still accepted. Never makes Telegram send a code.</summary>
    Task<bool> ResumeAsync() => Task.FromResult(true);

    /// <summary>Throws SessionLostException when Telegram closed the session, anything else when unreachable.</summary>
    Task PingAsync() => Task.CompletedTask;

    Task<IReadOnlyList<ChatInfo>> GetChatsAsync();

    /// <summary>The latest text message of the chat written by someone else, without media, of at least minLength characters.</summary>
    Task<string?> GetLastIncomingTextAsync(long chatId, int minLength);

    /// <summary>The latest messages of the chat, media included, oldest first.</summary>
    Task<IReadOnlyList<ChatMessage>> GetMessagesAsync(long chatId, int limit);

    /// <summary>The photo or sticker of a message returned by GetMessagesAsync, or null.</summary>
    Task<MediaFile?> GetMediaAsync(long chatId, int messageId);

    /// <summary>The small profile photo of a person or chat seen by this account, or null.</summary>
    Task<MediaFile?> GetPhotoAsync(long peerId);

    /// <summary>The latest text messages of the chat, without media, oldest first.</summary>
    async Task<IReadOnlyList<HistoryMessage>> GetHistoryAsync(long chatId, int limit) =>
        (await GetMessagesAsync(chatId, limit))
            .Where(m => m.Media == MediaKind.None && !string.IsNullOrWhiteSpace(m.Text))
            .Select(m => new HistoryMessage(m.SenderId, m.SenderName, m.Text, m.Automated, m.SentAt))
            .ToList();

    /// <summary>Returns the id of the message sent.</summary>
    Task<int> SendTextAsync(long chatId, string text, int replyToMessageId = 0);

    Task SendRandomStickerAsync(long chatId);

    /// <summary>The recent and favourite stickers, then the installed packs.</summary>
    Task<IReadOnlyList<StickerPack>> GetStickerPacksAsync() => Task.FromResult<IReadOnlyList<StickerPack>>([]);

    /// <summary>The stickers of a pack returned by GetStickerPacksAsync.</summary>
    Task<IReadOnlyList<StickerInfo>> GetStickersAsync(long packId) => Task.FromResult<IReadOnlyList<StickerInfo>>([]);

    /// <summary>A still image of a sticker returned by GetStickersAsync, or null.</summary>
    Task<MediaFile?> GetStickerImageAsync(long stickerId) => Task.FromResult<MediaFile?>(null);

    /// <summary>Sends a sticker returned by GetStickersAsync.</summary>
    Task SendStickerAsync(long chatId, long stickerId) => Task.FromException(new TelegramException("Sticker inconnu"));
}

public interface ITelegramSessionFactory
{
    /// <summary>Each account has a main session and a backup one, stored apart.</summary>
    ITelegramSession Create(long botId, int apiId, string apiHash, bool backup = false);

    bool HasBackup(long botId);

    void DeleteSession(long botId, bool backup = false);
}

/// <summary>Telegram refuses further requests for a while (FLOOD_WAIT).</summary>
public sealed class FloodWaitException(int seconds) : Exception($"Telegram demande d'attendre {seconds} secondes")
{
    public int Seconds { get; } = seconds;
}

/// <summary>Telegram no longer accepts the stored session: only a new login brings the account back.</summary>
public sealed class SessionLostException() : Exception("Session fermée par Telegram");

/// <summary>A Telegram error whose message can be shown to the user.</summary>
public sealed class TelegramException(string message) : Exception(message);
