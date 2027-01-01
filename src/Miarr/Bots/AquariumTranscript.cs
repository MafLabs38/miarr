using System.Text.RegularExpressions;
using Miarr.Data;
using Miarr.Llm;
using Miarr.Telegram;

namespace Miarr.Bots;

/// <summary>A participant as the others see it.</summary>
public sealed record Participant(long UserId, string Name);

/// <summary>From the messages of a chat to the turns given to the model, and from its answer to the message sent.</summary>
public static partial class AquariumTranscript
{
    private const int MaxLineLength = 400;
    private const int MaxReplyLength = 500;

    private static readonly HashSet<string> FrenchWords =
    [
        "je", "tu", "il", "elle", "nous", "vous", "le", "la", "les", "un", "une", "des", "est", "pas", "que", "qui", "quoi",
        "et", "ou", "ton", "ta", "tes", "mon", "ma", "mes", "ce", "bon", "salut", "oui", "avec", "pour", "dans", "mais", "moi", "toi",
    ];

    private static readonly HashSet<string> EnglishWords =
    [
        "the", "a", "an", "is", "are", "you", "your", "i", "my", "we", "they", "and", "or", "not", "what", "who", "with",
        "for", "in", "but", "so", "yes", "it", "this", "that", "of", "to", "do", "me", "here", "come", "still",
    ];

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex WordRegex();

    [GeneratedRegex(@"https?://|www\.|t\.me/", RegexOptions.IgnoreCase)]
    private static partial Regex LinkRegex();

    /// <summary>Keeps what is part of the conversation: no advert, link, forwarded message or command.</summary>
    public static IReadOnlyList<HistoryMessage> Select(
        IReadOnlyList<HistoryMessage> history, Aquarium aquarium, IReadOnlyCollection<Participant> participants, IReadOnlyCollection<string> prefixes) =>
        history
            .Where(m => !m.Automated
                && !LinkRegex().IsMatch(m.Text)
                && !prefixes.Any(p => p.Length > 0 && m.Text.StartsWith(p, StringComparison.Ordinal))
                && (aquarium.ListenHumans || participants.Any(p => p.UserId == m.SenderId)))
            .TakeLast(aquarium.History)
            .ToList();

    /// <summary>
    /// The speaker's own messages are "assistant", the others "user" with the name in front. Roles alternate and both ends
    /// are "user": small models require it. A participant's message that loops is not given back: the model would go on with it.
    /// </summary>
    public static IReadOnlyList<ChatTurn> Build(
        Persona persona, Aquarium aquarium, Participant speaker, IReadOnlyCollection<Participant> participants, IReadOnlyList<HistoryMessage> messages)
    {
        var language = aquarium.Language == Languages.Auto ? Detect(messages) : aquarium.Language;
        var turns = new List<ChatTurn> { new("system", persona.SystemPrompt + "\n\n" + Instructions(language, aquarium.Scene, speaker, participants)) };
        var opening = language == Languages.English ? "(Start the conversation.)" : "(Lance la conversation.)";
        foreach (var message in messages.Where(m => !participants.Any(p => p.UserId == m.SenderId) || !Repetition.Loops(m.Text)))
        {
            var own = message.SenderId == speaker.UserId;
            var name = participants.FirstOrDefault(p => p.UserId == message.SenderId)?.Name ?? message.SenderName;
            var text = message.Text.Length > MaxLineLength ? message.Text[..MaxLineLength] : message.Text;
            var turn = own ? new ChatTurn("assistant", text) : new ChatTurn("user", $"{name}: {text}");
            if (own && turns.Count == 1)
            {
                turns.Add(new ChatTurn("user", opening));
            }

            if (turns[^1].Role == turn.Role)
            {
                turns[^1] = turn with { Content = turns[^1].Content + "\n" + turn.Content };
            }
            else
            {
                turns.Add(turn);
            }
        }

        if (turns[^1].Role != "user")
        {
            turns.Add(new ChatTurn("user", opening));
        }

        // Small models follow the language of the history more than the system prompt: ask again at the very end.
        turns[^1] = turns[^1] with { Content = turns[^1].Content + "\n" + Reminder(language) };
        return turns;
    }

