namespace BoardX.Helpers;

// Where the tour popover goes next to a highlighted element. Pure, so narrow phones and short screens can be tested.
public static class TourPlacement
{
    public const double MaxWidth = 352;
    public const double Height = 190;
    private const double Gap = 12;

    // The popover is `min(22rem, 100vw - 1.5rem)` wide, so it is never wider than the screen minus a gap on each side.
    public static double WidthFor(double viewWidth) => Math.Min(MaxWidth, Math.Max(0, viewWidth - 2 * Gap));

    public static (double Left, double Top) Compute(double x, double y, double width, double height, double viewWidth, double viewHeight)
    {
        var popWidth = WidthFor(viewWidth);
        double left, top;
        var onLeftHalf = x < viewWidth / 2;
        var roomBeside = onLeftHalf ? x + width + Gap + popWidth <= viewWidth - Gap : x - popWidth - Gap >= Gap;
        var wantsSide = height > viewHeight * 0.6 || (width < 260 && height < 60 && (x < 300 || x > viewWidth - 300));
        if (wantsSide && roomBeside)
        {
            left = onLeftHalf ? x + width + Gap : x - popWidth - Gap;
            top = Clamp(y, Gap, viewHeight - Height - Gap);
        }
        else
        {
            left = Clamp(x, Gap, viewWidth - popWidth - Gap);
            top = y + height + Gap + Height < viewHeight ? y + height + Gap : Math.Max(Gap, y - Height - Gap);
            if (height > viewHeight * 0.45) top = Clamp(y + height / 2 - Height / 2, Gap, viewHeight - Height - Gap);
        }

        return (Clamp(left, Gap, viewWidth - popWidth - Gap), Clamp(top, Gap, viewHeight - Height - Gap));
    }

    // Math.Clamp throws when max < min, which happens whenever the screen is smaller than the popover plus its gaps.
    private static double Clamp(double value, double min, double max) => Math.Max(min, Math.Min(value, max));
}
