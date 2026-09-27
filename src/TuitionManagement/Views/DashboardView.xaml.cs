namespace TuitionManagement.Views;

public partial class DashboardView : ContentView
{
    private bool? _isCompact;

    public DashboardView() => InitializeComponent();

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0) return;
        var compact = width < Responsive.CompactBreakpoint;
        if (_isCompact == compact) return;
        _isCompact = compact;
        ReflowStatCards(StudentStats, compact);
        ReflowStatCards(FeeStats, compact);
        ReflowStatCards(SyllabusStats, compact);
    }

    // Stat cards are declared in reading order; compact wraps them into two columns.
    private static void ReflowStatCards(Grid grid, bool compact)
    {
        var columns = compact ? 2 : 4;
        grid.ColumnDefinitions = Responsive.StarColumns(columns);
        grid.RowDefinitions = Responsive.AutoRows(compact ? 2 : 1);
        grid.RowSpacing = compact ? 16 : 0;

        for (var i = 0; i < grid.Children.Count; i++)
        {
            Grid.SetRow((BindableObject)grid.Children[i], i / columns);
            Grid.SetColumn((BindableObject)grid.Children[i], i % columns);
        }
    }
}
