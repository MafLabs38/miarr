using System.Collections.Concurrent;
using TL;

namespace Miarr.Telegram;

internal sealed class WTelegramSession : ITelegramSession
{
    private readonly WTelegram.Client _client;
    private readonly ConcurrentDictionary<long, InputPeer> _peers = new();

    // What the last reads showed: needed to download a media or a profile photo afterwards.
    private readonly ConcurrentDictionary<(long ChatId, int MessageId), MessageMedia> _media = new();
    private readonly ConcurrentDictionary<long, IPeerInfo> _infos = new();
    private readonly ConcurrentDictionary<long, MediaFile?> _photos = new();

    // Filled by the sticker lists: needed to show and send a sticker afterwards.
    private readonly ConcurrentDictionary<long, StickerSet> _stickerSets = new();
    private readonly ConcurrentDictionary<long, Document> _stickers = new();
    private readonly ConcurrentDictionary<long, MediaFile> _stickerImages = new();

    private const long RecentPack = -1;
    private const long FavoritePack = -2;
    private const string AnimatedSticker = "application/x-tgsticker";

    public WTelegramSession(int apiId, string apiHash, string sessionPath)
    {
        _client = new WTelegram.Client(apiId, apiHash, sessionPath);
        _client.OnUpdates += HandleUpdatesAsync;
    }

    public long SelfId => _client.User?.id ?? 0;

    public string DisplayName => _client.User?.ToString() ?? "";

    public Func<IncomingMessage, Task>? OnMessage { get; set; }

    public async Task<LoginStep> LoginAsync(string value)
    {
        try
        {
            var next = await _client.Login(value);
            return next switch
            {
                null => LoginStep.Connected,
                "verification_code" => LoginStep.CodeRequired,
                "password" => LoginStep.PasswordRequired,
                _ => throw new TelegramException($"Étape de connexion non gérée : {next}"),
            };
        }
        catch (RpcException ex)
        {
            throw Translate(ex);
        }
    }

    public async Task<bool> ResumeAsync()
    {
        await _client.ConnectAsync();
        try
        {
            await _client.Users_GetUsers(InputUser.Self);
            return true;
        }
        catch (RpcException ex) when (ex.Code == 401)
        {
            return false;
        }
    }

    public async Task PingAsync()
    {
        try
        {
            await _client.Updates_GetState();
        }
        catch (RpcException ex) when (ex.Code == 401)
        {
            throw new SessionLostException();
        }
    }

    public async Task<IReadOnlyList<ChatInfo>> GetChatsAsync()
    {
        try
        {
            var dialogs = await _client.Messages_GetAllDialogs();
            var result = new List<ChatInfo>();
            foreach (var dialog in dialogs.dialogs)
            {
                switch (dialogs.UserOrChat(dialog))
                {
                    case User user when user.IsActive:
                        _peers[user.id] = user;
                        _infos[user.id] = user;
                        result.Add(WithLastMessage(new ChatInfo(user.id, user.ToString(), ChatKind.User), dialog, dialogs));
                        break;
                    case ChatBase chat when chat.IsActive:
                        _peers[chat.ID] = chat.ToInputPeer();
                        _infos[chat.ID] = chat;
                        var kind = chat is Channel { IsChannel: true } ? ChatKind.Channel : ChatKind.Group;
                        result.Add(WithLastMessage(new ChatInfo(chat.ID, chat.Title, kind), dialog, dialogs));
                        break;
                }
            }

            return result;
        }
        catch (RpcException ex)
        {
            throw Translate(ex);
        }
    }

    public async Task<string?> GetLastIncomingTextAsync(long chatId, int minLength)
    {
        var peer = await ResolveAsync(chatId);
        try
        {
            var history = await _client.Messages_GetHistory(peer, limit: 30);
            return history.Messages
                .OfType<Message>()
                .FirstOrDefault(m => !m.flags.HasFlag(Message.Flags.out_) && m.media is null && m.message.Length >= minLength)
                ?.message;
        }
        catch (RpcException ex)
        {
            throw Translate(ex);
        }
    }

    public async Task<IReadOnlyList<ChatMessage>> GetMessagesAsync(long chatId, int limit)
    {
        var peer = await ResolveAsync(chatId);
        try
        {
            var history = await _client.Messages_GetHistory(peer, limit: limit);
            var result = new List<ChatMessage>();

            // Telegram returns the newest first.
            foreach (var message in history.Messages.OfType<Message>().Reverse())
            {
                var outgoing = message.flags.HasFlag(Message.Flags.out_);
                var from = history.UserOrChat(message.from_id ?? message.peer_id);
                var senderId = message.from_id?.ID ?? (outgoing ? SelfId : chatId);
                var automated = message.fwd_from is not null
                    || message.via_bot_id != 0
                    || (message.from_id is not null && from is ChatBase)
                    || from is User { IsBot: true };
                var name = outgoing && message.from_id is null ? DisplayName : SenderName(from);
                if (from is not null && message.from_id is not null)
                {
                    _infos[senderId] = from;
                }

                var (kind, label) = Describe(message.media);
                if (message.media is not null)
                {
                    _media[(chatId, message.id)] = message.media;
                }

                var sentAt = new DateTimeOffset(DateTime.SpecifyKind(message.date, DateTimeKind.Utc));
                result.Add(new ChatMessage(message.id, senderId, name, message.message, outgoing, automated, sentAt, kind, label));
            }

            return result;
        }
        catch (RpcException ex)
        {
            throw Translate(ex);
        }
    }

