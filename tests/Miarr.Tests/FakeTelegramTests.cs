using AwesomeAssertions;
using Microsoft.Extensions.Options;
using Miarr.Telegram;
using Xunit;

namespace Miarr.Tests;

public sealed class FakeTelegramTests : IDisposable
{
    private readonly string _dataFolder;
    private readonly FakeTelegramHub _hub;
    private readonly FakeTelegramSessionFactory _factory;

    public FakeTelegramTests()
    {
        _dataFolder = Path.Combine(Path.GetTempPath(), "miarr-fake-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dataFolder);
        _hub = new FakeTelegramHub(TimeProvider.System);
        _factory = new FakeTelegramSessionFactory(
            Options.Create(new MiarrOptions { DataFolder = _dataFolder }),
            _hub,
            TimeProvider.System);
    }

    public void Dispose()
    {
        Directory.Delete(_dataFolder, recursive: true);
    }

    [Fact]
    public async Task Login_WithNewPhone_RequiresCodeThenConnects()
    {
        var session = _factory.Create(1, 1, "hash");

        var step = await session.LoginAsync("+33600000001");
        step.Should().Be(LoginStep.CodeRequired);

        step = await session.LoginAsync("12345");
        step.Should().Be(LoginStep.Connected);
    }

    [Fact]
    public async Task Login_WithPhoneEndingIn99_RequiresPasswordAfterCode()
    {
        var session = _factory.Create(2, 1, "hash");

        await session.LoginAsync("+33600000099");
        var step = await session.LoginAsync("12345");
        step.Should().Be(LoginStep.PasswordRequired);

        step = await session.LoginAsync("secret");
        step.Should().Be(LoginStep.Connected);
    }

    [Fact]
    public async Task Login_WithWrongCode_ThrowsThenRightCodeStillWorks()
    {
        var session = _factory.Create(3, 1, "hash");

        await session.LoginAsync("+33600000003");
        var act = () => session.LoginAsync("00000");
        await act.Should().ThrowAsync<TelegramException>();

        var step = await session.LoginAsync("12345");
        step.Should().Be(LoginStep.Connected);
    }

    [Fact]
    public async Task SecondSessionOfSameBot_ConnectsDirectly_AndDeleteSessionForcesCodeAgain()
    {
        var first = _factory.Create(4, 1, "hash");
        await first.LoginAsync("+33600000004");
        await first.LoginAsync("12345");

        var second = _factory.Create(4, 1, "hash");
        var step = await second.LoginAsync("+33600000004");
        step.Should().Be(LoginStep.Connected);

        _factory.DeleteSession(4);
        var third = _factory.Create(4, 1, "hash");
        step = await third.LoginAsync("+33600000004");
        step.Should().Be(LoginStep.CodeRequired);
    }

    [Fact]
    public async Task SentAndReceivedMessages_NeverShareAnId()
    {
        var session = _factory.Create(6, 1, "hash");
        await session.LoginAsync("+33600000006");
        await session.LoginAsync("12345");

        var received = new List<int>();
        session.OnMessage = message =>
        {
            received.Add(message.MessageId);
            return Task.CompletedTask;
        };

        var sent = await session.SendTextAsync(2001, "bonjour");
        await _hub.InjectAsync(6, chatId: 3001, senderId: 42, text: "/ping");

        received.Should().ContainSingle().Which.Should().BeGreaterThan(sent);
    }

    [Fact]
    public async Task InjectAsync_NotifiesAttachedSession_WithRightChatAndText()
    {
        var session = _factory.Create(5, 1, "hash");
        await session.LoginAsync("+33600000005");
        await session.LoginAsync("12345");

        IncomingMessage? received = null;
        session.OnMessage = message =>
        {
            received = message;
            return Task.CompletedTask;
        };

        await _hub.InjectAsync(5, chatId: 2001, senderId: 42, text: "Bonjour !");

        received.Should().NotBeNull();
        received.ChatId.Should().Be(2001);
        received.Text.Should().Be("Bonjour !");
        received.SenderId.Should().Be(42);
    }
}
