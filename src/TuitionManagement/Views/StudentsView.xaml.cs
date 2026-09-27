namespace TuitionManagement.Views;

public partial class StudentsView : ContentView
{
    private bool? _isCompact;

    public StudentsView()
    {
        InitializeComponent();
        WideTable.Attach(TableScroller, TableHost, 1040);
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

    // Compact (phones): search on top, filters paired, actions on their own rows.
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
                (2, 0, 2),
                (3, 0, 2));
        }
        else
        {
            FilterBar.RowSpacing = 0;
            FilterBar.ColumnDefinitions = Responsive.Columns(
                Responsive.Star(2), Responsive.Star(), Responsive.Star(), GridLength.Auto, GridLength.Auto);
            FilterBar.RowDefinitions = Responsive.AutoRows(1);
            Responsive.Place(FilterBar, (0, 0, 1), (0, 1, 1), (0, 2, 1), (0, 3, 1), (0, 4, 1));
        }
    }
}
