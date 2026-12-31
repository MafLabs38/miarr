using System.Globalization;
using Miarr.Data;
using Miarr.Llm;
using Miarr.Telegram;

namespace Miarr.Bots;

/// <summary>Answers the messages that start with the bot's prefix. Everything else is ignored in silence.</summary>
public sealed class CommandRouter(
    BotRepository bots,
    PersonaRepository personas,
    JobRepository jobs,
    CommandRepository commands,
    ActivityRepository activity,
    PersonaResponder responder,
    TimeProvider time) : IMessageHandler
{
    /// <summary>Names a custom command cannot take.</summary>
    public static readonly IReadOnlyList<string> BuiltInNames = ["help", "ping", "status", "persona", "ask", "sticker", "pause", "resume"];

    private const string NoPersona = "Aucun persona configuré.";

    private static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(2);

    private sealed record Command(Bot Bot, BotRuntime Runtime, IncomingMessage Message, string Name, string Args)
    {
        public Task<bool> ReplyAsync(string text) =>
            Runtime.SendTextAsync(Message.ChatId, text, Bot.CommandPrefix, Message.MessageId);
    }

    public async Task HandleAsync(BotRuntime runtime, IncomingMessage message)
    {
        // Read again for each message: the settings may have changed.
        var bot = bots.Get(runtime.BotId);
        if (bot is null || Parse(bot, runtime, message) is not { } command)
        {
            return;
        }

        try
        {
            if (await ExecuteAsync(command))
            {
                activity.Add(bot.Id, "command", "/" + command.Name, message.ChatId);
            }
        }
        catch (Exception ex) when (ex is LlmException or TelegramException or FloodWaitException)
        {
            // Never send an error text to Telegram.
            activity.Add(bot.Id, "error", "/" + command.Name, message.ChatId, ex.Message);
        }
    }

    private Command? Parse(Bot bot, BotRuntime runtime, IncomingMessage message)
    {
        if (runtime.IsOwnMessage(message.ChatId, message.MessageId)
            || time.GetUtcNow() - message.SentAt > MaxAge
            || !message.Text.StartsWith(bot.CommandPrefix, StringComparison.Ordinal)
            || !IsAllowed(bot, runtime, message))
        {
            return null;
        }

        var parts = message.Text[bot.CommandPrefix.Length..].Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
        {
            return null;
        }

        var name = parts[0].Split('@')[0].ToLowerInvariant();
        return new Command(bot, runtime, message, name, parts.Length > 1 ? parts[1] : "");
    }

    private static bool IsAllowed(Bot bot, BotRuntime runtime, IncomingMessage message) =>
        message.Outgoing
        || message.SenderId == runtime.Session.SelfId
        || bot.AdminIds.Split(',', StringSplitOptions.RemoveEmptyEntries).Contains(message.SenderId.ToString(CultureInfo.InvariantCulture));

    /// <summary>False when the command does not exist or is disabled.</summary>
    private async Task<bool> ExecuteAsync(Command command)
    {
        switch (command.Name)
        {
            case "help":
                await command.ReplyAsync(Help(command.Bot));
                break;
            case "ping":
                await command.ReplyAsync("pong");
                break;
            case "status":
                await command.ReplyAsync(Status(command.Bot));
                break;
            case "persona":
                await command.ReplyAsync(Persona(command));
                break;
            case "ask":
                await AskAsync(command);
                break;
            case "sticker":
                await command.Runtime.SendStickerAsync(command.Message.ChatId);
                break;
            case "pause":
                jobs.SetEnabledForBot(command.Bot.Id, false);
                await command.ReplyAsync("Jobs en pause.");
                break;
            case "resume":
                jobs.SetEnabledForBot(command.Bot.Id, true);
                await command.ReplyAsync("Jobs relancés.");
                break;
            default:
                return await ExecuteCustomAsync(command);
        }

        return true;
    }

    private async Task<bool> ExecuteCustomAsync(Command command)
    {
        var custom = commands.Find(command.Bot.Id, command.Name);
        if (custom is not { Enabled: true })
        {
            return false;
        }

        if (custom.Kind == CommandKinds.Text)
        {
            await command.ReplyAsync(custom.Response);
            return true;
        }

        var persona = CurrentPersona(command.Bot);
        await command.ReplyAsync(persona is null
            ? NoPersona
            : await responder.ReplyAsync(persona, custom.Response + "\n" + command.Args, CancellationToken.None));
        return true;
    }

    private string Help(Bot bot)
    {
        var p = bot.CommandPrefix;
        var builtIn = $"Commandes : {p}help, {p}ping, {p}status, {p}persona [nom], {p}ask <question>, {p}sticker, {p}pause, {p}resume";
        var custom = commands.GetByBot(bot.Id).Where(c => c.Enabled).Select(c => p + c.Name).ToArray();
        return custom.Length == 0 ? builtIn : builtIn + "\n" + string.Join(", ", custom);
    }

    private Persona? CurrentPersona(Bot bot) => bot.PersonaId is { } id ? personas.Get(id) : null;

    private string Status(Bot bot) =>
        $"Bot {bot.Name} — persona : {CurrentPersona(bot)?.Name ?? "aucun"} — jobs actifs : {jobs.CountEnabled(bot.Id)}";

    private string Persona(Command command)
    {
        if (command.Args.Length == 0)
        {
            return string.Join('\n', personas.GetAll().Select(p => p.Id == command.Bot.PersonaId ? p.Name + " (actuel)" : p.Name));
        }

        var persona = personas.FindByName(command.Args);
        if (persona is null)
        {
            return $"Persona inconnu : {command.Args}";
        }

        bots.SetPersona(command.Bot.Id, persona.Id);
        return $"Persona : {persona.Name}";
    }

    private async Task AskAsync(Command command)
    {
        var persona = CurrentPersona(command.Bot);
        if (persona is null)
        {
            await command.ReplyAsync(NoPersona);
        }
        else if (command.Args.Length == 0)
        {
            await command.ReplyAsync($"Usage : {command.Bot.CommandPrefix}ask <question>");
        }
        else
        {
            await command.ReplyAsync(await responder.ReplyAsync(persona, command.Args, CancellationToken.None));
        }
    }
}
