using Microsoft.Extensions.Options;

namespace Miarr.Telegram;

/// <summary>Factory for fake sessions; the witness file under {DataFolder}/sessions marks a logged-in bot.</summary>
public sealed class FakeTelegramSessionFactory : ITelegramSessionFactory
{
    private readonly string _folder;
    private readonly FakeTelegramHub _hub;

    public FakeTelegramSessionFactory(IOptions<MiarrOptions> options, FakeTelegramHub hub, TimeProvider time)
    {
        _folder = Path.Combine(options.Value.DataFolder, "sessions");
        Directory.CreateDirectory(_folder);
        _hub = hub;
    }

    public ITelegramSession Create(long botId, int apiId, string apiHash, bool backup = false) =>
        new FakeTelegramSession(botId, WitnessPath(botId, backup), _hub, backup);

    public bool HasBackup(long botId) => File.Exists(WitnessPath(botId, backup: true));

    public void DeleteSession(long botId, bool backup = false)
    {
        var path = WitnessPath(botId, backup);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private string WitnessPath(long botId, bool backup) =>
        Path.Combine(_folder, backup ? $"bot-{botId}-backup.fake" : $"bot-{botId}.fake");
}
