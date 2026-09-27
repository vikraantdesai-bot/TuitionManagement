namespace TuitionManagement.Views;

public partial class ReportsView : ContentView
{
    private bool? _isCompact;

    public ReportsView()
    {
        InitializeComponent();
        WideTable.Attach(TableScroller, TableHost, 1000);
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0) return;
        var compact = width < Responsive.CompactBreakpoint;
        if (_isCompact == compact) return;
        _isCompact = compact;
        ApplyLayout(compact);
    }

    // FilterBar children: Report, Class, Month, Year, Status, Run, Export CSV.
    private void ApplyLayout(bool compact)
    {
        if (compact)
        {
            FilterBar.RowSpacing = 10;
            FilterBar.ColumnDefinitions = Responsive.StarColumns(2);
            FilterBar.RowDefinitions = Responsive.AutoRows(4);
            Responsive.Place(FilterBar,
                (0, 0, 2),
                (1, 0, 1), (1, 1, 1),
                (2, 0, 1), (2, 1, 1),
                (3, 0, 1), (3, 1, 1));
        }
        else
        {
            FilterBar.RowSpacing = 0;
            FilterBar.ColumnDefinitions = Responsive.Columns(
                Responsive.Star(1.4), Responsive.Star(), Responsive.Fixed(90), Responsive.Fixed(90),
                Responsive.Star(), GridLength.Auto, GridLength.Auto);
            FilterBar.RowDefinitions = Responsive.AutoRows(1);
            Responsive.Place(FilterBar,
                (0, 0, 1), (0, 1, 1), (0, 2, 1), (0, 3, 1), (0, 4, 1), (0, 5, 1), (0, 6, 1));
        }
    }
}
