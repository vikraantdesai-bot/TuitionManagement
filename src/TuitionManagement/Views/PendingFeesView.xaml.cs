namespace TuitionManagement.Views;

public partial class PendingFeesView : ContentView
{
    private bool? _isCompact;

    public PendingFeesView()
    {
        InitializeComponent();
        WideTable.Attach(TableScroller, TableHost, 1120);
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

    // SummaryGrid children: Total Outstanding card, Pending Records card, search card.
    private void ApplyLayout(bool compact)
    {
        if (compact)
        {
            // Stacked so the money values keep their full width on phones.
            SummaryGrid.RowSpacing = 12;
            SummaryGrid.ColumnDefinitions = Responsive.StarColumns(1);
            SummaryGrid.RowDefinitions = Responsive.AutoRows(3);
            Responsive.Stack(SummaryGrid);
        }
        else
        {
            SummaryGrid.RowSpacing = 0;
            SummaryGrid.ColumnDefinitions = Responsive.Columns(
                Responsive.Star(), Responsive.Star(), Responsive.Star(2));
            SummaryGrid.RowDefinitions = Responsive.AutoRows(1);
            Responsive.Place(SummaryGrid, (0, 0, 1), (0, 1, 1), (0, 2, 1));
        }
    }
}
