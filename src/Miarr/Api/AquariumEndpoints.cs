using System.Globalization;
using Miarr.Bots;
using Miarr.Data;
using Miarr.Telegram;

namespace Miarr.Api;

public static class AquariumEndpoints
{
    public static void MapAquariumEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/aquariums", (AquariumRepository aquariums, AquariumRunner runner) =>
            aquariums.GetAll().Select(a => ToDto(a, aquariums, runner)));

        api.MapPost("/aquariums", (AquariumInput input, AquariumRepository aquariums, BotRepository bots, AquariumRunner runner) =>
        {
            var errors = Validation.Aquarium(input, KnownBots(bots));
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var aquarium = new Aquarium();
            Apply(input, aquarium);
            aquarium.Id = aquariums.Insert(aquarium, input.BotIds!);
            return Results.Created($"/api/aquariums/{aquarium.Id}", ToDto(aquarium, aquariums, runner));
        });

        api.MapPut("/aquariums/{id:long}", (long id, AquariumInput input, AquariumRepository aquariums, BotRepository bots, AquariumRunner runner) =>
        {
            if (aquariums.Get(id) is not { } aquarium)
            {
                return Results.NotFound();
            }

            var errors = Validation.Aquarium(input, KnownBots(bots));
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            Apply(input, aquarium);
            if (!aquariums.Update(aquarium, input.BotIds!))
            {
                return Results.NotFound();
            }

            runner.Reset(id);
            return Results.Ok(ToDto(aquarium, aquariums, runner));
        });

        api.MapDelete("/aquariums/{id:long}", (long id, AquariumRepository aquariums, AquariumRunner runner) =>
        {
            runner.Reset(id);
            return aquariums.Delete(id) ? Results.NoContent() : Results.NotFound();
        });

        api.MapPost("/aquariums/{id:long}/turn", async (long id, AquariumRepository aquariums, AquariumRunner runner, CancellationToken cancellationToken) =>
        {
            if (aquariums.Get(id) is null)
            {
                return Results.NotFound();
            }

            await runner.RunAsync(id, cancellationToken);
            return aquariums.Get(id) is { } updated ? Results.Ok(ToDto(updated, aquariums, runner)) : Results.NotFound();
        });

        api.MapPost("/aquariums/{id:long}/sticker", async (long id, AquariumRepository aquariums, AquariumRunner runner, CancellationToken cancellationToken) =>
        {
            if (aquariums.Get(id) is null)
            {
                return Results.NotFound();
            }

            await runner.SendStickerNowAsync(id, cancellationToken);
            return aquariums.Get(id) is { } updated ? Results.Ok(ToDto(updated, aquariums, runner)) : Results.NotFound();
        });

        api.MapGet("/groups", async (BotRepository bots, BotSupervisor supervisor) => await GroupsAsync(bots, supervisor));
    }

    private static async Task<IReadOnlyList<GroupDto>> GroupsAsync(BotRepository bots, BotSupervisor supervisor)
    {
        var found = new Dictionary<long, (ChatInfo Chat, List<long> BotIds)>();
        var connected = bots.GetAll().Select(b => b.Id).Where(id => supervisor.GetConnection(id).State == nameof(ConnectionState.Connected));
        foreach (var botId in connected)
        {
            var chats = await supervisor.GetConnected(botId).Session.GetChatsAsync();
            foreach (var chat in chats.Where(c => c.Kind != ChatKind.User))
            {
                if (!found.TryGetValue(chat.Id, out var group))
                {
                    group = (chat, []);
                    found[chat.Id] = group;
                }

                group.BotIds.Add(botId);
            }
        }

        return found.Values
            .OrderBy(g => g.Chat.Title, StringComparer.OrdinalIgnoreCase)
            .Select(g => new GroupDto(g.Chat.Id, g.Chat.Title, g.Chat.Kind.ToString(), [.. g.BotIds]))
            .ToList();
    }

    private static List<long> KnownBots(BotRepository bots) => bots.GetAll().Select(b => b.Id).ToList();

    private static void Apply(AquariumInput input, Aquarium aquarium)
    {
        aquarium.Name = input.Name!.Trim();
        aquarium.ChatId = input.ChatId;
        aquarium.Language = input.Language!;
        aquarium.Scene = (input.Scene ?? "").Trim();
        aquarium.MinSeconds = input.MinSeconds;
        aquarium.MaxSeconds = input.MaxSeconds;
        aquarium.History = input.History;
        aquarium.MaxInRow = input.MaxInRow;
        aquarium.ListenHumans = input.ListenHumans;
        aquarium.Enabled = input.Enabled;
        aquarium.Stickers = input.Stickers;
        aquarium.StickerMinMinutes = input.StickerMinMinutes;
        aquarium.StickerMaxMinutes = input.StickerMaxMinutes;
    }

    private static AquariumDto ToDto(Aquarium a, AquariumRepository aquariums, AquariumRunner runner)
    {
        var status = runner.Status(a.Id);
        return new AquariumDto(
            a.Id, a.Name, a.ChatId, [.. aquariums.Members(a.Id)], a.Language, a.Scene, a.MinSeconds, a.MaxSeconds, a.History,
            a.MaxInRow, a.ListenHumans, a.Enabled, a.Stickers, a.StickerMinMinutes, a.StickerMaxMinutes,
            status.NextTurnAt?.ToString("O", CultureInfo.InvariantCulture), status.Note, status.Error, status.StickerError);
    }
}
