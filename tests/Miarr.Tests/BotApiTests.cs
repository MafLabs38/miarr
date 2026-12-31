using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Miarr.Api;
using Miarr.Data;
using Xunit;

namespace Miarr.Tests;

public class BotApiTests
{
    private const string ApiHash = "0123456789abcdef0123456789abcdef";

    [Fact]
    public async Task Create_returns_201_and_never_exposes_the_api_hash()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();

        var created = await client.PostAsJsonAsync("/api/bots", new BotInput(
            Name: "Bot test",
            PhoneNumber: "+33612345678",
            ApiId: 12345,
            ApiHash: ApiHash,
            PersonaId: null,
            CommandPrefix: null,
            AdminIds: new long[] { 555 },
            AutoConnect: false), TestContext.Current.CancellationToken);

        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await created.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.Should().NotContain(ApiHash);

        var dto = await created.Content.ReadFromJsonAsync<BotDto>(TestContext.Current.CancellationToken);
        dto!.HasApiHash.Should().BeTrue();
        dto.CommandPrefix.Should().Be("/");
        dto.AdminIds.Should().Equal(555);
        dto.Connection.State.Should().Be("Stopped");
    }

    [Fact]
    public async Task Create_with_duplicate_phone_returns_409()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();

        var first = await client.PostAsJsonAsync("/api/bots", new BotInput(
            Name: "Bot 1", PhoneNumber: "+33612345678", ApiId: 1, ApiHash: ApiHash,
            PersonaId: null, CommandPrefix: null, AdminIds: null, AutoConnect: false), TestContext.Current.CancellationToken);
        first.StatusCode.Should().Be(HttpStatusCode.Created);

        var second = await client.PostAsJsonAsync("/api/bots", new BotInput(
            Name: "Bot 2", PhoneNumber: "+33612345678", ApiId: 2, ApiHash: ApiHash,
            PersonaId: null, CommandPrefix: null, AdminIds: null, AutoConnect: false), TestContext.Current.CancellationToken);
        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Create_with_invalid_phone_returns_400()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();

        var response = await client.PostAsJsonAsync("/api/bots", new BotInput(
            Name: "Bot invalide", PhoneNumber: "33612345678", ApiId: 1, ApiHash: ApiHash,
            PersonaId: null, CommandPrefix: null, AdminIds: null, AutoConnect: false), TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Update_with_empty_api_hash_keeps_the_old_one()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();

        var created = await client.PostAsJsonAsync("/api/bots", new BotInput(
            Name: "Bot garde", PhoneNumber: "+33612345678", ApiId: 1, ApiHash: ApiHash,
            PersonaId: null, CommandPrefix: null, AdminIds: null, AutoConnect: false), TestContext.Current.CancellationToken);
        var dto = await created.Content.ReadFromJsonAsync<BotDto>(TestContext.Current.CancellationToken);
        dto.Should().NotBeNull();
        var botId = dto.Id;

        var updated = await client.PutAsJsonAsync($"/api/bots/{botId}", new BotInput(
            Name: "Bot garde", PhoneNumber: "+33612345678", ApiId: 1, ApiHash: "",
            PersonaId: null, CommandPrefix: null, AdminIds: null, AutoConnect: false), TestContext.Current.CancellationToken);
        updated.StatusCode.Should().Be(HttpStatusCode.OK);

        var after = await client.GetFromJsonAsync<BotDto>($"/api/bots/{botId}", TestContext.Current.CancellationToken);
        after!.HasApiHash.Should().BeTrue();
    }

    [Fact]
    public async Task Delete_then_get_returns_404()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();

        var created = await client.PostAsJsonAsync("/api/bots", new BotInput(
            Name: "Bot suppr", PhoneNumber: "+33612345678", ApiId: 1, ApiHash: ApiHash,
            PersonaId: null, CommandPrefix: null, AdminIds: null, AutoConnect: false), TestContext.Current.CancellationToken);
        var dto = await created.Content.ReadFromJsonAsync<BotDto>(TestContext.Current.CancellationToken);
        dto.Should().NotBeNull();
        var botId = dto.Id;

        var deleted = await client.DeleteAsync($"/api/bots/{botId}", TestContext.Current.CancellationToken);
        deleted.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var fetched = await client.GetAsync($"/api/bots/{botId}", TestContext.Current.CancellationToken);
        fetched.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("!", HttpStatusCode.Created)]
    [InlineData("!!!", HttpStatusCode.Created)]
    [InlineData("!!!!", HttpStatusCode.BadRequest)]
    [InlineData("!a", HttpStatusCode.BadRequest)]
    [InlineData("! !", HttpStatusCode.BadRequest)]
    public async Task Command_prefix_takes_one_to_three_symbols(string prefix, HttpStatusCode expected)
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();

        var response = await client.PostAsJsonAsync("/api/bots", new BotInput(
            Name: "Bot préfixe", PhoneNumber: "+33612345678", ApiId: 1, ApiHash: ApiHash,
            PersonaId: null, CommandPrefix: prefix, AdminIds: null, AutoConnect: false),
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(expected);
    }

    [Fact]
    public async Task Create_stores_the_creation_date()
    {
        await using var factory = new ApiFactory();
        var client = factory.CreateApiClient();
        var before = DateTimeOffset.UtcNow;

        await client.PostAsJsonAsync("/api/bots", new BotInput(
            Name: "Bot daté", PhoneNumber: "+33612345678", ApiId: 1, ApiHash: ApiHash,
            PersonaId: null, CommandPrefix: null, AdminIds: null, AutoConnect: false),
            TestContext.Current.CancellationToken);

        var bot = factory.Services.GetRequiredService<BotRepository>().FindByPhone("+33612345678");
        var createdAt = DateTimeOffset.Parse(bot!.CreatedAt, CultureInfo.InvariantCulture);
        createdAt.Should().BeOnOrAfter(before).And.BeOnOrBefore(DateTimeOffset.UtcNow);
    }
}
