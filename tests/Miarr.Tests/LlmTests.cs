using System.Net;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.Options;
using Miarr.Data;
using Miarr.Llm;
using Xunit;

namespace Miarr.Tests;

public sealed class LlmTests
{
    private const string Reply = """{"choices":[{"message":{"content":"  Salut !  "}}]}""";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }
        public string RequestBody { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            RequestBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private static IOptions<MiarrOptions> Settings(LlmOptions? llm = null) =>
        Options.Create(new MiarrOptions { Llm = llm ?? new LlmOptions { BaseUrl = "http://llm.test/v1/", ApiKey = "k" } });

    private static Task<string> CompleteAsync(StubHandler handler, LlmOptions? llm = null) =>
        new OpenAiChatCompleter(new HttpClient(handler), Settings(llm))
            .CompleteAsync("m", 0.5, 42, [new ChatTurn("user", "Coucou")], Token);

    [Fact]
    public async Task The_request_follows_the_openai_protocol()
    {
        var handler = new StubHandler(HttpStatusCode.OK, Reply);

        var reply = await CompleteAsync(handler);

        reply.Should().Be("Salut !");
        handler.Request!.RequestUri.Should().Be(new Uri("http://llm.test/v1/chat/completions"));
        handler.Request.Headers.Authorization!.ToString().Should().Be("Bearer k");
        using var json = JsonDocument.Parse(handler.RequestBody);
        json.RootElement.GetProperty("max_tokens").GetInt32().Should().Be(42);
        json.RootElement.GetProperty("model").GetString().Should().Be("m");
        json.RootElement.GetProperty("messages")[0].GetProperty("role").GetString().Should().Be("user");
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, Reply)]
    [InlineData(HttpStatusCode.OK, "{}")]
    [InlineData(HttpStatusCode.OK, "not json")]
    public async Task A_bad_answer_is_an_error(HttpStatusCode status, string body)
    {
        var complete = () => CompleteAsync(new StubHandler(status, body));

        await complete.Should().ThrowAsync<LlmException>();
    }

    [Fact]
    public async Task The_public_service_needs_a_key()
    {
        var complete = () => CompleteAsync(new StubHandler(HttpStatusCode.OK, Reply), new LlmOptions());

        (await complete.Should().ThrowAsync<LlmException>()).WithMessage("Clé LLM non configurée");
    }

    [Fact]
    public async Task The_key_can_come_from_a_file()
    {
        var file = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(file, "from-file\n", Token);
            var handler = new StubHandler(HttpStatusCode.OK, Reply);

            await CompleteAsync(handler, new LlmOptions { ApiKeyFile = file });

            handler.Request!.Headers.Authorization!.Parameter.Should().Be("from-file");
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public async Task A_persona_without_a_model_uses_the_default_one()
    {
        var handler = new StubHandler(HttpStatusCode.OK, Reply);
        var responder = new PersonaResponder(new OpenAiChatCompleter(new HttpClient(handler), Settings()), new LocalModels(new HttpClient(), Settings()));

        await responder.ReplyAsync(new Persona { SystemPrompt = "Sois bref." }, "Burgers ?", Token);

        handler.RequestBody.Should().Contain("gpt-4o-mini").And.Contain("Sois bref.").And.Contain("Burgers ?");
    }

    [Fact]
    public async Task The_fake_completer_quotes_the_message()
    {
        var reply = await new FakeChatCompleter().CompleteAsync("m", 1, 1, [new ChatTurn("user", "Coucou")], Token);

        reply.Should().Be("Réponse simulée à : Coucou");
    }
}
