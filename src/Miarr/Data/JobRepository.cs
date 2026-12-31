using Dapper;

namespace Miarr.Data;

/// <summary>CRUD for the bot_job table.</summary>
public sealed class JobRepository(Database database)
{
    public IReadOnlyList<BotJob> GetByBot(long botId)
    {
        using var connection = database.Open();
        return connection.Query<BotJob>(
            "SELECT * FROM bot_job WHERE bot_id = @BotId ORDER BY id", new { BotId = botId }).AsList();
    }

    public IReadOnlyList<BotJob> GetEnabled()
    {
        using var connection = database.Open();
        return connection.Query<BotJob>(
            "SELECT * FROM bot_job WHERE enabled = 1 ORDER BY bot_id, id").AsList();
    }

    public BotJob? Get(long id)
    {
        using var connection = database.Open();
        return connection.QueryFirstOrDefault<BotJob>("SELECT * FROM bot_job WHERE id = @Id", new { Id = id });
    }

    public long Insert(BotJob job)
    {
        using var connection = database.Open();
        return connection.ExecuteScalar<long>(
            """
            INSERT INTO bot_job (bot_id, kind, chat_id, min_minutes, max_minutes, min_message_length, enabled, next_run_at, last_run_at, last_error)
            VALUES (@BotId, @Kind, @ChatId, @MinMinutes, @MaxMinutes, @MinMessageLength, @Enabled, @NextRunAt, @LastRunAt, @LastError);
            SELECT last_insert_rowid();
            """,
            job);
    }

    public bool Update(BotJob job)
    {
        using var connection = database.Open();
        var rows = connection.Execute(
            """
            UPDATE bot_job
            SET kind = @Kind, chat_id = @ChatId, min_minutes = @MinMinutes, max_minutes = @MaxMinutes,
                min_message_length = @MinMessageLength, enabled = @Enabled, next_run_at = @NextRunAt,
                last_run_at = @LastRunAt, last_error = @LastError
            WHERE id = @Id
            """,
            job);
        return rows > 0;
    }

    public bool Delete(long id)
    {
        using var connection = database.Open();
        var rows = connection.Execute("DELETE FROM bot_job WHERE id = @Id", new { Id = id });
        return rows > 0;
    }

    public void SetRun(long id, string? nextRunAt, string? lastRunAt, string? lastError)
    {
        using var connection = database.Open();
        connection.Execute(
            """
            UPDATE bot_job SET next_run_at = @NextRunAt, last_run_at = @LastRunAt, last_error = @LastError
            WHERE id = @Id
            """,
            new { Id = id, NextRunAt = nextRunAt, LastRunAt = lastRunAt, LastError = lastError });
    }

    /// <summary>Enables or disables every job of a bot; disabling also clears the pending run.</summary>
    public void SetEnabledForBot(long botId, bool enabled)
    {
        using var connection = database.Open();
        connection.Execute(
            """
            UPDATE bot_job
            SET enabled = @Enabled, next_run_at = CASE WHEN @Enabled = 1 THEN next_run_at ELSE NULL END
            WHERE bot_id = @BotId
            """,
            new { BotId = botId, Enabled = enabled });
    }

    public int CountEnabled(long botId)
    {
        using var connection = database.Open();
        return connection.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM bot_job WHERE bot_id = @BotId AND enabled = 1", new { BotId = botId });
    }
}
