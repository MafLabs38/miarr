using AwesomeAssertions;
using Miarr.Bots;
using Miarr.Data;
using Miarr.Telegram;
using Xunit;

namespace Miarr.Tests;

public sealed class AquariumTranscriptTests
{
    private const string Loop = "rewinding silence rewinding silence rewinding silence rewinding silence";

    private static readonly Participant Mia = new(1, "Mia Wallace");
    private static readonly Participant Jules = new(2, "Jules Winnfield");
    private static readonly Participant[] Both = [Mia, Jules];
    private static readonly Persona Persona = new() { SystemPrompt = "Tu es Mia." };

    private static HistoryMessage Message(long sender, string text, bool automated = false, string name = "Paul") =>
        new(sender, name, text, automated, DateTimeOffset.UnixEpoch);

    [Fact]
    public void A_looping_message_of_a_participant_is_not_given_back_to_the_model()
    {
        HistoryMessage[] messages = [Message(2, "Salut"), Message(1, Loop), Message(2, Loop), Message(9, "Stop, " + Loop)];

        var turns = AquariumTranscript.Build(Persona, new Aquarium { Language = "fr" }, Mia, Both, messages);

        var given = string.Join('\n', turns.Skip(1).Select(t => t.Content));
        given.Should().Contain("Salut").And.Contain("Paul: Stop,").And.NotContain("Jules Winnfield: rewinding");
        turns.Should().NotContain(t => t.Role == "assistant");
    }

    [Fact]
    public void Adverts_links_forwards_and_commands_are_not_part_of_the_conversation()
    {
        HistoryMessage[] history =
        [
            Message(9, "Salut"),
            Message(9, "Promo sur https://exemple.test"),
            Message(9, "Rejoins t.me/offre"),
            Message(9, "Message transféré", automated: true),
            Message(9, "/help"),
            Message(2, "Ça va ?"),
        ];

        var selected = AquariumTranscript.Select(history, new Aquarium(), Both, ["/"]);

        selected.Select(m => m.Text).Should().Equal("Salut", "Ça va ?");
    }

    [Fact]
    public void Only_the_latest_messages_are_read_and_humans_can_be_ignored()
    {
        HistoryMessage[] history = [Message(1, "un"), Message(9, "humain"), Message(2, "deux"), Message(1, "trois")];

        var selected = AquariumTranscript.Select(history, new Aquarium { History = 2, ListenHumans = false }, Both, []);

        selected.Select(m => m.Text).Should().Equal("deux", "trois");
    }

    [Fact]
    public void Roles_alternate_and_both_ends_are_user()
    {
        HistoryMessage[] history = [Message(1, "à moi"), Message(2, "à lui"), Message(9, "et moi"), Message(1, "encore moi")];

        var turns = AquariumTranscript.Build(Persona, new Aquarium(), Mia, Both, history);

        turns.Select(t => t.Role).Should().Equal("system", "user", "assistant", "user", "assistant", "user");
        turns[3].Content.Should().Be("Jules Winnfield: à lui\nPaul: et moi");
    }

    [Theory]
    [InlineData("fr", "Écris toujours en français.")]
    [InlineData("en", "Always write in English")]
    [InlineData("auto", "Écris toujours en français.")]
    public void The_language_of_the_aquarium_is_asked_for(string language, string expected)
    {
        var turns = AquariumTranscript.Build(Persona, new Aquarium { Language = language, Scene = "Un bar" }, Mia, Both, []);

        turns[0].Content.Should().StartWith("Tu es Mia.").And.Contain(expected).And.Contain("Jules Winnfield").And.Contain("Un bar");
        turns[^1].Role.Should().Be("user");
        turns[^1].Content.Should().Contain(language switch { "fr" => "(Réponds uniquement en français", "en" => "(Reply in English only", _ => "(Réponds uniquement en français" });
    }

    [Theory]
    [InlineData("Bon, tu payes ton coup ?", "fr")]
    [InlineData("You still owe me fifty quid", "en")]
    [InlineData("😂", "fr")]
    public void The_language_of_the_last_message_is_recognised(string text, string expected)
    {
        AquariumTranscript.Detect([Message(9, text)]).Should().Be(expected);
    }

    [Fact]
    public void A_message_that_says_nothing_keeps_the_language_of_the_one_before()
    {
        var turns = AquariumTranscript.Build(Persona, new Aquarium { Language = "auto" }, Mia, Both, [Message(9, "Who is the boss here?"), Message(2, "😂")]);

        turns[0].Content.Should().Contain("Always write in English");
    }

    [Theory]
    [InlineData("Mia Wallace: Salut toi", "Salut toi")]
    [InlineData("**Mia:** Salut toi", "Salut toi")]
    [InlineData("« Salut toi »", "Salut toi")]
    [InlineData("Salut toi\nJules: Salut Mia\nMia: Bref", "Salut toi")]
    [InlineData("Jules: je parle à ta place", "")]
    [InlineData("Un truc : très simple", "Un truc : très simple")]
    public void The_reply_only_keeps_what_the_speaker_says(string raw, string expected)
    {
        AquariumTranscript.Clean(raw, Mia, Both.Select(p => p.Name)).Should().Be(expected);
    }

    [Theory]
    [InlineData("Tu dors, Jules ?", true)]
    [InlineData("jules !", true)]
    [InlineData("Les Julesiens", false)]
    public void A_participant_named_in_a_message_is_recognised(string text, bool expected)
    {
        AquariumTranscript.Mentions(text, Jules.Name).Should().Be(expected);
    }
}
