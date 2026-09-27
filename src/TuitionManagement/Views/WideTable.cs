namespace TuitionManagement.Views;

/// <summary>
/// Wide data tables keep star-sized columns at their design proportions by scrolling
/// horizontally instead of squeezing. The host is held at "design width" on narrow
/// screens and stretched to fill the viewport on wide ones.
/// </summary>
internal static class WideTable
{
    public static void Attach(ScrollView scroller, VisualElement host, double designWidth)
    {
        host.WidthRequest = designWidth;
        scroller.SizeChanged += (_, _) =>
        {
            var width = Math.Max(designWidth, scroller.Width);
            if (Math.Abs(host.WidthRequest - width) > 0.5)
                host.WidthRequest = width;
        };
    }
}
