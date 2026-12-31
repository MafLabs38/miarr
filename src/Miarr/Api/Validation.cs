using System.Text.RegularExpressions;
using Miarr.Bots;
using Miarr.Data;

namespace Miarr.Api;

/// <summary>Field validation for the API inputs. Messages are shown to the user, in French.</summary>
public static partial class Validation
{
    [GeneratedRegex(@"^\+[0-9]{7,15}$")]
    private static partial Regex PhoneRegex();

    [GeneratedRegex(@"^[0-9a-fA-F]{32}$")]
    private static partial Regex ApiHashRegex();

    public static Dictionary<string, string[]> Job(JobInput input)
    {
        var errors = new Dictionary<string, string[]>();
        if (input.Kind is not (JobKinds.PersonaReply or JobKinds.Sticker))
        {
            errors["kind"] = ["Le type doit être « persona_reply » ou « sticker »."];
        }

        if (input.ChatId <= 0)
        {
            errors["chatId"] = ["Choisis une conversation."];
        }

        if (input.MinMinutes < 1 || input.MinMinutes > input.MaxMinutes || input.MaxMinutes > 10080)
        {
            errors["minMinutes"] = ["L'intervalle doit aller de 1 à 10080 minutes, le minimum avant le maximum."];
        }

        if (input.MinMessageLength is < 0 or > 1000)
        {
            errors["minMessageLength"] = ["La longueur minimale doit être entre 0 et 1000."];
        }

        return errors;
    }

    public static Dictionary<string, string[]> Aquarium(AquariumInput input, IReadOnlyCollection<long> knownBotIds)
    {
        var errors = new Dictionary<string, string[]>();
        if ((input.Name ?? "").Trim().Length is < 1 or > 100)
        {
            errors["name"] = ["Le nom doit contenir entre 1 et 100 caractères."];
        }

        if (input.ChatId <= 0)
        {
            errors["chatId"] = ["Choisis une conversation."];
        }

        if (input.BotIds is not { Length: >= 1 and <= 10 } botIds || botIds.Distinct().Count() != botIds.Length || !botIds.All(knownBotIds.Contains))
        {
            errors["botIds"] = ["Choisis de 1 à 10 bots existants."];
        }

        if (input.Language is not (Languages.French or Languages.English or Languages.Auto))
        {
            errors["language"] = ["La langue doit être « fr », « en » ou « auto »."];
        }

        if ((input.Scene ?? "").Trim().Length > 1000)
        {
            errors["scene"] = ["La situation doit faire au plus 1000 caractères."];
        }

        if (input.MinSeconds < 5 || input.MinSeconds > input.MaxSeconds || input.MaxSeconds > 86400)
        {
            errors["minSeconds"] = ["L'intervalle doit aller de 5 à 86400 secondes, le minimum avant le maximum."];
        }

        if (input.History is < 1 or > 40)
        {
            errors["history"] = ["Le nombre de messages lus doit être entre 1 et 40."];
        }

        if (input.MaxInRow is < 0 or > 1000)
        {
            errors["maxInRow"] = ["La limite de messages d'affilée doit être entre 0 et 1000."];
        }

        if (input.StickerMinMinutes < 1 || input.StickerMinMinutes > input.StickerMaxMinutes || input.StickerMaxMinutes > 10080)
        {
            errors["stickerMinMinutes"] = ["L'intervalle des stickers doit aller de 1 à 10080 minutes, le minimum avant le maximum."];
        }

        return errors;
    }

    [GeneratedRegex("^[a-z0-9_]{1,32}$")]
    private static partial Regex CommandNameRegex();

    /// <summary>Command names are stored lower case.</summary>
    public static string CommandName(CommandInput input) => (input.Name ?? "").Trim().ToLowerInvariant();

