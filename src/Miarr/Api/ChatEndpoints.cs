using System.Globalization;
using Miarr.Bots;
using Miarr.Data;
using Miarr.Telegram;

namespace Miarr.Api;

public static class ChatEndpoints
{
    private const int MaxTextLength = 4096;
    private const int ShownMessages = 60;
    private const int MaxShownMessages = 300;

    public static void MapChatEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/bots/{id:long}/chats", async (long id, BotRepository repository, BotSupervisor supervisor) =>
        {
            if (repository.Get(id) is null)
            {
                return Results.NotFound();
            }

            var chats = await supervisor.GetConnected(id).Session.GetChatsAsync();
            return Results.Ok(chats
                .OrderByDescending(chat => chat.LastAt)
                .ThenBy(chat => chat.Title, StringComparer.OrdinalIgnoreCase)
                .Select(chat => new ChatDto(
                    chat.Id, chat.Title, chat.Kind.ToString(), chat.Preview,
                    chat.LastAt?.ToString("O", CultureInfo.InvariantCulture), chat.Unread)));
        });

        api.MapGet("/bots/{id:long}/chats/{chatId:long}/messages", async (long id, long chatId, int? limit, BotRepository repository, BotSupervisor supervisor) =>
        {
            if (repository.Get(id) is null)
            {
                return Results.NotFound();
            }

            var messages = await supervisor.GetConnected(id).Session.GetMessagesAsync(chatId, Math.Clamp(limit ?? ShownMessages, 1, MaxShownMessages));
            return Results.Ok(messages.Select(ToDto));
        });

        api.MapGet("/bots/{id:long}/chats/{chatId:long}/messages/{messageId:int}/media", async (long id, long chatId, int messageId, BotRepository repository, BotSupervisor supervisor, HttpResponse response) =>
            repository.Get(id) is null
                ? Results.NotFound()
                : File(await supervisor.GetConnected(id).Session.GetMediaAsync(chatId, messageId), response));

        api.MapGet("/bots/{id:long}/peers/{peerId:long}/photo", async (long id, long peerId, BotRepository repository, BotSupervisor supervisor, HttpResponse response) =>
            repository.Get(id) is null
                ? Results.NotFound()
                : File(await supervisor.GetConnected(id).Session.GetPhotoAsync(peerId), response));

        api.MapPost("/bots/{id:long}/send", async (long id, SendTextInput input, BotRepository repository, BotSupervisor supervisor, ActivityRepository activity) =>
        {
            var bot = repository.Get(id);
            if (bot is null)
            {
                return Results.NotFound();
            }

            var runtime = supervisor.GetConnected(id);
            var text = input.Text ?? "";
            if (string.IsNullOrWhiteSpace(text) || text.Length > MaxTextLength)
            {
                return Results.Problem("Le message doit contenir entre 1 et 4096 caractères.", statusCode: StatusCodes.Status400BadRequest);
            }

            if (!await runtime.SendTextAsync(input.ChatId, text, bot.CommandPrefix))
            {
                return TooManySends();
            }

            activity.Add(id, "send", text, input.ChatId);
            return Results.NoContent();
        });

        api.MapPost("/bots/{id:long}/sticker", async (long id, SendStickerInput input, BotRepository repository, BotSupervisor supervisor, ActivityRepository activity) =>
        {
            if (repository.Get(id) is null)
            {
                return Results.NotFound();
            }

            long? stickerId = null;
            if (input.StickerId is { } value)
            {
                if (!long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed))
                {
                    return Results.Problem("Sticker inconnu.", statusCode: StatusCodes.Status400BadRequest);
                }

                stickerId = parsed;
            }

            if (!await supervisor.GetConnected(id).SendStickerAsync(input.ChatId, stickerId))
            {
                return TooManySends();
            }

            activity.Add(id, "sticker", "Sticker envoyé", input.ChatId);
            return Results.NoContent();
        });

        MapStickerEndpoints(api);
    }

    private static void MapStickerEndpoints(RouteGroupBuilder api)
    {
        api.MapGet("/bots/{id:long}/sticker-packs", async (long id, BotRepository repository, BotSupervisor supervisor) =>
        {
            if (repository.Get(id) is null)
            {
                return Results.NotFound();
            }

            var packs = await supervisor.GetConnected(id).Session.GetStickerPacksAsync();
            return Results.Ok(packs.Select(p => new StickerPackDto(p.Id.ToString(CultureInfo.InvariantCulture), p.Title, p.Count)));
        });

        api.MapGet("/bots/{id:long}/sticker-packs/{packId:long}", async (long id, long packId, BotRepository repository, BotSupervisor supervisor) =>
        {
            if (repository.Get(id) is null)
            {
                return Results.NotFound();
            }

            var stickers = await supervisor.GetConnected(id).Session.GetStickersAsync(packId);
            return Results.Ok(stickers.Select(s => new StickerDto(s.Id.ToString(CultureInfo.InvariantCulture), s.Emoji)));
        });

        api.MapGet("/bots/{id:long}/stickers/{stickerId:long}/image", async (long id, long stickerId, BotRepository repository, BotSupervisor supervisor, HttpResponse response) =>
            repository.Get(id) is null
                ? Results.NotFound()
                : File(await supervisor.GetConnected(id).Session.GetStickerImageAsync(stickerId), response));
    }

    private static MessageDto ToDto(ChatMessage m) => new(
        m.Id, m.SenderId, m.SenderName, m.Text, m.Outgoing, m.SentAt.ToString("O", CultureInfo.InvariantCulture),
        Enum.GetName(m.Media)!.ToLowerInvariant(), m.Label);

    private static IResult File(MediaFile? file, HttpResponse response)
    {
        if (file is null)
        {
            return Results.NotFound();
        }

        response.Headers.CacheControl = "private, max-age=3600";
        return Results.Bytes(file.Content, file.ContentType);
    }

    private static IResult TooManySends() =>
        Results.Problem("Trop d'envois, réessaie dans une minute.", statusCode: StatusCodes.Status429TooManyRequests);
}
