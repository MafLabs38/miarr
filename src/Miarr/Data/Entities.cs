namespace Miarr.Data;

// One class per table. Classes with setters (not records): Dapper maps them as they are.
// Dates are ISO 8601 strings in UTC: value.ToString("O", CultureInfo.InvariantCulture).
public sealed class Persona
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string SystemPrompt { get; set; } = "";

    /// <summary>Empty: the default model of the settings.</summary>
    public string Model { get; set; } = "";
    public double Temperature { get; set; } = 0.8;
    public int MaxTokens { get; set; } = 300;
}

public sealed class Bot
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string PhoneNumber { get; set; } = "";
    public int ApiId { get; set; }
    public string ApiHash { get; set; } = "";
    public long? PersonaId { get; set; }
    public string CommandPrefix { get; set; } = "/";

    /// <summary>Telegram user ids allowed to send commands, comma separated.</summary>
    public string AdminIds { get; set; } = "";
    public bool AutoConnect { get; set; }

    /// <summary>Keep a second Telegram session, able to read the login codes of the first.</summary>
    public bool KeepBackup { get; set; } = true;
    public string CreatedAt { get; set; } = "";
}

public static class JobKinds
{
    public const string PersonaReply = "persona_reply";
    public const string Sticker = "sticker";
}

public sealed class BotJob
{
    public long Id { get; set; }
    public long BotId { get; set; }
    public string Kind { get; set; } = JobKinds.PersonaReply;
    public long ChatId { get; set; }
    public int MinMinutes { get; set; } = 30;
    public int MaxMinutes { get; set; } = 60;
    public int MinMessageLength { get; set; } = 10;
    public bool Enabled { get; set; }
    public string? NextRunAt { get; set; }
    public string? LastRunAt { get; set; }
    public string? LastError { get; set; }
}

public static class Languages
{
    public const string French = "fr";
    public const string English = "en";

    /// <summary>The language of the last message.</summary>
    public const string Auto = "auto";
}

/// <summary>A group chat where several bots talk to each other.</summary>
public sealed class Aquarium
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public long ChatId { get; set; }
    public string Language { get; set; } = Languages.French;

    /// <summary>Optional situation or subject given to every participant.</summary>
    public string Scene { get; set; } = "";
    public int MinSeconds { get; set; } = 20;
    public int MaxSeconds { get; set; } = 90;

    /// <summary>Number of recent messages the speaker reads.</summary>
    public int History { get; set; } = 12;

    /// <summary>Bot messages in a row before waiting for a human; 0: no limit.</summary>
    public int MaxInRow { get; set; } = 20;

    /// <summary>False: the messages of people who are not participants are not given to the model.</summary>
    public bool ListenHumans { get; set; } = true;
    public bool Enabled { get; set; }

    /// <summary>A random participant also sends a random sticker of its packs, at its own pace.</summary>
    public bool Stickers { get; set; }
    public int StickerMinMinutes { get; set; } = 10;
    public int StickerMaxMinutes { get; set; } = 30;
}

public static class CommandKinds
{
    public const string Text = "text";
    public const string Persona = "persona";
}

public sealed class BotCommand
{
    public long Id { get; set; }
    public long BotId { get; set; }

    /// <summary>Without the prefix, lower case.</summary>
    public string Name { get; set; } = "";
    public string Kind { get; set; } = CommandKinds.Text;

    /// <summary>Kind text: the text to send. Kind persona: the instruction given to the persona.</summary>
    public string Response { get; set; } = "";
    public bool Enabled { get; set; } = true;
}

public sealed class Activity
{
    public long Id { get; set; }
    public long BotId { get; set; }
    public string At { get; set; } = "";
    public string Kind { get; set; } = "";
    public long? ChatId { get; set; }
    public string Summary { get; set; } = "";
    public bool Success { get; set; } = true;
    public string? Error { get; set; }
}
