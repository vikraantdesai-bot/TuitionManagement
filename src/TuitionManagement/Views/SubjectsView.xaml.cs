namespace TuitionManagement.Views;

public partial class SubjectsView : ContentView
{
    private bool? _isCompact;

    public SubjectsView()
    {
        InitializeComponent();
        WideTable.Attach(TableScroller, TableHost, 1200);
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

    // Compact (phones): toolbar stacks and the editor becomes single-column.
    private void ApplyLayout(bool compact)
    {
        if (compact)
        {
            FilterBar.RowSpacing = 10;
            FilterBar.ColumnDefinitions = Responsive.StarColumns(2);
            FilterBar.RowDefinitions = Responsive.AutoRows(3);
            Responsive.Place(FilterBar, (0, 0, 2), (1, 0, 2), (2, 0, 1), (2, 1, 1));

            EditorGrid.RowSpacing = 10;
            EditorGrid.ColumnDefinitions = Responsive.StarColumns(1);
            EditorGrid.RowDefinitions = Responsive.AutoRows(6);
            Responsive.Stack(EditorGrid);
        }
        else
        {
            FilterBar.RowSpacing = 0;
            FilterBar.ColumnDefinitions = Responsive.Columns(
                Responsive.Star(2), Responsive.Star(), GridLength.Auto, GridLength.Auto);
            FilterBar.RowDefinitions = Responsive.AutoRows(1);
            Responsive.Place(FilterBar, (0, 0, 1), (0, 1, 1), (0, 2, 1), (0, 3, 1));

            EditorGrid.RowSpacing = 0;
            EditorGrid.ColumnDefinitions = Responsive.StarColumns(3);
            EditorGrid.RowDefinitions = Responsive.AutoRows(2);
            Responsive.Place(EditorGrid, (0, 0, 1), (0, 1, 1), (0, 2, 1), (1, 0, 1), (1, 1, 1), (1, 2, 1));
        }
    }
}
