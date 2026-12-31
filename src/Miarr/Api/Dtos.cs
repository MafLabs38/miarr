namespace Miarr.Api;

// The HTTP contract. frontend/src/api/types.ts is its mirror: change both or neither.
public sealed record ConnectionDto(string State, string? DisplayName, long? UserId, string? Error);

public sealed record BotInput(string? Name, string? PhoneNumber, int ApiId, string? ApiHash, long? PersonaId, string? CommandPrefix, long[]? AdminIds, bool AutoConnect, bool KeepBackup = true);

public sealed record BotDto(long Id, string Name, string PhoneNumber, int ApiId, bool HasApiHash, long? PersonaId, string? PersonaName, string CommandPrefix, long[] AdminIds, bool AutoConnect, ConnectionDto Connection, bool HasBackupSession, bool KeepBackup);

/// <summary>When each session of an account was last seen working.</summary>
public sealed record SessionsDto(bool KeepBackup, bool HasBackup, string? CheckedAt, string? BackupCheckedAt);

public sealed record LoginInput(string? Value);

public sealed record ChatDto(long Id, string Title, string Kind, string? Preview, string? LastAt, int Unread);

/// <summary>Sticker ids are strings: they do not fit in a JavaScript number.</summary>
public sealed record StickerPackDto(string Id, string Title, int Count);

public sealed record StickerDto(string Id, string Emoji);

/// <summary>Media: "none", "photo", "sticker", "videosticker" or "other".</summary>
public sealed record MessageDto(int Id, long SenderId, string SenderName, string Text, bool Outgoing, string At, string Media, string? Label);

public sealed record SendTextInput(long ChatId, string? Text);

public sealed record SendStickerInput(long ChatId, string? StickerId = null);

public sealed record PersonaInput(string? Name, string? SystemPrompt, string? Model, double Temperature, int MaxTokens);

public sealed record PersonaDto(long Id, string Name, string SystemPrompt, string Model, double Temperature, int MaxTokens);

public sealed record TryPersonaInput(string? Message);

public sealed record ReplyDto(string Reply);

public sealed record SimulateInput(long FirstPersonaId, long SecondPersonaId, string? Opening, int Rounds);

public sealed record SimulationTurn(string PersonaName, string Text);

public sealed record SimulationDto(SimulationTurn[] Turns);

public sealed record JobInput(string? Kind, long ChatId, int MinMinutes, int MaxMinutes, int MinMessageLength, bool Enabled);

public sealed record JobDto(long Id, long BotId, string Kind, long ChatId, int MinMinutes, int MaxMinutes, int MinMessageLength, bool Enabled, string? NextRunAt, string? LastRunAt, string? LastError);

public sealed record CommandInput(string? Name, string? Kind, string? Response, bool Enabled);

public sealed record CommandDto(long Id, long BotId, string Name, string Kind, string Response, bool Enabled);

public sealed record AquariumInput(string? Name, long ChatId, long[]? BotIds, string? Language, string? Scene, int MinSeconds, int MaxSeconds, int History, int MaxInRow, bool ListenHumans, bool Enabled, bool Stickers = false, int StickerMinMinutes = 10, int StickerMaxMinutes = 30);

public sealed record AquariumDto(long Id, string Name, long ChatId, long[] BotIds, string Language, string Scene, int MinSeconds, int MaxSeconds, int History, int MaxInRow, bool ListenHumans, bool Enabled, bool Stickers, int StickerMinMinutes, int StickerMaxMinutes, string? NextTurnAt, string? Note, string? Error, string? StickerError);

/// <summary>A group or a channel, with the connected bots that are in it.</summary>
public sealed record GroupDto(long Id, string Title, string Kind, long[] BotIds);

public sealed record ModelDto(string Id, string State);

public sealed record ModelsDto(bool Managed, ModelDto[] Models);

public sealed record ActivityDto(long Id, long BotId, string At, string Kind, long? ChatId, string Summary, bool Success, string? Error);

public sealed record StatusDto(string Version, string TelegramMode, bool LlmConfigured, string Name, string? LogoUrl);

public sealed record DevIncomingInput(long ChatId, long SenderId, string? Text);

public sealed record SentDto(long ChatId, string Text, bool Sticker);
