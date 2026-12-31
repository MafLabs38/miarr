using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using Miarr.Bots;
using Miarr.Telegram;
using Xunit;

namespace Miarr.Tests;

public sealed class BotRuntimeTests
{
    private readonly FakeTimeProvider _time = new();
    private readonly StubSession _session = new();

    private sealed class StubSession : ITelegramSession
    {
        private int _nextId;
        public List<string> Sent { get; } = [];
        public Exception? NextSendError { get; set; }
        public long SelfId => 1;
        public string DisplayName => "Stub";
        public Func<IncomingMessage, Task>? OnMessage { get; set; }
        public Task<LoginStep> LoginAsync(string value) => Task.FromResult(LoginStep.Connected);
        public Task<IReadOnlyList<ChatInfo>> GetChatsAsync() => Task.FromResult<IReadOnlyList<ChatInfo>>([]);
        public Task<string?> GetLastIncomingTextAsync(long chatId, int minLength) => Task.FromResult<string?>(null);

        public Task<IReadOnlyList<ChatMessage>> GetMessagesAsync(long chatId, int limit) => Task.FromResult<IReadOnlyList<ChatMessage>>([]);
        public Task<MediaFile?> GetMediaAsync(long chatId, int messageId) => Task.FromResult<MediaFile?>(null);
        public Task<MediaFile?> GetPhotoAsync(long peerId) => Task.FromResult<MediaFile?>(null);

        public Task<int> SendTextAsync(long chatId, string text, int replyToMessageId = 0)
        {
            if (NextSendError is { } error)
            {
                NextSendError = null;
                throw error;
            }

            Sent.Add(text);
            return Task.FromResult(++_nextId);
        }

        public Task SendRandomStickerAsync(long chatId) => Task.CompletedTask;
        public void Dispose() { }
    }

    private async Task<BotRuntime> ConnectedAsync()
    {
        var runtime = new BotRuntime(1, _session, _time);
        await runtime.ConnectAsync("+10000000000");
        return runtime;
    }

    [Fact]
    public async Task Sending_before_connecting_is_refused()
    {
        using var runtime = new BotRuntime(1, _session, _time);

        var send = () => runtime.SendTextAsync(1, "salut", "/");

        await send.Should().ThrowAsync<BotNotConnectedException>();
    }

    [Fact]
    public async Task The_command_prefix_is_removed_from_outgoing_text()
    {
        using var runtime = await ConnectedAsync();

        (await runtime.SendTextAsync(5, "//ping", "/")).Should().BeTrue();

        _session.Sent.Should().Equal("ping");
    }

    [Fact]
    public async Task A_text_made_of_the_prefix_only_is_not_sent()
    {
        using var runtime = await ConnectedAsync();

        (await runtime.SendTextAsync(5, "/", "/")).Should().BeFalse();

        _session.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task At_most_twenty_sends_per_minute()
    {
        using var runtime = await ConnectedAsync();
        for (var i = 0; i < 20; i++)
        {
            (await runtime.SendTextAsync(5, "m", "/")).Should().BeTrue();
        }

        (await runtime.SendTextAsync(5, "m", "/")).Should().BeFalse();
        (await runtime.SendStickerAsync(5)).Should().BeFalse();

        _time.Advance(TimeSpan.FromSeconds(60));
        (await runtime.SendTextAsync(5, "m", "/")).Should().BeTrue();
    }

    [Fact]
    public async Task A_flood_wait_mutes_the_bot_for_its_duration()
    {
        using var runtime = await ConnectedAsync();
        _session.NextSendError = new FloodWaitException(30);

        var send = () => runtime.SendTextAsync(5, "x", "/");
        await send.Should().ThrowAsync<FloodWaitException>();

        (await runtime.SendTextAsync(5, "x", "/")).Should().BeFalse();
        _time.Advance(TimeSpan.FromSeconds(30));
        (await runtime.SendTextAsync(5, "x", "/")).Should().BeTrue();
    }

    [Fact]
    public async Task Own_messages_are_known_per_chat()
    {
        using var runtime = await ConnectedAsync();

        await runtime.SendTextAsync(5, "a", "/");

        runtime.IsOwnMessage(5, 1).Should().BeTrue();
        runtime.IsOwnMessage(6, 1).Should().BeFalse();
    }
}
