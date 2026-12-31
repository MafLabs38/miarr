using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace Miarr.Data;

/// <summary>The SQLite database: one file, a schema versioned with PRAGMA user_version.</summary>
public sealed class Database
{
    // Each entry moves the schema one version up. Never edit one that was released: add the next.
    private static readonly string[] Migrations =
    [
        """
        CREATE TABLE persona (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            name TEXT NOT NULL UNIQUE,
            system_prompt TEXT NOT NULL,
            model TEXT NOT NULL DEFAULT '',
            temperature REAL NOT NULL DEFAULT 0.8,
            max_tokens INTEGER NOT NULL DEFAULT 300
        );
        CREATE TABLE bot (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            name TEXT NOT NULL,
            phone_number TEXT NOT NULL UNIQUE,
            api_id INTEGER NOT NULL,
            api_hash TEXT NOT NULL,
            persona_id INTEGER NULL REFERENCES persona(id) ON DELETE SET NULL,
            command_prefix TEXT NOT NULL DEFAULT '/',
            admin_ids TEXT NOT NULL DEFAULT '',
            auto_connect INTEGER NOT NULL DEFAULT 0,
            created_at TEXT NOT NULL
        );
        CREATE TABLE bot_job (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            bot_id INTEGER NOT NULL REFERENCES bot(id) ON DELETE CASCADE,
            kind TEXT NOT NULL,
            chat_id INTEGER NOT NULL,
            min_minutes INTEGER NOT NULL,
            max_minutes INTEGER NOT NULL,
            min_message_length INTEGER NOT NULL DEFAULT 10,
            enabled INTEGER NOT NULL DEFAULT 0,
            next_run_at TEXT NULL,
            last_run_at TEXT NULL,
            last_error TEXT NULL
        );
        CREATE TABLE bot_command (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            bot_id INTEGER NOT NULL REFERENCES bot(id) ON DELETE CASCADE,
            name TEXT NOT NULL,
            kind TEXT NOT NULL,
            response TEXT NOT NULL,
            enabled INTEGER NOT NULL DEFAULT 1,
            UNIQUE (bot_id, name)
        );
        CREATE TABLE activity (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            bot_id INTEGER NOT NULL REFERENCES bot(id) ON DELETE CASCADE,
            at TEXT NOT NULL,
            kind TEXT NOT NULL,
            chat_id INTEGER NULL,
            summary TEXT NOT NULL,
            success INTEGER NOT NULL,
            error TEXT NULL
        );
        CREATE INDEX ix_activity_bot ON activity(bot_id, id);
        """,
        """
        CREATE TABLE aquarium (
            id INTEGER PRIMARY KEY AUTOINCREMENT,
            name TEXT NOT NULL,
            chat_id INTEGER NOT NULL,
            language TEXT NOT NULL DEFAULT 'fr',
            scene TEXT NOT NULL DEFAULT '',
            min_seconds INTEGER NOT NULL,
            max_seconds INTEGER NOT NULL,
            history INTEGER NOT NULL,
            max_in_row INTEGER NOT NULL,
            listen_humans INTEGER NOT NULL DEFAULT 1,
            enabled INTEGER NOT NULL DEFAULT 0
        );
        CREATE TABLE aquarium_member (
            aquarium_id INTEGER NOT NULL REFERENCES aquarium(id) ON DELETE CASCADE,
            bot_id INTEGER NOT NULL REFERENCES bot(id) ON DELETE CASCADE,
            PRIMARY KEY (aquarium_id, bot_id)
        );
        """,
        """
        ALTER TABLE aquarium ADD COLUMN stickers INTEGER NOT NULL DEFAULT 0;
        ALTER TABLE aquarium ADD COLUMN sticker_min_minutes INTEGER NOT NULL DEFAULT 10;
        ALTER TABLE aquarium ADD COLUMN sticker_max_minutes INTEGER NOT NULL DEFAULT 30;
        """,
        "ALTER TABLE bot ADD COLUMN keep_backup INTEGER NOT NULL DEFAULT 1;",
    ];

    private readonly string _connectionString;

    public Database(IOptions<MiarrOptions> options)
    {
        Directory.CreateDirectory(options.Value.DataFolder);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(options.Value.DataFolder, "miarr.db"),
            ForeignKeys = true,
        }.ToString();
        DefaultTypeMap.MatchNamesWithUnderscores = true;
    }

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "S2077", Justification = "PRAGMA takes no parameter; the value is an integer computed here.")]
    public void Migrate()
    {
        using var connection = Open();
        connection.Execute("PRAGMA journal_mode = WAL;");
        var version = connection.ExecuteScalar<long>("PRAGMA user_version;");
        for (var next = (int)version; next < Migrations.Length; next++)
        {
            using var transaction = connection.BeginTransaction();
            connection.Execute(Migrations[next], transaction: transaction);
            connection.Execute($"PRAGMA user_version = {next + 1};", transaction: transaction);
            transaction.Commit();
        }
    }
}
