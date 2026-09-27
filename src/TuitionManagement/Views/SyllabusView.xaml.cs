namespace TuitionManagement.Views;

public partial class SyllabusView : ContentView
{
    private bool? _isCompact;

    public SyllabusView() => InitializeComponent();

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0) return;
        var compact = width < Responsive.CompactBreakpoint;
        if (_isCompact == compact) return;
        _isCompact = compact;
        ApplyLayout(compact);
    }

    private void ApplyLayout(bool compact)
    {
        if (compact)
        {
            RootGrid.ColumnSpacing = 0;
            RootGrid.RowSpacing = 16;
            RootGrid.ColumnDefinitions = Responsive.Columns(Responsive.Star());
            RootGrid.RowDefinitions = Responsive.Rows(Responsive.Star(), Responsive.Star(1.2));
            Grid.SetRow(RightPane, 1);
            Grid.SetColumn(RightPane, 0);
        }
        else
        {
            RootGrid.ColumnSpacing = 16;
            RootGrid.RowSpacing = 0;
            RootGrid.ColumnDefinitions = Responsive.Columns(Responsive.Fixed(360), Responsive.Star());
            RootGrid.RowDefinitions = Responsive.Rows(Responsive.Star());
            Grid.SetRow(RightPane, 0);
            Grid.SetColumn(RightPane, 1);
        }
    }
}
