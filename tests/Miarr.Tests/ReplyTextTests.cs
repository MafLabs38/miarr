using AwesomeAssertions;
using Miarr.Llm;
using Xunit;

namespace Miarr.Tests;

public sealed class ReplyTextTests
{
    [Theory]
    [InlineData("They don’t call it *boys*, Jules.", "They don’t call it boys, Jules.")]
    [InlineData("You’re a **man**, _not_ a boy.", "You’re a man, not a boy.")]
    [InlineData("*Never* say that again.", "Never say that again.")]
    [InlineData("I *think* so.", "I think so.")]
    [InlineData("*smirks* Tell me more.", "😏 Tell me more.")]
    [InlineData("Well *rolls eyes* if you say so.", "Well 🙄 if you say so.")]
    [InlineData("Tell me more. *lights a cigarette*", "Tell me more. 🚬")]
    [InlineData("*lève les yeux au ciel* Encore toi.", "🙄 Encore toi.")]
    [InlineData("*Sourit* Salut.", "😊 Salut.")]
    [InlineData("*sighs*\nFine.", "😮\u200D💨\nFine.")]
    [InlineData("Fine. *adjusts the collar*", "Fine.")]
    [InlineData("*adjusts the collar*", "adjusts the collar")]
    [InlineData("2*3 and my_file_name stay, 5 * 4 too.", "2*3 and my_file_name stay, 5 * 4 too.")]
    [InlineData("Lose my mind? 🎶[TOOL_CALLS]😏", "Lose my mind? 🎶 😏")]
    [InlineData("Fine.</s><|im_end|>", "Fine.")]
    [InlineData("Say, *\"I fell for *her.\"* 😏", "Say, \"I fell for her.\" 😏")]
    public void Markdown_and_mimed_actions_are_made_plain_text(string reply, string expected) =>
        ReplyText.Plain(reply).Should().Be(expected);
}
