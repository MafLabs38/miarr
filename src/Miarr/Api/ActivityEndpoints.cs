using Miarr.Data;

namespace Miarr.Api;

public static class ActivityEndpoints
{
    public static void MapActivityEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/activity", (ActivityRepository repository, long? botId, int? limit) =>
            repository.GetLatest(botId, Math.Clamp(limit ?? 100, 1, 500))
                .Select(a => new ActivityDto(a.Id, a.BotId, a.At, a.Kind, a.ChatId, a.Summary, a.Success, a.Error)));
    }
}
