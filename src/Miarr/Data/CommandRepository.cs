using Dapper;

namespace Miarr.Data;

/// <summary>CRUD for the bot_command table.</summary>
public sealed class CommandRepository(Database database)
{
    public IReadOnlyList<BotCommand> GetByBot(long botId)
    {
        using var connection = database.Open();
        return connection.Query<BotCommand>(
            "SELECT * FROM bot_command WHERE bot_id = @BotId ORDER BY name", new { BotId = botId }).AsList();
    }

    public BotCommand? Get(long id)
    {
        using var connection = database.Open();
        return connection.QueryFirstOrDefault<BotCommand>("SELECT * FROM bot_command WHERE id = @Id", new { Id = id });
    }

    public BotCommand? Find(long botId, string name)
    {
        using var connection = database.Open();
        return connection.QueryFirstOrDefault<BotCommand>(
            "SELECT * FROM bot_command WHERE bot_id = @BotId AND name = @Name",
            new { BotId = botId, Name = name });
    }

    public long Insert(BotCommand command)
    {
        using var connection = database.Open();
        return connection.ExecuteScalar<long>(
            """
            INSERT INTO bot_command (bot_id, name, kind, response, enabled)
            VALUES (@BotId, @Name, @Kind, @Response, @Enabled);
            SELECT last_insert_rowid();
            """,
            command);
    }

    public bool Update(BotCommand command)
    {
        using var connection = database.Open();
        var rows = connection.Execute(
            """
            UPDATE bot_command SET name = @Name, kind = @Kind, response = @Response, enabled = @Enabled
            WHERE id = @Id
            """,
            command);
        return rows > 0;
    }

    public bool Delete(long id)
    {
        using var connection = database.Open();
        var rows = connection.Execute("DELETE FROM bot_command WHERE id = @Id", new { Id = id });
        return rows > 0;
    }
}
