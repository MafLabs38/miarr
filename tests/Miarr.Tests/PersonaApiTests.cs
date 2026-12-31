using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Miarr.Api;
using Xunit;

namespace Miarr.Tests;

public class PersonaApiTests
{
    [Fact]
    public async Task List_returns_the_seeded_personas()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateClient();

        var personas = await client.GetFromJsonAsync<List<PersonaDto>>("/api/personas", TestContext.Current.CancellationToken);

        personas.Should().NotBeNull();
        personas.Count.Should().Be(3);
    }

    [Fact]
    public async Task Create_then_read_returns_the_persona()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();

        var created = await client.PostAsJsonAsync("/api/personas", new PersonaInput(
            Name: "Directrice",
            SystemPrompt: "Tu es la directrice.",
            Model: "",
            Temperature: 0.5,
            MaxTokens: 200), TestContext.Current.CancellationToken);

        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var dto = await created.Content.ReadFromJsonAsync<PersonaDto>(TestContext.Current.CancellationToken);
        dto.Should().NotBeNull();
        dto.Name.Should().Be("Directrice");
        dto.Temperature.Should().Be(0.5);

        var fetched = await client.GetFromJsonAsync<PersonaDto>($"/api/personas/{dto.Id}", TestContext.Current.CancellationToken);
        fetched!.Name.Should().Be("Directrice");
    }

    [Fact]
    public async Task Create_with_duplicate_name_returns_409()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();

        var first = await client.PostAsJsonAsync("/api/personas", new PersonaInput(
            Name: "Doublon", SystemPrompt: "Prompt", Model: "", Temperature: 0.8, MaxTokens: 300), TestContext.Current.CancellationToken);
        first.StatusCode.Should().Be(HttpStatusCode.Created);

        var second = await client.PostAsJsonAsync("/api/personas", new PersonaInput(
            Name: "doublon", SystemPrompt: "Prompt", Model: "", Temperature: 0.8, MaxTokens: 300), TestContext.Current.CancellationToken);
        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Create_with_invalid_temperature_returns_400()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();

        var response = await client.PostAsJsonAsync("/api/personas", new PersonaInput(
            Name: "Invalide", SystemPrompt: "Prompt", Model: "", Temperature: 3, MaxTokens: 300), TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
