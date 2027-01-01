using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Miarr.Llm;

namespace Miarr.Tests;

/// <summary>The whole application in memory: its own empty data folder, fake Telegram.</summary>
public sealed class ApiFactory(IChatCompleter? completer = null) : WebApplicationFactory<Program>
{
    private readonly string _folder = Directory.CreateTempSubdirectory("miarr-test-").FullName;

    public HttpClient CreateApiClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Requested-With", "miarr");
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("DataFolder", _folder);
        builder.UseSetting("Telegram:Mode", "Fake");
        builder.UseSetting("Llm:BaseUrl", "fake");
        if (completer is not null)
        {
            builder.ConfigureTestServices(services => services.AddSingleton(completer));
        }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!Directory.Exists(_folder))
        {
            return; // Dispose runs twice (sync and async).
        }

        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }
}
