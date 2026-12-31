using Miarr.Telegram;

namespace Miarr.Bots;

public interface IMessageHandler
{
    Task HandleAsync(BotRuntime runtime, IncomingMessage message);
}
