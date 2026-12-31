using Miarr.Telegram;

namespace Miarr.Api;

/// <summary>Only mapped with the simulated Telegram: plays the other people of a chat.</summary>
public static class DevEndpoints
{
    public static void MapDevEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/dev/bots/{id:long}/incoming", async (long id, DevIncomingInput input, FakeTelegramHub hub) =>
        {
            if (string.IsNullOrWhiteSpace(input.Text))
            {
                return Results.Problem("Le texte est requis.", statusCode: StatusCodes.Status400BadRequest);
            }

            await hub.InjectAsync(id, input.ChatId, input.SenderId, input.Text);
            return Results.NoContent();
        });

        api.MapGet("/dev/bots/{id:long}/sent", (long id, FakeTelegramHub hub) => hub.Sent(id));
    }
}
