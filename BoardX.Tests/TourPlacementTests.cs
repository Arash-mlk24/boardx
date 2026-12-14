using BoardX.Helpers;

namespace BoardX.Tests;

public class TourPlacementTests
{
    [Theory]
    [InlineData(375, 812)]
    [InlineData(360, 640)]
    [InlineData(320, 568)]
    [InlineData(300, 500)]
    [InlineData(200, 400)]
    public void Never_throws_on_narrow_or_short_screens(double viewWidth, double viewHeight)
    {
        var targets = new (double X, double Y, double W, double H)[]
        {
            (12, 80, viewWidth - 24, 300), (0, 0, viewWidth, viewHeight), (viewWidth - 60, 10, 50, 40), (5, viewHeight - 30, 100, 30), (0, 0, 0, 0)
        };
        foreach (var t in targets)
        {
            var (left, top) = TourPlacement.Compute(t.X, t.Y, t.W, t.H, viewWidth, viewHeight);
            Assert.False(double.IsNaN(left) || double.IsNaN(top));
        }
    }

    [Fact]
    public void Popover_stays_inside_a_375px_phone()
    {
        var (left, _) = TourPlacement.Compute(12, 100, 351, 200, 375, 812);
        var width = TourPlacement.WidthFor(375);
        Assert.True(left >= 12);
        Assert.True(left + width <= 375 - 12 + 0.001);
    }

    [Fact]
    public void Width_shrinks_with_the_screen()
    {
        Assert.Equal(352, TourPlacement.WidthFor(1280));
        Assert.Equal(351, TourPlacement.WidthFor(375));
        Assert.Equal(0, TourPlacement.WidthFor(10));
    }

    [Fact]
    public void Goes_below_the_target_when_there_is_room()
    {
        var (_, top) = TourPlacement.Compute(100, 100, 400, 40, 1280, 800);
        Assert.Equal(152, top);
    }

    [Fact]
    public void Goes_above_the_target_when_there_is_no_room_below()
    {
        var (_, top) = TourPlacement.Compute(100, 700, 400, 40, 1280, 800);
        Assert.Equal(700 - 190 - 12, top);
    }

    [Fact]
    public void Sits_beside_a_tall_sidebar()
    {
        var (left, _) = TourPlacement.Compute(0, 0, 240, 800, 1280, 800);
        Assert.Equal(252, left);
    }

    [Fact]
    public void Small_target_in_the_corner_of_a_phone_gets_the_popover_below_it_not_on_top_of_it()
    {
        var (_, top) = TourPlacement.Compute(320, 8, 40, 40, 375, 812);
        Assert.True(top >= 8 + 40);
    }

    [Fact]
    public void Small_target_near_the_edge_of_a_wide_screen_still_gets_the_popover_beside_it()
    {
        var (left, _) = TourPlacement.Compute(1200, 8, 60, 40, 1280, 800);
        Assert.Equal(1200 - 352 - 12, left);
    }
}