    public static Dictionary<string, string[]> Command(CommandInput input)
    {
        var errors = new Dictionary<string, string[]>();
        var name = CommandName(input);
        if (!CommandNameRegex().IsMatch(name))
        {
            errors["name"] = ["Le nom doit faire 1 à 32 caractères : lettres sans accent, chiffres ou _."];
        }
        else if (CommandRouter.BuiltInNames.Contains(name))
        {
            errors["name"] = ["Ce nom est celui d'une commande intégrée."];
        }

        if (input.Kind is not (CommandKinds.Text or CommandKinds.Persona))
        {
            errors["kind"] = ["Le type doit être « text » ou « persona »."];
        }

        if ((input.Response ?? "").Trim().Length is < 1 or > 4000)
        {
            errors["response"] = ["La réponse doit contenir entre 1 et 4000 caractères."];
        }

        return errors;
    }

    public static Dictionary<string, string[]> Persona(PersonaInput input)
    {
        var errors = new Dictionary<string, string[]>();
        var name = (input.Name ?? "").Trim();
        if (name.Length is < 1 or > 100)
        {
            errors["name"] = ["Le nom doit contenir entre 1 et 100 caractères."];
        }

        var prompt = (input.SystemPrompt ?? "").Trim();
        if (prompt.Length is < 1 or > 4000)
        {
            errors["systemPrompt"] = ["La consigne doit contenir entre 1 et 4000 caractères."];
        }

        if (input.Temperature is < 0 or > 2)
        {
            errors["temperature"] = ["La température doit être entre 0 et 2."];
        }

        if (input.MaxTokens is < 1 or > 4000)
        {
            errors["maxTokens"] = ["Le nombre de tokens doit être entre 1 et 4000."];
        }

        return errors;
    }

    public static Dictionary<string, string[]> TryPersona(TryPersonaInput input)
    {
        var errors = new Dictionary<string, string[]>();
        if ((input.Message ?? "").Trim().Length is < 1 or > 2000)
        {
            errors["message"] = ["Le message doit contenir entre 1 et 2000 caractères."];
        }

        return errors;
    }

    public static Dictionary<string, string[]> Simulate(SimulateInput input)
    {
        var errors = new Dictionary<string, string[]>();
        if ((input.Opening ?? "").Trim().Length is < 1 or > 2000)
        {
            errors["opening"] = ["La première réplique doit contenir entre 1 et 2000 caractères."];
        }

        if (input.Rounds is < 1 or > 5)
        {
            errors["rounds"] = ["Le nombre d'échanges doit être entre 1 et 5."];
        }

        return errors;
    }

    /// <summary>
    /// Validates a bot input. At update, an empty apiHash means "keep the old one".
    /// </summary>
    public static Dictionary<string, string[]> Bot(BotInput input, bool isUpdate, string existingApiHash)
    {
        var errors = new Dictionary<string, string[]>();
        var name = (input.Name ?? "").Trim();
        if (name.Length is < 1 or > 100)
        {
            errors["name"] = ["Le nom doit contenir entre 1 et 100 caractères."];
        }

        var phone = (input.PhoneNumber ?? "").Trim();
        if (!PhoneRegex().IsMatch(phone))
        {
            errors["phoneNumber"] = ["Le numéro doit commencer par + et contenir 7 à 15 chiffres."];
        }

        if (input.ApiId <= 0)
        {
            errors["apiId"] = ["L'identifiant d'API doit être un nombre positif."];
        }

        var apiHash = (input.ApiHash ?? "").Trim();
        if (apiHash.Length == 0 && !(isUpdate && existingApiHash.Length > 0))
        {
            errors["apiHash"] = ["La clé d'API est requise."];
        }
        else if (apiHash.Length > 0 && !ApiHashRegex().IsMatch(apiHash))
        {
            errors["apiHash"] = ["La clé d'API doit faire 32 caractères hexadécimaux."];
        }

        var prefix = input.CommandPrefix ?? "";
        if (prefix.Length > 3 || prefix.Any(c => char.IsLetterOrDigit(c) || char.IsWhiteSpace(c)))
        {
            errors["commandPrefix"] = ["Le préfixe doit faire 1 à 3 caractères, sans lettre, chiffre ni espace."];
        }

        if (input.AdminIds is { } adminIds && adminIds.Any(id => id <= 0))
        {
            errors["adminIds"] = ["Les identifiants d'administrateurs doivent être des nombres positifs."];
        }

        return errors;
    }
}
