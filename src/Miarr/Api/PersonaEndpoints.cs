using Miarr.Data;
using Miarr.Llm;

namespace Miarr.Api;

public static class PersonaEndpoints
{
    public static void MapPersonaEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/personas");

        group.MapGet("/", (PersonaRepository repository) =>
            repository.GetAll().Select(ToDto));

        group.MapGet("/{id:long}", (long id, PersonaRepository repository) =>
        {
            var persona = repository.Get(id);
            return persona is null ? Results.NotFound() : Results.Ok(ToDto(persona));
        });

        group.MapPost("/", (PersonaInput input, PersonaRepository repository) =>
        {
            var errors = Validation.Persona(input);
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var name = input.Name!.Trim();
            if (repository.FindByName(name) is not null)
            {
                return Results.Problem("Une persona porte déjà ce nom.", statusCode: StatusCodes.Status409Conflict);
            }

            var persona = new Persona
            {
                Name = name,
                SystemPrompt = input.SystemPrompt!.Trim(),
                Model = (input.Model ?? "").Trim(),
                Temperature = input.Temperature,
                MaxTokens = input.MaxTokens,
            };
            persona.Id = repository.Insert(persona);
            return Results.Created($"/api/personas/{persona.Id}", ToDto(persona));
        });

        group.MapPut("/{id:long}", (long id, PersonaInput input, PersonaRepository repository) =>
        {
            var persona = repository.Get(id);
            if (persona is null)
            {
                return Results.NotFound();
            }

            var errors = Validation.Persona(input);
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var name = input.Name!.Trim();
            var sameName = repository.FindByName(name);
            if (sameName is not null && sameName.Id != id)
            {
                return Results.Problem("Une persona porte déjà ce nom.", statusCode: StatusCodes.Status409Conflict);
            }

            persona.Name = name;
            persona.SystemPrompt = input.SystemPrompt!.Trim();
            persona.Model = (input.Model ?? "").Trim();
            persona.Temperature = input.Temperature;
            persona.MaxTokens = input.MaxTokens;
            if (!repository.Update(persona))
            {
                return Results.NotFound();
            }

            return Results.Ok(ToDto(persona));
        });

        group.MapDelete("/{id:long}", (long id, PersonaRepository repository) =>
            repository.Delete(id) ? Results.NoContent() : Results.NotFound());

        MapLlmEndpoints(group);
    }

    // A LlmException becomes a 502 on its own (DomainExceptionHandler).
    private static void MapLlmEndpoints(RouteGroupBuilder group)
    {
        group.MapPost("/{id:long}/try", async (long id, TryPersonaInput input, PersonaRepository repository, PersonaResponder responder, CancellationToken cancellationToken) =>
        {
            var persona = repository.Get(id);
            if (persona is null)
            {
                return Results.NotFound();
            }

            var errors = Validation.TryPersona(input);
            return errors.Count > 0
                ? Results.ValidationProblem(errors)
                : Results.Ok(new ReplyDto(await responder.ReplyAsync(persona, input.Message!.Trim(), cancellationToken)));
        });

        group.MapPost("/simulate", async (SimulateInput input, PersonaRepository repository, PersonaResponder responder, CancellationToken cancellationToken) =>
        {
            var errors = Validation.Simulate(input);
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            var first = repository.Get(input.FirstPersonaId);
            var second = repository.Get(input.SecondPersonaId);
            if (first is null || second is null)
            {
                return Results.NotFound();
            }

            // Each persona only receives the previous line.
            var turns = new List<SimulationTurn>();
            var text = input.Opening!.Trim();
            for (var i = 0; i < 2 * input.Rounds; i++)
            {
                var speaker = i % 2 == 0 ? first : second;
                text = await responder.ReplyAsync(speaker, text, cancellationToken);
                turns.Add(new SimulationTurn(speaker.Name, text));
            }

            return Results.Ok(new SimulationDto([.. turns]));
        });
    }

    internal static PersonaDto ToDto(Persona persona) =>
        new(persona.Id, persona.Name, persona.SystemPrompt, persona.Model, persona.Temperature, persona.MaxTokens);
}
