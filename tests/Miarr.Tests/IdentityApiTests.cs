using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Miarr.Api;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Miarr.Tests;

public sealed class IdentityApiTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("miarr-identity").FullName;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private WebApplicationFactory<Program> App(string logoFile) => new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
    {
        builder.UseSetting("DataFolder", _folder);
        builder.UseSetting("Telegram:Mode", "Fake");
        builder.UseSetting("Identity:Name", "My lab");
        builder.UseSetting("Identity:LogoFile", logoFile);
    });

    [Fact]
    public async Task Status_gives_the_name_and_the_picture_of_the_deployment()
    {
        var file = Path.Combine(_folder, "lab.png");
        await File.WriteAllBytesAsync(file, [1, 2, 3], Token);
        await using var app = App(file);
        using var client = app.CreateClient();

        var status = await client.GetFromJsonAsync<StatusDto>("/api/status", Token);
        var logo = await client.GetAsync("/api/identity/logo", Token);

        status!.Name.Should().Be("My lab");
        status.LogoUrl.Should().Be("/api/identity/logo");
        logo.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
    }

    [Theory]
    [InlineData("lab.svg")]
    [InlineData("missing.png")]
    public async Task A_picture_that_cannot_be_used_is_not_offered(string name)
    {
        await File.WriteAllTextAsync(Path.Combine(_folder, "lab.svg"), "<svg/>", Token);
        await using var app = App(Path.Combine(_folder, name));
        using var client = app.CreateClient();

        var status = await client.GetFromJsonAsync<StatusDto>("/api/status", Token);
        var logo = await client.GetAsync("/api/identity/logo", Token);

        status!.LogoUrl.Should().BeNull();
        logo.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }
}
