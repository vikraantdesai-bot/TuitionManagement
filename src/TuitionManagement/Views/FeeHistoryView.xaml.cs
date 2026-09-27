namespace TuitionManagement.Views;

public partial class FeeHistoryView : ContentView
{
    private bool? _isCompact;

    public FeeHistoryView()
    {
        InitializeComponent();
        WideTable.Attach(PaymentsScroller, PaymentsHost, 1000);
        WideTable.Attach(MonthlyScroller, MonthlyHost, 760);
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

    // FilterBar children: Entry, Find, Mode, FromDate, ToDate, Apply/All buttons.
    private void ApplyLayout(bool compact)
    {
        if (compact)
        {
            FilterBar.RowSpacing = 10;
            FilterBar.ColumnDefinitions = Responsive.StarColumns(2);
            FilterBar.RowDefinitions = Responsive.AutoRows(4);
            Responsive.Place(FilterBar,
                (0, 0, 1), (0, 1, 1),
                (1, 0, 2),
                (2, 0, 1), (2, 1, 1),
                (3, 0, 2));
        }
        else
        {
            FilterBar.RowSpacing = 0;
            FilterBar.ColumnDefinitions = Responsive.Columns(
                Responsive.Star(2), GridLength.Auto, Responsive.Star(), Responsive.Star(), Responsive.Star(), GridLength.Auto);
            FilterBar.RowDefinitions = Responsive.AutoRows(1);
            Responsive.Place(FilterBar,
                (0, 0, 1), (0, 1, 1), (0, 2, 1), (0, 3, 1), (0, 4, 1), (0, 5, 1));
        }
    }
}
