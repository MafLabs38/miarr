using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using Miarr.Data;

namespace Miarr.Tests;

/// <summary>A migrated SQLite database in a temp folder, deleted on dispose.</summary>
public sealed class TempDatabase : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "miarr-tests-" + Guid.NewGuid().ToString("N"));

    public Database Database { get; }

    public TempDatabase()
    {
        Directory.CreateDirectory(folder);
        Database = new Database(Options.Create(new MiarrOptions { DataFolder = folder }));
        Database.Migrate();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