    /// <summary>Small models like to sign their line or to write the answers of the others: both are removed.</summary>
    public static string Clean(string reply, Participant speaker, IEnumerable<string> otherNames)
    {
        var others = otherNames.Where(n => n != speaker.Name).ToList();
        var kept = new List<string>();
        foreach (var raw in reply.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var line = raw.Replace("**", "", StringComparison.Ordinal);
            if (others.Exists(n => StartsWithName(line, n)))
            {
                break;
            }

            if (StartsWithName(line, speaker.Name))
            {
                line = line[(line.IndexOf(':', StringComparison.Ordinal) + 1)..].Trim();
            }

            if (line.Length > 0)
            {
                kept.Add(line);
            }
        }

        var text = string.Join('\n', kept).Trim().Trim('"', '«', '»', '“', '”').Trim();
        return text.Length > MaxReplyLength ? text[..MaxReplyLength] : text;
    }

    /// <summary>True when the text names the participant: "Jules" for "Jules Winnfield".</summary>
    public static bool Mentions(string text, string name)
    {
        var first = name.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return first is not null
            && Regex.IsMatch(text, $@"(?<!\w){Regex.Escape(first)}(?!\w)", RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(100));
    }

    private static bool StartsWithName(string line, string name)
    {
        var colon = line.IndexOf(':', StringComparison.Ordinal);
        if (colon <= 0)
        {
            return false;
        }

        var label = line[..colon].Trim();
        return label.Equals(name, StringComparison.OrdinalIgnoreCase)
            || label.Equals(name.Split(' ')[0], StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>French or English: that of the newest message that tells them apart, else French.</summary>
    public static string Detect(IReadOnlyList<HistoryMessage> messages)
    {
        for (var i = messages.Count - 1; i >= 0; i--)
        {
            var words = WordRegex().Matches(messages[i].Text.ToLowerInvariant()).Select(m => m.Value).ToList();
            var french = words.Count(FrenchWords.Contains) + words.Count(w => w.AsSpan().IndexOfAny("éèêàùçîô") >= 0);
            var english = words.Count(EnglishWords.Contains);
            if (french != english)
            {
                return french > english ? Languages.French : Languages.English;
            }
        }

        return Languages.French;
    }

    private static string Instructions(string language, string scene, Participant speaker, IReadOnlyCollection<Participant> participants)
    {
        var others = string.Join(", ", participants.Where(p => p.UserId != speaker.UserId).Select(p => p.Name));
        var english = language == Languages.English;
        var text = english ? EnglishInstructions(speaker.Name, others) : FrenchInstructions(speaker.Name, others);
        if (scene.Length > 0)
        {
            text += (english ? "\nSituation: " : "\nSituation : ") + scene;
        }

        return text + "\n" + (english ? "Always write in English, whatever the language of the instructions above." : "Écris toujours en français.");
    }

    private static string Reminder(string language) => language == Languages.English
        ? "(Reply in English only, even if the messages above are in another language.)"
        : "(Réponds uniquement en français, même si les messages ci-dessus sont dans une autre langue.)";

    private static string EnglishInstructions(string name, string others)
    {
        var company = others.Length > 0 ? " with " + others : "";
        return $"You are {name} in a Telegram group chat{company}. Write only your next message, short (one or two sentences), as in a chat app. No name in front, no quotes, no stage directions. Plain text: no Markdown, no asterisks. To show a reaction, use an emoji now and then. React to what was just said and do not repeat earlier messages.";
    }

    private static string FrenchInstructions(string name, string others)
    {
        var company = others.Length > 0 ? " avec " + others : "";
        return $"Tu es {name} dans une discussion de groupe Telegram{company}. Écris uniquement ton prochain message, court (une ou deux phrases), comme dans une messagerie. Pas de nom devant, pas de guillemets, pas de didascalies. Texte brut : pas de Markdown, pas d'astérisques. Pour montrer une réaction, mets un émoji de temps en temps. Réagis à ce qui vient d'être dit et ne répète pas les messages précédents.";
    }
}
