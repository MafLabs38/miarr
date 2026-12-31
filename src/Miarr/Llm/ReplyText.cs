using System.Text.RegularExpressions;

namespace Miarr.Llm;

/// <summary>
/// Models write Markdown and mime actions between asterisks, Telegram shows it all as typed. An action becomes an emoji,
/// as a person would write it; a stressed word simply loses its marks.
/// </summary>
public static partial class ReplyText
{
    // The first pattern found wins: the precise ones ("eyebrow", "clin d'œil") come before the broad ones.
    private static readonly (string Pattern, string Emoji)[] Emojis =
    [
        ("eyebrow|sourcil", "🤨"),
        ("rolls? .*eyes|eye.?rolls?|lève les yeux", "🙄"),
        ("wink|clin d.(œ|oe)il", "😉"),
        ("smirk|sourire en coin|sourit en coin|ricane", "😏"),
        ("laugh|chuckl|giggl|\\brit\\b|\\brire|éclate de rire|pouffe", "😂"),
        ("grin", "😁"),
        ("smil|sourit|sourire", "😊"),
        ("sigh|soupir", "😮\u200D💨"),
        ("shrug|épaules", "🤷"),
        ("facepalm", "🤦"),
        ("blush|rougi", "😳"),
        ("cry|cries|sob|tear|pleure|larme", "😢"),
        ("glare|frown|fronce|foudroie|angr|énerv", "😠"),
        ("cigarette|smok|drag|fume|bouffée|exhale", "🚬"),
        ("milkshake|shake\\b|sip|drink|boit|gorgée|sirote", "🥤"),
        ("burger|bite|croque", "🍔"),
        ("coffee|café", "☕"),
        ("danc|danse|twist", "💃"),
        ("kiss|embrasse|bisou", "😘"),
        ("think|ponder|réfléchi|pensi", "🤔"),
        ("yawn|bâille", "🥱"),
        ("clap|applau", "👏"),
        ("nod|hoche|acquiesce", "👍"),
        ("shakes? .*head|secoue la tête", "🙅"),
        ("stare|look|glance|regarde|fixe|lean|penche", "👀"),
        ("gun|pistol|flingue|arme", "🔫"),
        ("pray|bless|prie|bénit", "🙏"),
    ];

    // *word*, **words**, _word_. Marks inside a word (snake_case, 2*3) are left alone.
    [GeneratedRegex(@"(?<![\w*])(\*{1,3}|_{1,2})(?=[^\s*_])([^\n]+?)(?<=[^\s*_])\1(?![\w*])")]
    private static partial Regex MarkedRegex();

    // Nobody stresses these: between marks they are an action wherever they stand.
    [GeneratedRegex(@"^(smirks|winks|chuckles|giggles|sighs|shrugs|grins|facepalms|rolls .*eyes|sourit|soupire|ricane|rougit|hausse les épaules|lève les yeux|clin d.(œ|oe)il)\b", RegexOptions.IgnoreCase)]
    private static partial Regex AlwaysActionRegex();

    // Marks left by nested or unfinished emphasis. "5 * 4" and "2*3" are not touched.
    [GeneratedRegex(@"(?<![\s\d*])\*+|\*+(?![\s\d*])")]
    private static partial Regex StrayMarkRegex();

    // Control tokens of the model's chat template, which small models sometimes write out: [TOOL_CALLS], </s>, <|im_end|>.
    [GeneratedRegex(@"\[/?(TOOL_CALLS|TOOL_RESULTS|AVAILABLE_TOOLS|INST|THINK)\]|</?s>|<\|[^|>\n]*\|>")]
    private static partial Regex ControlTokenRegex();

    [GeneratedRegex(@"[ \t]{2,}")]
    private static partial Regex SpacesRegex();

    public static string Plain(string reply)
    {
        var said = ControlTokenRegex().Replace(reply, " ");
        var text = MarkedRegex().Replace(said, m => Replace(said, m));
        text = SpacesRegex().Replace(StrayMarkRegex().Replace(text, ""), " ").Trim();
        // A reply made of an unknown action keeps its words: an empty message cannot be sent.
        return text.Length > 0 ? text : MarkedRegex().Replace(said, "$2").Trim();
    }

    private static string Replace(string reply, Match match)
    {
        var inner = match.Groups[2].Value;
        return AlwaysActionRegex().IsMatch(inner) || (char.IsLower(inner[0]) && StandsAlone(reply, match))
            ? EmojiFor(inner)
            : inner;
    }

    /// <summary>Not part of a sentence: after its end (or at the start) and before the next one (or at the end).</summary>
    private static bool StandsAlone(string reply, Match match)
    {
        var before = reply[..match.Index].TrimEnd(' ', '\t');
        var after = reply[(match.Index + match.Length)..].TrimStart(' ', '\t');
        var startsSentence = before.Length == 0 || before[^1] is '.' or '!' or '?' or '…' or '\n';
        var endsSentence = after.Length == 0 || !char.IsLower(after[0]);
        return startsSentence && endsSentence;
    }

    // An action nothing matches is dropped.
    private static string EmojiFor(string action) =>
        Array.Find(Emojis, e => Regex.IsMatch(action, e.Pattern, RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(100))).Emoji ?? "";
}
