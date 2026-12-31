using Dapper;

namespace Miarr.Data;

/// <summary>CRUD for the persona table.</summary>
public sealed class PersonaRepository(Database database)
{
    public IReadOnlyList<Persona> GetAll()
    {
        using var connection = database.Open();
        return connection.Query<Persona>("SELECT * FROM persona ORDER BY name").AsList();
    }

    public Persona? Get(long id)
    {
        using var connection = database.Open();
        return connection.QueryFirstOrDefault<Persona>("SELECT * FROM persona WHERE id = @Id", new { Id = id });
    }

    public Persona? FindByName(string name)
    {
        using var connection = database.Open();
        return connection.QueryFirstOrDefault<Persona>(
            "SELECT * FROM persona WHERE name = @Name COLLATE NOCASE", new { Name = name });
    }

    public long Insert(Persona persona)
    {
        using var connection = database.Open();
        return connection.ExecuteScalar<long>(
            """
            INSERT INTO persona (name, system_prompt, model, temperature, max_tokens)
            VALUES (@Name, @SystemPrompt, @Model, @Temperature, @MaxTokens);
            SELECT last_insert_rowid();
            """,
            persona);
    }

    public bool Update(Persona persona)
    {
        using var connection = database.Open();
        var rows = connection.Execute(
            """
            UPDATE persona
            SET name = @Name, system_prompt = @SystemPrompt, model = @Model,
                temperature = @Temperature, max_tokens = @MaxTokens
            WHERE id = @Id
            """,
            persona);
        return rows > 0;
    }

    public bool Delete(long id)
    {
        using var connection = database.Open();
        var rows = connection.Execute("DELETE FROM persona WHERE id = @Id", new { Id = id });
        return rows > 0;
    }
}
