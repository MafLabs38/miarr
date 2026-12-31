using System.Globalization;
using Miarr.Bots;
using Miarr.Data;

namespace Miarr.Api;

public static class BotEndpoints
{
    public static void MapBotEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/bots");

        group.MapGet("/", (BotRepository repository, PersonaRepository personas, BotSupervisor supervisor) =>
            repository.GetAll().Select(bot => ToDto(bot, personas, supervisor)));

        group.MapGet("/{id:long}", (long id, BotRepository repository, PersonaRepository personas, BotSupervisor supervisor) =>
        {
            var bot = repository.Get(id);
            return bot is null ? Results.NotFound() : Results.Ok(ToDto(bot, personas, supervisor));
        });

        group.MapPost("/", (BotInput input, BotRepository repository, PersonaRepository personas, BotSupervisor supervisor, TimeProvider time) =>
        {
            var errors = Validation.Bot(input, isUpdate: false, existingApiHash: "");
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var phone = input.PhoneNumber!.Trim();
            if (repository.FindByPhone(phone) is not null)
            {
                return Results.Problem("Un bot utilise déjà ce numéro.", statusCode: StatusCodes.Status409Conflict);
            }

            if (input.PersonaId is { } personaId && personas.Get(personaId) is null)
            {
                return Results.Problem("La persona indiquée n'existe pas.", statusCode: StatusCodes.Status400BadRequest);
            }

            var bot = new Bot
            {
                Name = input.Name!.Trim(),
                PhoneNumber = phone,
                ApiId = input.ApiId,
                ApiHash = input.ApiHash!.Trim(),
                PersonaId = input.PersonaId,
                CommandPrefix = NormalizePrefix(input.CommandPrefix),
                AdminIds = string.Join(",", input.AdminIds ?? []),
                AutoConnect = input.AutoConnect,
                KeepBackup = input.KeepBackup,
                CreatedAt = time.GetUtcNow().ToString("O", CultureInfo.InvariantCulture),
            };
            bot.Id = repository.Insert(bot);
            return Results.Created($"/api/bots/{bot.Id}", ToDto(bot, personas, supervisor));
        });

        group.MapPut("/{id:long}", (long id, BotInput input, BotRepository repository, PersonaRepository personas, BotSupervisor supervisor) =>
        {
            var bot = repository.Get(id);
            if (bot is null)
            {
                return Results.NotFound();
            }

            var errors = Validation.Bot(input, isUpdate: true, existingApiHash: bot.ApiHash);
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var phone = input.PhoneNumber!.Trim();
            var samePhone = repository.FindByPhone(phone);
            if (samePhone is not null && samePhone.Id != id)
            {
                return Results.Problem("Un bot utilise déjà ce numéro.", statusCode: StatusCodes.Status409Conflict);
            }

            if (input.PersonaId is { } personaId && personas.Get(personaId) is null)
            {
                return Results.Problem("La persona indiquée n'existe pas.", statusCode: StatusCodes.Status400BadRequest);
            }

            // The stored Telegram session belongs to the old account.
            var apiHash = (input.ApiHash ?? "").Trim();
            var credentialsChanged = bot.PhoneNumber != phone || bot.ApiId != input.ApiId
                || (apiHash.Length > 0 && apiHash != bot.ApiHash);

            bot.Name = input.Name!.Trim();
            bot.PhoneNumber = phone;
            bot.ApiId = input.ApiId;
            // Empty apiHash at update means "keep the old one".
            if (apiHash.Length > 0)
            {
                bot.ApiHash = apiHash;
            }

            bot.PersonaId = input.PersonaId;
            bot.CommandPrefix = NormalizePrefix(input.CommandPrefix);
            bot.AdminIds = string.Join(",", input.AdminIds ?? []);
            bot.AutoConnect = input.AutoConnect;
            bot.KeepBackup = input.KeepBackup;
            if (!repository.Update(bot))
            {
                return Results.NotFound();
            }

            if (credentialsChanged)
            {
                supervisor.Forget(id);
            }
            else if (!bot.KeepBackup)
            {
                supervisor.DropBackup(id);
            }

            return Results.Ok(ToDto(bot, personas, supervisor));
        });

        group.MapDelete("/{id:long}", (long id, BotRepository repository, BotSupervisor supervisor) =>
        {
            if (!repository.Delete(id))
            {
                return Results.NotFound();
            }

            supervisor.Forget(id);
            return Results.NoContent();
        });

        MapConnectionEndpoints(group);
        MapSessionEndpoints(group);
    }

    private static void MapSessionEndpoints(RouteGroupBuilder group)
    {
        group.MapGet("/{id:long}/sessions", (long id, BotRepository repository, SessionKeeper keeper) =>
            repository.Get(id) is { } bot ? Results.Ok(keeper.Describe(bot)) : Results.NotFound());

        group.MapPost("/{id:long}/sessions/check", async (long id, BotRepository repository, SessionKeeper keeper) =>
        {
            if (repository.Get(id) is not { } bot)
            {
                return Results.NotFound();
            }

            await keeper.CheckNowAsync(bot);
            return Results.Ok(keeper.Describe(bot));
        });
    }

    private static void MapConnectionEndpoints(RouteGroupBuilder group)
    {
        group.MapPost("/{id:long}/connect", async (long id, BotRepository repository, BotSupervisor supervisor) =>
        {
            var bot = repository.Get(id);
            return bot is null ? Results.NotFound() : Results.Ok(await supervisor.ConnectAsync(bot));
        });

        group.MapPost("/{id:long}/login", async (long id, LoginInput input, BotRepository repository, BotSupervisor supervisor) =>
        {
            if (repository.Get(id) is null)
            {
                return Results.NotFound();
            }

            var value = (input.Value ?? "").Trim();
            return value.Length == 0
                ? Results.Problem("Saisis le code ou le mot de passe.", statusCode: StatusCodes.Status400BadRequest)
                : Results.Ok(await supervisor.LoginAsync(id, value));
        });

        group.MapPost("/{id:long}/disconnect", (long id, BotRepository repository, BotSupervisor supervisor) =>
            repository.Get(id) is null ? Results.NotFound() : Results.Ok(supervisor.Disconnect(id)));
    }

    private static string NormalizePrefix(string? prefix)
    {
        var trimmed = (prefix ?? "").Trim();
        return trimmed.Length == 0 ? "/" : trimmed;
    }

    internal static BotDto ToDto(Bot bot, PersonaRepository personas, BotSupervisor supervisor)
    {
        var persona = bot.PersonaId is { } personaId ? personas.Get(personaId) : null;
        var adminIds = bot.AdminIds.Length == 0
            ? []
            : bot.AdminIds.Split(',').Select(value => long.Parse(value)).ToArray();
        return new BotDto(
            bot.Id,
            bot.Name,
            bot.PhoneNumber,
            bot.ApiId,
            HasApiHash: bot.ApiHash.Length > 0,
            bot.PersonaId,
            persona?.Name,
            bot.CommandPrefix,
            adminIds,
            bot.AutoConnect,
            supervisor.GetConnection(bot.Id),
            supervisor.HasBackup(bot.Id),
            bot.KeepBackup);
    }
}
