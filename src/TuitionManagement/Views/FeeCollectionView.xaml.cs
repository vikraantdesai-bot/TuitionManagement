namespace TuitionManagement.Views;

public partial class FeeCollectionView : ContentView
{
    private bool? _isCompact;

    public FeeCollectionView()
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

    // Compact (phones): toolbar and payment form stack so wide buttons keep their full text.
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

            PaymentGrid.RowSpacing = 12;
            PaymentGrid.ColumnDefinitions = Responsive.StarColumns(2);
            PaymentGrid.RowDefinitions = Responsive.AutoRows(4);
            Responsive.Place(PaymentGrid,
                (0, 0, 1), (0, 1, 1),
                (1, 0, 1), (1, 1, 1),
                (2, 0, 2),
                (3, 0, 2));
        }
        else
        {
            FilterBar.RowSpacing = 0;
            FilterBar.ColumnDefinitions = Responsive.Columns(
                Responsive.Star(), Responsive.Fixed(120), Responsive.Fixed(120), GridLength.Auto, GridLength.Auto);
            FilterBar.RowDefinitions = Responsive.AutoRows(1);
            Responsive.Place(FilterBar, (0, 0, 1), (0, 1, 1), (0, 2, 1), (0, 3, 1), (0, 4, 1));

            PaymentGrid.RowSpacing = 0;
            PaymentGrid.ColumnDefinitions = Responsive.StarColumns(4);
            PaymentGrid.RowDefinitions = Responsive.AutoRows(2);
            Responsive.Place(PaymentGrid,
                (0, 0, 1), (0, 1, 1), (0, 2, 1), (0, 3, 1),
                (1, 0, 3), (1, 3, 1));
        }
    }
}
