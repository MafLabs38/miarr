using Miarr.Data;
using Microsoft.Extensions.Options;

namespace Miarr.Api;

public static class Endpoints
{
    public static void MapMiarrApi(this WebApplication app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/status", (IOptions<MiarrOptions> options) =>
        {
            var llm = options.Value.Llm;
            var version = typeof(Database).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
            // A local server (other base URL) may need no key.
            var configured = llm.ApiKey.Length > 0 || llm.ApiKeyFile.Length > 0 || llm.BaseUrl != new LlmOptions().BaseUrl;
            var identity = options.Value.Identity;
            var name = identity.Name.Length > 0 ? identity.Name : "Miarr";
            var logo = LogoType(identity.LogoFile) is not null && File.Exists(identity.LogoFile) ? "/api/identity/logo" : null;
            return new StatusDto(version, options.Value.Telegram.IsFake ? "Fake" : "Real", configured, name, logo);
        });

        api.MapGet("/identity/logo", (IOptions<MiarrOptions> options) =>
        {
            var file = options.Value.Identity.LogoFile;
            return LogoType(file) is { } type && File.Exists(file) ? Results.File(Path.GetFullPath(file), type) : Results.NotFound();
        });

        api.MapPersonaEndpoints();
        api.MapBotEndpoints();
        api.MapChatEndpoints();
        api.MapCommandEndpoints();
        api.MapJobEndpoints();
        api.MapAquariumEndpoints();
        api.MapModelEndpoints();
        api.MapActivityEndpoints();
        if (app.Services.GetRequiredService<IOptions<MiarrOptions>>().Value.Telegram.IsFake)
        {
            api.MapDevEndpoints();
        }
    }

    // Pictures only: an SVG could carry a script.
    private static string? LogoType(string file) => Path.GetExtension(file).ToUpperInvariant() switch
    {
        ".PNG" => "image/png",
        ".JPG" or ".JPEG" => "image/jpeg",
        ".WEBP" => "image/webp",
        _ => null,
    };
}
