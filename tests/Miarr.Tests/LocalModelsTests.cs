using System.Net;
using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.Options;
using Miarr.Llm;
using Xunit;

namespace Miarr.Tests;

public sealed class LocalModelsTests
{
    private const string Listing = """{"data":[{"id":"b","status":{"value":"sleeping"}},{"id":"a","status":{"value":"unloaded"}}]}""";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private sealed class Server(string listing) : HttpMessageHandler
    {
        public List<string> Calls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            Calls.Add($"{request.Method} {request.RequestUri} {body}".Trim());
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(listing, Encoding.UTF8, "application/json") };
        }
    }

    private static LocalModels Models(Server server, string url = "http://llm.test:8080/") =>
        new(new HttpClient(server), Options.Create(new MiarrOptions { Llm = new LlmOptions { ManagementUrl = url, DefaultModel = "par-defaut" } }));

    [Fact]
    public async Task The_models_of_the_server_are_listed_by_name()
    {
        var models = await Models(new Server(Listing)).ListAsync(Token);

        models.Should().Equal(new LocalModel("a", "unloaded"), new LocalModel("b", "sleeping"));
    }

    [Fact]
    public async Task Start_and_stop_call_the_router()
    {
        var server = new Server(Listing);

        await Models(server).LoadAsync("a", Token);
        await Models(server).UnloadAsync("a", Token);

        server.Calls.Should().Equal(
            """POST http://llm.test:8080/models/load {"model":"a"}""",
            """POST http://llm.test:8080/models/unload {"model":"a"}""");
    }

    [Fact]
    public async Task A_persona_without_model_uses_the_started_one()
    {
        var model = await Models(new Server(Listing)).ResolveAsync("", Token);

        model.Should().Be("b");
    }

    [Fact]
    public async Task With_no_started_model_the_error_says_what_to_do()
    {
        var models = Models(new Server("""{"data":[{"id":"a","status":{"value":"unloaded"}}]}"""));

        var act = () => models.ResolveAsync("", Token);

        await act.Should().ThrowAsync<LlmException>().WithMessage("*page Modèle*");
    }

    [Fact]
    public async Task Without_a_local_server_the_default_model_is_used()
    {
        var model = await Models(new Server(Listing), url: "").ResolveAsync("", Token);

        model.Should().Be("par-defaut");
    }
}
