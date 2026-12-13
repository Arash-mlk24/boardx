using BoardX.Helpers;

namespace BoardX.Tests;

public class MentionsTests
{
    [Fact]
    public void Extracts_mentions_at_start_and_after_spaces()
    {
        Assert.Equal(["ann", "bob"], Mentions.Extract("@ann can you check this with @bob?"));
    }

    [Fact]
    public void Ignores_email_addresses()
    {
        Assert.Empty(Mentions.Extract("mail me at ann@example.com"));
    }

    [Fact]
    public void Trailing_punctuation_is_not_part_of_the_name()
    {
        Assert.Equal(["ann"], Mentions.Extract("thanks @ann."));
    }

    [Fact]
    public void Duplicates_are_returned_once_ignoring_case()
    {
        Assert.Single(Mentions.Extract("@Ann and @ann"));
    }

    [Fact]
    public void IsMentioned_matches_whole_names_only()
    {
        Assert.True(Mentions.IsMentioned("hi @ann", "ann"));
        Assert.False(Mentions.IsMentioned("hi @anna", "ann"));
    }

    [Fact]
    public void Highlight_bolds_known_users_only()
    {
        Assert.Equal("**@ann** and @ghost", Mentions.Highlight("@ann and @ghost", ["ann"]));
    }
}
