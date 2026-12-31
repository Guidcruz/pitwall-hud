using PitWall.Settings;

namespace PitWall.Settings.Tests;

/// <summary>Arrastar uma coluna para o lugar de outra.</summary>
public class ReorderingTests
{
    private static readonly string[] Order = ["status", "num", "name", "car", "rating", "gain", "pit", "stint", "last", "best", "gap"];

    [Fact]
    public void Dragging_down_lands_right_after_the_target() =>
        string.Join(" ", Reordering.MoveNextTo(Order, "name", "stint"))
            .Should().Be("status num car rating gain pit stint name last best gap");

    [Fact]
    public void Dragging_up_lands_right_before_the_target() =>
        string.Join(" ", Reordering.MoveNextTo(Order, "gap", "num"))
            .Should().Be("status gap num name car rating gain pit stint last best");

    [Fact]
    public void Other_columns_keep_their_neighbours()
    {
        // "gain" e "best" (desligadas por padrão) continuam depois de "rating" e de "last".
        var result = Reordering.MoveNextTo(Order, "gap", "num");
        result.IndexOf("gain").Should().Be(result.IndexOf("rating") + 1);
        result.IndexOf("best").Should().Be(result.IndexOf("last") + 1);
    }

    [Theory]
    [InlineData("name", "name")]
    [InlineData("unknown", "num")]
    [InlineData("num", "unknown")]
    public void Nothing_changes_for_itself_or_unknown_keys(string key, string target) =>
        Reordering.MoveNextTo(Order, key, target).Should().Equal(Order);
}
