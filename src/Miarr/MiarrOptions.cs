namespace Miarr;

/// <summary>Settings: appsettings.json, then environment variables prefixed with MIARR__ (example: MIARR__LLM__BASEURL).</summary>
public sealed class MiarrOptions
{
    /// <summary>SQLite database and Telegram session files (a volume).</summary>
    public string DataFolder { get; set; } = "/config";

    public TelegramOptions Telegram { get; set; } = new();

    public LlmOptions Llm { get; set; } = new();

    public AuthOptions Auth { get; set; } = new();

    public IdentityOptions Identity { get; set; } = new();
}

public sealed class TelegramOptions
{
    /// <summary>"Real" (WTelegramClient) or "Fake" (in memory, no network).</summary>
    public string Mode { get; set; } = "Real";

    public bool IsFake => string.Equals(Mode, "Fake", StringComparison.OrdinalIgnoreCase);
}

public sealed class LlmOptions
{
    /// <summary>Any OpenAI-compatible server, without the trailing /chat/completions.</summary>
    public string BaseUrl { get; set; } = "https://api.openai.com/v1";

    public string ApiKey { get; set; } = "";

    /// <summary>A file that holds the key; used when ApiKey is empty.</summary>
    public string ApiKeyFile { get; set; } = "";

    public string DefaultModel { get; set; } = "gpt-4o-mini";

    /// <summary>Root of a llama.cpp router (without /v1): the models can then be started and stopped. Empty: no local model.</summary>
    public string ManagementUrl { get; set; } = "";
}

/// <summary>What the bottom of the menu says: which lab or environment this instance belongs to.</summary>
public sealed class IdentityOptions
{
    public string Name { get; set; } = "";

    /// <summary>A png, jpg or webp picture mounted by the deployment. Empty: the application's own drawing.</summary>
    public string LogoFile { get; set; } = "";
}

public sealed class AuthOptions
{
    public string UserName { get; set; } = "miarr";

    /// <summary>When set, the whole site asks for basic authentication with the password read from this file.</summary>
    public string PasswordFile { get; set; } = "";
}
