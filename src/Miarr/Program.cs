using System.Security.Cryptography;
using System.Text;
using Miarr;
using Miarr.Api;
using Miarr.Bots;
using Miarr.Data;
using Miarr.Llm;
using Miarr.Telegram;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddEnvironmentVariables(prefix: "MIARR__");
builder.Services.Configure<MiarrOptions>(builder.Configuration);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<Database>();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();

// Register new services here (one line each).
builder.Services.AddSingleton<PersonaRepository>();
builder.Services.AddSingleton<BotRepository>();
builder.Services.AddSingleton<ActivityRepository>();
builder.Services.AddSingleton<JobRepository>();
builder.Services.AddSingleton<CommandRepository>();
builder.Services.AddSingleton<AquariumRepository>();
builder.Services.AddSingleton<FakeTelegramHub>();
if (string.Equals(builder.Configuration["Telegram:Mode"], "Fake", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddSingleton<ITelegramSessionFactory, FakeTelegramSessionFactory>();
}
else
{
    builder.Services.AddSingleton<ITelegramSessionFactory, WTelegramSessionFactory>();
}

builder.Services.AddSingleton<IMessageHandler, CommandRouter>();
builder.Services.AddSingleton<BotSupervisor>();
builder.Services.AddHostedService(p => p.GetRequiredService<BotSupervisor>());

if (string.Equals(builder.Configuration["Llm:BaseUrl"], "fake", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddSingleton<IChatCompleter, FakeChatCompleter>();
}
else
{
    builder.Services.AddHttpClient<IChatCompleter, OpenAiChatCompleter>(c => c.Timeout = TimeSpan.FromSeconds(120));
}

builder.Services.AddHttpClient<LocalModels>(c => c.Timeout = TimeSpan.FromSeconds(10));

builder.Services.AddTransient<PersonaResponder>();

builder.Services.AddSingleton<JobRunner>();
builder.Services.AddHostedService<JobScheduler>();
builder.Services.AddSingleton<AquariumRunner>();
builder.Services.AddHostedService<AquariumScheduler>();
builder.Services.AddSingleton<SessionKeeper>();
builder.Services.AddHostedService<SessionKeeperScheduler>();

var app = builder.Build();

app.Services.GetRequiredService<Database>().Migrate();
DefaultPersonas.Seed(app.Services.GetRequiredService<PersonaRepository>());

app.UseExceptionHandler();
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["Referrer-Policy"] = "no-referrer";
    headers["Content-Security-Policy"] = "default-src 'self'; img-src 'self' data:; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
    await next();
});

// Optional basic authentication; the health checks stay open.
app.Use(async (context, next) =>
{
    var auth = context.RequestServices.GetRequiredService<IOptions<MiarrOptions>>().Value.Auth;
    if (auth.PasswordFile.Length == 0 || context.Request.Path.StartsWithSegments("/health", StringComparison.Ordinal))
    {
        await next();
        return;
    }

    var password = (await File.ReadAllTextAsync(auth.PasswordFile)).Trim();
    var expected = "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes($"{auth.UserName}:{password}"));
    var actual = context.Request.Headers.Authorization.ToString();
    if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(actual), Encoding.UTF8.GetBytes(expected)))
    {
        context.Response.Headers.WWWAuthenticate = "Basic realm=\"Miarr\"";
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return;
    }

    await next();
});

// A form on another site cannot set this header, so it cannot act through the SSO cookie.
app.Use(async (context, next) =>
{
    var isChange = !HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method);
    if (isChange && context.Request.Path.StartsWithSegments("/api", StringComparison.Ordinal) && context.Request.Headers["X-Requested-With"] != "miarr")
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return;
    }

    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapMiarrApi();
app.Map("/api/{**rest}", () => Results.NotFound()); // unknown API paths must not fall back to the page
app.MapGet("/health/live", () => Results.Ok("live"));
app.MapFallbackToFile("index.html");

await app.RunAsync();

/// <summary>Visible to the tests (WebApplicationFactory).</summary>
public partial class Program
{
    protected Program()
    {
    }
}
