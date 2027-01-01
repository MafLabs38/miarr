using AwesomeAssertions;
using Miarr.Bots;
using Xunit;

namespace Miarr.Tests;

public sealed class RepetitionTests
{
    [Theory]
    [InlineData("You rewinding silence rewinding silence rewinding silence rewinding silence.")]
    [InlineData("Je ne sais pas. Je ne sais pas ! JE NE SAIS PAS ?")]
    [InlineData("Blue silence, rewinding - silence; blue SILENCE rewinding silence, blue silence rewinding.")]
    public void A_group_of_words_said_three_times_is_a_loop(string text) => Repetition.Loops(text).Should().BeTrue();

    [Theory]
    [InlineData("")]
    [InlineData("Non, non, non.")]
    [InlineData("Tu viens ce soir ? Si tu viens ce soir, apporte le dessert.")]
    [InlineData("😂😂😂😂😂😂")]
    public void Ordinary_insistence_is_not(string text) => Repetition.Loops(text).Should().BeFalse();
}
