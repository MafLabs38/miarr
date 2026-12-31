using Dapper;

namespace Miarr.Data;

/// <summary>CRUD for the aquarium table and its members.</summary>
public sealed class AquariumRepository(Database database)
{
    public IReadOnlyList<Aquarium> GetAll()
    {
        using var connection = database.Open();
        return connection.Query<Aquarium>("SELECT * FROM aquarium ORDER BY id").AsList();
    }

    public Aquarium? Get(long id)
    {
        using var connection = database.Open();
        return connection.QueryFirstOrDefault<Aquarium>("SELECT * FROM aquarium WHERE id = @Id", new { Id = id });
    }

    public IReadOnlyList<long> Members(long id)
    {
        using var connection = database.Open();
        return connection.Query<long>("SELECT bot_id FROM aquarium_member WHERE aquarium_id = @Id ORDER BY bot_id", new { Id = id }).AsList();
    }

    public long Insert(Aquarium aquarium, IReadOnlyList<long> botIds)
    {
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction();
        var id = connection.ExecuteScalar<long>(
            """
            INSERT INTO aquarium (name, chat_id, language, scene, min_seconds, max_seconds, history, max_in_row, listen_humans, enabled,
                                  stickers, sticker_min_minutes, sticker_max_minutes)
            VALUES (@Name, @ChatId, @Language, @Scene, @MinSeconds, @MaxSeconds, @History, @MaxInRow, @ListenHumans, @Enabled,
                    @Stickers, @StickerMinMinutes, @StickerMaxMinutes);
            SELECT last_insert_rowid();
            """,
            aquarium,
            transaction);
        connection.Execute(
            "INSERT INTO aquarium_member (aquarium_id, bot_id) VALUES (@Id, @BotId)",
            botIds.Select(botId => new { Id = id, BotId = botId }),
            transaction);
        transaction.Commit();
        return id;
    }

    public bool Update(Aquarium aquarium, IReadOnlyList<long> botIds)
    {
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction();
        var rows = connection.Execute(
            """
            UPDATE aquarium
            SET name = @Name, chat_id = @ChatId, language = @Language, scene = @Scene, min_seconds = @MinSeconds,
                max_seconds = @MaxSeconds, history = @History, max_in_row = @MaxInRow, listen_humans = @ListenHumans,
                enabled = @Enabled, stickers = @Stickers, sticker_min_minutes = @StickerMinMinutes,
                sticker_max_minutes = @StickerMaxMinutes
            WHERE id = @Id
            """,
            aquarium,
            transaction);
        if (rows == 0)
        {
            return false;
        }

        connection.Execute("DELETE FROM aquarium_member WHERE aquarium_id = @Id", new { aquarium.Id }, transaction);
        connection.Execute(
            "INSERT INTO aquarium_member (aquarium_id, bot_id) VALUES (@Id, @BotId)",
            botIds.Select(botId => new { aquarium.Id, BotId = botId }),
            transaction);
        transaction.Commit();
        return true;
    }

    public bool Delete(long id)
    {
        using var connection = database.Open();
        return connection.Execute("DELETE FROM aquarium WHERE id = @Id", new { Id = id }) > 0;
    }
}