    public async Task<MediaFile?> GetMediaAsync(long chatId, int messageId)
    {
        if (!_media.TryGetValue((chatId, messageId), out var media))
        {
            return null;
        }

        try
        {
            using var content = new MemoryStream();
            switch (media)
            {
                case MessageMediaPhoto { photo: Photo photo }:
                    await _client.DownloadFileAsync(photo, content);
                    return new MediaFile(content.ToArray(), "image/jpeg");

                // An animated sticker is shown as its still image: a browser cannot play it.
                case MessageMediaDocument { document: Document { mime_type: AnimatedSticker } animated }:
                    return await StillImageAsync(animated);

                // Only the two sticker formats a browser shows: never an arbitrary file.
                case MessageMediaDocument { document: Document { mime_type: "image/webp" or "video/webm" } document }
                    when Describe(media).Kind is MediaKind.Sticker or MediaKind.VideoSticker:
                    await _client.DownloadFileAsync(document, content);
                    return new MediaFile(content.ToArray(), document.mime_type);
                default:
                    return null;
            }
        }
        catch (RpcException ex)
        {
            throw Translate(ex);
        }
    }

    public async Task<MediaFile?> GetPhotoAsync(long peerId)
    {
        if (_photos.TryGetValue(peerId, out var cached))
        {
            return cached;
        }

        IPeerInfo? peer = peerId == SelfId ? _client.User : _infos.GetValueOrDefault(peerId);
        if (peer is null)
        {
            return null;
        }

        try
        {
            using var content = new MemoryStream();
            var type = await _client.DownloadProfilePhotoAsync(peer, content);
            var photo = type == 0 ? null : new MediaFile(content.ToArray(), "image/jpeg");
            _photos[peerId] = photo;
            return photo;
        }
        catch (RpcException ex)
        {
            throw Translate(ex);
        }
    }

    public async Task<int> SendTextAsync(long chatId, string text, int replyToMessageId = 0)
    {
        var peer = await ResolveAsync(chatId);
        try
        {
            var sent = await _client.SendMessageAsync(peer, text, reply_to_msg_id: replyToMessageId);
            return sent.id;
        }
        catch (RpcException ex)
        {
            throw Translate(ex);
        }
    }

    public async Task SendRandomStickerAsync(long chatId)
    {
        var peer = await ResolveAsync(chatId);
        try
        {
            var installed = await _client.Messages_GetAllStickers();
            if (installed.sets.Length == 0)
            {
                throw new TelegramException("Ce compte n'a aucun pack de stickers installé");
            }

            var set = installed.sets[Random.Shared.Next(installed.sets.Length)];
            var content = await _client.Messages_GetStickerSet(set);
            var stickers = content.documents.OfType<Document>().ToArray();
            if (stickers.Length == 0)
            {
                throw new TelegramException("Le pack de stickers tiré au sort est vide");
            }

            var sticker = stickers[Random.Shared.Next(stickers.Length)];
            await _client.SendMessageAsync(peer, "", new InputMediaDocument { id = sticker });
        }
        catch (RpcException ex)
        {
            throw Translate(ex);
        }
    }

    public async Task<IReadOnlyList<StickerPack>> GetStickerPacksAsync()
    {
        try
        {
            var packs = new List<StickerPack>();
            var recent = await _client.Messages_GetRecentStickers();
            if (recent.stickers.Length > 0)
            {
                packs.Add(new StickerPack(RecentPack, "Récents", recent.stickers.Length));
            }

            var favorites = await _client.Messages_GetFavedStickers();
            if (favorites.stickers.Length > 0)
            {
                packs.Add(new StickerPack(FavoritePack, "Favoris", favorites.stickers.Length));
            }

            var installed = await _client.Messages_GetAllStickers();
            foreach (var set in installed.sets)
            {
                _stickerSets[set.id] = set;
                packs.Add(new StickerPack(set.id, set.title, set.count));
            }

            return packs;
        }
        catch (RpcException ex)
        {
            throw Translate(ex);
        }
    }

    public async Task<IReadOnlyList<StickerInfo>> GetStickersAsync(long packId)
    {
        try
        {
            var documents = packId switch
            {
                RecentPack => (await _client.Messages_GetRecentStickers()).stickers,
                FavoritePack => (await _client.Messages_GetFavedStickers()).stickers,
                _ when _stickerSets.TryGetValue(packId, out var set) => (await _client.Messages_GetStickerSet(set)).documents,
                _ => throw new TelegramException("Pack de stickers inconnu : recharge la liste"),
            };

            var result = new List<StickerInfo>();
            foreach (var document in documents.OfType<Document>())
            {
                _stickers[document.id] = document;
                var emoji = document.attributes.OfType<DocumentAttributeSticker>().FirstOrDefault()?.alt ?? "";
                result.Add(new StickerInfo(document.id, emoji));
            }

            return result;
        }
        catch (RpcException ex)
        {
            throw Translate(ex);
        }
    }

