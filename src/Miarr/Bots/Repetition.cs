using System.Text.RegularExpressions;

namespace Miarr.Bots;

/// <summary>Spots the loops small models fall into. Left in the history, a loop is copied by the next speaker.</summary>
public static partial class Repetition
{
    private const int GroupWords = 3;
    private const int Times = 3;

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex WordRegex();

    /// <summary>True when a group of three words comes three times or more.</summary>
    public static bool Loops(string text)
    {
        var words = WordRegex().Matches(text).Select(m => m.Value.ToLowerInvariant()).ToArray();
        var seen = new Dictionary<(string, string, string), int>();
        for (var i = 0; i + GroupWords <= words.Length; i++)
        {
            var group = (words[i], words[i + 1], words[i + 2]);
            var count = seen.GetValueOrDefault(group) + 1;
            if (count == Times)
            {
                return true;
            }

            seen[group] = count;
        }

        return false;
    }
}
