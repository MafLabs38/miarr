using Miarr.Bots;
using Miarr.Data;

namespace Miarr.Api;

public static class JobEndpoints
{
    public static void MapJobEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/bots/{id:long}/jobs", (long id, BotRepository bots, JobRepository jobs) =>
            bots.Get(id) is null ? Results.NotFound() : Results.Ok(jobs.GetByBot(id).Select(ToDto)));

        api.MapPost("/bots/{id:long}/jobs", (long id, JobInput input, BotRepository bots, JobRepository jobs) =>
        {
            if (bots.Get(id) is null)
            {
                return Results.NotFound();
            }

            var errors = Validation.Job(input);
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var job = new BotJob { BotId = id };
            Apply(input, job);
            job.Id = jobs.Insert(job);
            return Results.Created($"/api/jobs/{job.Id}", ToDto(job));
        });

        api.MapPut("/jobs/{id:long}", (long id, JobInput input, JobRepository jobs) =>
        {
            var job = jobs.Get(id);
            if (job is null)
            {
                return Results.NotFound();
            }

            var errors = Validation.Job(input);
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            Apply(input, job);
            job.NextRunAt = null; // planned again with the new interval
            return jobs.Update(job) ? Results.Ok(ToDto(job)) : Results.NotFound();
        });

        api.MapDelete("/jobs/{id:long}", (long id, JobRepository jobs) =>
            jobs.Delete(id) ? Results.NoContent() : Results.NotFound());

        api.MapPost("/jobs/{id:long}/run", async (long id, JobRepository jobs, JobRunner runner) =>
        {
            var job = jobs.Get(id);
            if (job is null)
            {
                return Results.NotFound();
            }

            await runner.RunAsync(job);
            return jobs.Get(id) is { } updated ? Results.Ok(ToDto(updated)) : Results.NotFound();
        });
    }

    private static void Apply(JobInput input, BotJob job)
    {
        job.Kind = input.Kind!;
        job.ChatId = input.ChatId;
        job.MinMinutes = input.MinMinutes;
        job.MaxMinutes = input.MaxMinutes;
        job.MinMessageLength = input.MinMessageLength;
        job.Enabled = input.Enabled;
    }

    private static JobDto ToDto(BotJob job) => new(
        job.Id, job.BotId, job.Kind, job.ChatId, job.MinMinutes, job.MaxMinutes, job.MinMessageLength,
        job.Enabled, job.NextRunAt, job.LastRunAt, job.LastError);
}
