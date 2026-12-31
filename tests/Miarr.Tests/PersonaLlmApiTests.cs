using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Miarr.Api;
using Xunit;

namespace Miarr.Tests;

public sealed class PersonaLlmApiTests : IAsyncDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public PersonaLlmApiTests() => _client = _factory.CreateApiClient();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    private async Task<PersonaDto[]> PersonasAsync() => (await _client.GetFromJsonAsync<PersonaDto[]>("/api/personas", Token))!;

    [Fact]
    public async Task Trying_a_persona_returns_its_reply()
    {
        var persona = (await PersonasAsync())[0];

        var response = await _client.PostAsJsonAsync($"/api/personas/{persona.Id}/try", new TryPersonaInput("Coucou"), Token);

        var reply = await response.Content.ReadFromJsonAsync<ReplyDto>(Token);
        reply!.Reply.Should().Be("Réponse simulée à : Coucou");
    }

    [Fact]
    public async Task Two_personas_answer_each_other()
    {
        var personas = await PersonasAsync();
        var input = new SimulateInput(personas[0].Id, personas[1].Id, "Burgers", 2);

        var response = await _client.PostAsJsonAsync("/api/personas/simulate", input, Token);

        var simulation = await response.Content.ReadFromJsonAsync<SimulationDto>(Token);
        simulation!.Turns.Select(turn => turn.PersonaName).Should()
            .Equal(personas[0].Name, personas[1].Name, personas[0].Name, personas[1].Name);
        simulation.Turns[1].Text.Should().Be("Réponse simulée à : Réponse simulée à : Burgers");
    }

    [Fact]
    public async Task Bad_inputs_are_refused()
    {
        var persona = (await PersonasAsync())[0];

        var tooManyRounds = await _client.PostAsJsonAsync("/api/personas/simulate", new SimulateInput(persona.Id, persona.Id, "x", 6), Token);
        var unknown = await _client.PostAsJsonAsync("/api/personas/simulate", new SimulateInput(persona.Id, 999, "x", 1), Token);
        var empty = await _client.PostAsJsonAsync($"/api/personas/{persona.Id}/try", new TryPersonaInput(""), Token);
        var unknownTry = await _client.PostAsJsonAsync("/api/personas/999/try", new TryPersonaInput("x"), Token);

        tooManyRounds.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        unknown.StatusCode.Should().Be(HttpStatusCode.NotFound);
        empty.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        unknownTry.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
