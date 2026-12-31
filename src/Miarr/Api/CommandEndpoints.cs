using Miarr.Data;

namespace Miarr.Api;

public static class CommandEndpoints
{
    public static void MapCommandEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/bots/{id:long}/commands", (long id, BotRepository bots, CommandRepository commands) =>
            bots.Get(id) is null ? Results.NotFound() : Results.Ok(commands.GetByBot(id).Select(ToDto)));

        api.MapPost("/bots/{id:long}/commands", (long id, CommandInput input, BotRepository bots, CommandRepository commands) =>
        {
            if (bots.Get(id) is null)
            {
                return Results.NotFound();
            }

            var command = new BotCommand { BotId = id };
            if (Apply(input, command, commands) is { } problem)
            {
                return problem;
            }

            command.Id = commands.Insert(command);
            return Results.Created($"/api/commands/{command.Id}", ToDto(command));
        });

        api.MapPut("/commands/{id:long}", (long id, CommandInput input, CommandRepository commands) =>
        {
            var command = commands.Get(id);
            if (command is null)
            {
                return Results.NotFound();
            }

            if (Apply(input, command, commands) is { } problem)
            {
                return problem;
            }

            return commands.Update(command) ? Results.Ok(ToDto(command)) : Results.NotFound();
        });

        api.MapDelete("/commands/{id:long}", (long id, CommandRepository commands) =>
            commands.Delete(id) ? Results.NoContent() : Results.NotFound());
    }

    /// <summary>Copies a valid input into the command; returns the error response otherwise.</summary>
    private static IResult? Apply(CommandInput input, BotCommand command, CommandRepository commands)
    {
        var errors = Validation.Command(input);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var name = Validation.CommandName(input);
        if (commands.Find(command.BotId, name) is { } other && other.Id != command.Id)
        {
            return Results.Problem("Ce bot a déjà une commande de ce nom.", statusCode: StatusCodes.Status409Conflict);
        }

        command.Name = name;
        command.Kind = input.Kind!;
        command.Response = input.Response!.Trim();
        command.Enabled = input.Enabled;
        return null;
    }

    private static CommandDto ToDto(BotCommand command) =>
        new(command.Id, command.BotId, command.Name, command.Kind, command.Response, command.Enabled);
}
