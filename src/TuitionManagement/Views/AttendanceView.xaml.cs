namespace TuitionManagement.Views;

public partial class AttendanceView : ContentView
{
    private bool? _isCompact;

    public AttendanceView()
    {
        InitializeComponent();
        WideTable.Attach(TableScroller, TableHost, 900);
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

    // Compact (phones): date and class on one line, the three actions on the next two.
    private void ApplyLayout(bool compact)
    {
        if (compact)
        {
            FilterBar.RowSpacing = 10;
            FilterBar.ColumnDefinitions = Responsive.StarColumns(2);
            FilterBar.RowDefinitions = Responsive.AutoRows(3);
            Responsive.Place(FilterBar, (0, 0, 1), (0, 1, 1), (1, 0, 1), (1, 1, 1), (2, 0, 2));
        }
        else
        {
            FilterBar.RowSpacing = 0;
            FilterBar.ColumnDefinitions = Responsive.Columns(
                Responsive.Fixed(170), Responsive.Star(), GridLength.Auto, GridLength.Auto, GridLength.Auto);
            FilterBar.RowDefinitions = Responsive.AutoRows(1);
            Responsive.Place(FilterBar, (0, 0, 1), (0, 1, 1), (0, 2, 1), (0, 3, 1), (0, 4, 1));
        }
    }
}
