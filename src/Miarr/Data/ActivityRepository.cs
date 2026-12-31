using System.Globalization;
using Dapper;

namespace Miarr.Data;

/// <summary>Append-only activity log, capped at 500 rows per bot.</summary>
public sealed class ActivityRepository(Database database, TimeProvider timeProvider)
{
    public void Add(long botId, string kind, string summary, long? chatId = null, string? error = null)
    {
        var at = timeProvider.GetUtcNow().ToString("O", CultureInfo.InvariantCulture);
        using var connection = database.Open();
        connection.Execute(
            """
            INSERT INTO activity (bot_id, at, kind, chat_id, summary, success, error)
            VALUES (@BotId, @At, @Kind, @ChatId, @Summary, @Success, @Error)
            """,
            new { BotId = botId, At = at, Kind = kind, ChatId = chatId, Summary = summary, Success = error is null, Error = error });
        connection.Execute(
            """
            DELETE FROM activity
            WHERE bot_id = @BotId
              AND id NOT IN (SELECT id FROM activity WHERE bot_id = @BotId ORDER BY id DESC LIMIT 500)
            """,
            new { BotId = botId });
    }

    public IReadOnlyList<Activity> GetLatest(long? botId, int limit)
    {
        using var connection = database.Open();
        if (botId is null)
        {
            return connection.Query<Activity>(
                "SELECT * FROM activity ORDER BY id DESC LIMIT @Limit", new { Limit = limit }).AsList();
        }

        return connection.Query<Activity>(
            "SELECT * FROM activity WHERE bot_id = @BotId ORDER BY id DESC LIMIT @Limit",
            new { BotId = botId.Value, Limit = limit }).AsList();
    }
}