    public async Task<MediaFile?> GetStickerImageAsync(long stickerId)
    {
        if (_stickerImages.TryGetValue(stickerId, out var cached))
        {
            return cached;
        }

        if (!_stickers.TryGetValue(stickerId, out var document))
        {
            return null;
        }

        try
        {
            var image = await StillImageAsync(document);
            if (image is not null)
            {
                _stickerImages[stickerId] = image;
            }

            return image;
        }
        catch (RpcException ex)
        {
            throw Translate(ex);
        }
    }

    public async Task SendStickerAsync(long chatId, long stickerId)
    {
        if (!_stickers.TryGetValue(stickerId, out var sticker))
        {
            throw new TelegramException("Sticker inconnu : recharge la liste");
        }

        var peer = await ResolveAsync(chatId);
        try
        {
            await _client.SendMessageAsync(peer, "", new InputMediaDocument { id = sticker });
        }
        catch (RpcException ex)
        {
            throw Translate(ex);
        }
    }

    public void Dispose() => _client.Dispose();

    /// <summary>The thumbnail Telegram keeps for every sticker; the file itself for a still one without it.</summary>
    private async Task<MediaFile?> StillImageAsync(Document document)
    {
        using var content = new MemoryStream();
        var thumbnail = document.thumbs?.OfType<PhotoSize>().FirstOrDefault();
        if (thumbnail is not null)
        {
            await _client.DownloadFileAsync(document, content, thumbnail);
        }
        else if (document.mime_type == "image/webp")
        {
            await _client.DownloadFileAsync(document, content);
        }
        else
        {
            return null;
        }

        return new MediaFile(content.ToArray(), "image/webp");
    }

    private static ChatInfo WithLastMessage(ChatInfo chat, DialogBase dialog, Messages_Dialogs dialogs)
    {
        var unread = dialog is Dialog regular ? regular.unread_count : 0;
        var last = Array.Find(dialogs.messages, m => m.ID == dialog.TopMessage && m.Peer.ID == dialog.Peer.ID);
        if (last is null)
        {
            return chat with { Unread = unread };
        }

        string? preview = null;
        if (last is Message message)
        {
            preview = string.IsNullOrWhiteSpace(message.message) ? Describe(message.media).Label : message.message;
        }

        var at = new DateTimeOffset(DateTime.SpecifyKind(last.Date, DateTimeKind.Utc));
        return chat with { Preview = preview, LastAt = at, Unread = unread };
    }

    private static (MediaKind Kind, string? Label) Describe(MessageMedia? media)
    {
        switch (media)
        {
            case null:
            case MessageMediaWebPage:
                return (MediaKind.None, null);
            case MessageMediaPhoto:
                return (MediaKind.Photo, "Photo");
            case MessageMediaDocument { document: Document document }
                when document.attributes.OfType<DocumentAttributeSticker>().FirstOrDefault() is { } sticker:
                var kind = document.mime_type switch
                {
                    AnimatedSticker when document.thumbs?.OfType<PhotoSize>().Any() == true => MediaKind.Sticker,
                    "image/webp" => MediaKind.Sticker,
                    "video/webm" => MediaKind.VideoSticker,
                    _ => MediaKind.Other,
                };
                return (kind, sticker.alt);
            default:
                return (MediaKind.Other, "Pièce jointe");
        }
    }

    private static string SenderName(IPeerInfo? from) => from switch
    {
        User user => string.IsNullOrWhiteSpace(user.first_name) ? user.ToString() : user.first_name,
        ChatBase chat => chat.Title,
        _ => "Quelqu'un",
    };

    private static Exception Translate(RpcException ex) =>
        ex.Code == 420 ? new FloodWaitException(ex.X) : new TelegramException(ex.Message);

    private async Task<InputPeer> ResolveAsync(long chatId)
    {
        if (!_peers.ContainsKey(chatId))
        {
            await GetChatsAsync();
        }

        return _peers.TryGetValue(chatId, out var peer) ? peer : throw new TelegramException($"Conversation {chatId} inconnue de ce compte");
    }

    private async Task HandleUpdatesAsync(UpdatesBase updates)
    {
        foreach (var update in updates.UpdateList)
        {
            // UpdateNewChannelMessage derives from UpdateNewMessage.
            if (update is not UpdateNewMessage { message: Message message } || OnMessage is not { } handler)
            {
                continue;
            }

            var chatId = message.peer_id.ID;
            var outgoing = message.flags.HasFlag(Message.Flags.out_);
            var senderId = message.from_id?.ID ?? (outgoing ? SelfId : chatId);
            var sentAt = new DateTimeOffset(DateTime.SpecifyKind(message.date, DateTimeKind.Utc));
            await handler(new IncomingMessage(chatId, senderId, message.id, message.message, outgoing, sentAt));
        }
    }
}
