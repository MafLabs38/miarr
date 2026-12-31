using Dapper;

namespace Miarr.Data;

/// <summary>CRUD for the bot table.</summary>
public sealed class BotRepository(Database database)
{
    public IReadOnlyList<Bot> GetAll()
    {
        using var connection = database.Open();
        return connection.Query<Bot>("SELECT * FROM bot ORDER BY name").AsList();
    }

    public Bot? Get(long id)
    {
        using var connection = database.Open();
        return connection.QueryFirstOrDefault<Bot>("SELECT * FROM bot WHERE id = @Id", new { Id = id });
    }

    public Bot? FindByPhone(string phoneNumber)
    {
        using var connection = database.Open();
        return connection.QueryFirstOrDefault<Bot>(
            "SELECT * FROM bot WHERE phone_number = @Phone", new { Phone = phoneNumber });
    }

    public long Insert(Bot bot)
    {
        using var connection = database.Open();
        return connection.ExecuteScalar<long>(
            """
            INSERT INTO bot (name, phone_number, api_id, api_hash, persona_id, command_prefix, admin_ids, auto_connect, keep_backup, created_at)
            VALUES (@Name, @PhoneNumber, @ApiId, @ApiHash, @PersonaId, @CommandPrefix, @AdminIds, @AutoConnect, @KeepBackup, @CreatedAt);
            SELECT last_insert_rowid();
            """,
            bot);
    }

    public bool Update(Bot bot)
    {
        using var connection = database.Open();
        var rows = connection.Execute(
            """
            UPDATE bot
            SET name = @Name, phone_number = @PhoneNumber, api_id = @ApiId, api_hash = @ApiHash,
                persona_id = @PersonaId, command_prefix = @CommandPrefix, admin_ids = @AdminIds,
                auto_connect = @AutoConnect, keep_backup = @KeepBackup
            WHERE id = @Id
            """,
            bot);
        return rows > 0;
    }

    public bool Delete(long id)
    {
        using var connection = database.Open();
        var rows = connection.Execute("DELETE FROM bot WHERE id = @Id", new { Id = id });
        return rows > 0;
    }

    public void SetPersona(long botId, long? personaId)
    {
        using var connection = database.Open();
        connection.Execute(
            "UPDATE bot SET persona_id = @PersonaId WHERE id = @BotId",
            new { BotId = botId, PersonaId = personaId });
    }
}
