using Microsoft.Extensions.Options;

namespace Miarr.Telegram;

/// <summary>Real sessions: a main and a backup session file per bot, kept between restarts.</summary>
public sealed class WTelegramSessionFactory : ITelegramSessionFactory
{
    private readonly string _folder;

    public WTelegramSessionFactory(IOptions<MiarrOptions> options, ILoggerFactory loggers)
    {
        _folder = Path.Combine(options.Value.DataFolder, "sessions");
        Directory.CreateDirectory(_folder);
        var logger = loggers.CreateLogger("WTelegram");
        WTelegram.Helpers.Log = (level, message) =>
        {
            if (level >= (int)LogLevel.Warning)
            {
                logger.Log((LogLevel)level, "{Message}", message);
            }
        };
    }

    public ITelegramSession Create(long botId, int apiId, string apiHash, bool backup = false) =>
        new WTelegramSession(apiId, apiHash, SessionPath(botId, backup));

    public bool HasBackup(long botId) => File.Exists(SessionPath(botId, backup: true));

    public void DeleteSession(long botId, bool backup = false) => File.Delete(SessionPath(botId, backup));

    private string SessionPath(long botId, bool backup) =>
        Path.Combine(_folder, backup ? $"bot-{botId}-backup.session" : $"bot-{botId}.session");
}
