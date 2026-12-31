using Miarr.Llm;

namespace Miarr.Api;

/// <summary>Start and stop the local model. A LlmException becomes a 502 (DomainExceptionHandler).</summary>
public static class ModelEndpoints
{
    public static void MapModelEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/models", async (LocalModels models, CancellationToken cancellationToken) =>
            await ToDtoAsync(models, cancellationToken));

        api.MapPost("/models/{id}/load", async (string id, LocalModels models, CancellationToken cancellationToken) =>
        {
            var known = await models.ListAsync(cancellationToken);
            if (known.All(m => m.Id != id))
            {
                return Results.NotFound();
            }

            // One model at a time: the others are stopped first.
            foreach (var other in known.Where(m => m.Id != id && m.State != "unloaded"))
            {
                await models.UnloadAsync(other.Id, cancellationToken);
            }

            if (known.Any(m => m.Id == id && m.State == "unloaded"))
            {
                await models.LoadAsync(id, cancellationToken);
            }

            return Results.Ok(await ToDtoAsync(models, cancellationToken));
        });

        api.MapPost("/models/{id}/unload", async (string id, LocalModels models, CancellationToken cancellationToken) =>
        {
            var known = await models.ListAsync(cancellationToken);
            if (known.All(m => m.Id != id))
            {
                return Results.NotFound();
            }

            if (known.Any(m => m.Id == id && m.State != "unloaded"))
            {
                await models.UnloadAsync(id, cancellationToken);
            }

            return Results.Ok(await ToDtoAsync(models, cancellationToken));
        });
    }

    private static async Task<ModelsDto> ToDtoAsync(LocalModels models, CancellationToken cancellationToken)
    {
        var list = await models.ListAsync(cancellationToken);
        return new ModelsDto(models.Managed, [.. list.Select(m => new ModelDto(m.Id, m.State))]);
    }
}
