using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Miarr.Api;
using Xunit;

namespace Miarr.Tests;

public sealed class StatusTests
{
    [Fact]
    public async Task Status_tells_the_telegram_mode()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateApiClient();

        var status = await client.GetFromJsonAsync<StatusDto>("/api/status", TestContext.Current.CancellationToken);

        status!.TelegramMode.Should().Be("Fake");
    }

    [Fact]
    public async Task A_change_without_the_header_is_refused()
    {
        using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsync(new Uri("/api/personas", UriKind.Relative), null, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
