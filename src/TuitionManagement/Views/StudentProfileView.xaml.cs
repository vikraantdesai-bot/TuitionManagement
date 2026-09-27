namespace TuitionManagement.Views;

public partial class StudentProfileView : ContentView
{
    private const double FeePreviewDesignWidth = 700;

    private bool? _isCompact;

    public StudentProfileView()
    {
        InitializeComponent();
        WideTable.Attach(FeePreviewScroller, FeePreviewHost, FeePreviewDesignWidth);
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

    private void ApplyLayout(bool compact)
    {
        if (compact)
        {
            HeaderGrid.ColumnSpacing = 16;
            HeaderGrid.RowSpacing = 12;
            HeaderGrid.ColumnDefinitions = Responsive.Columns(GridLength.Auto, Responsive.Star());
            HeaderGrid.RowDefinitions = Responsive.Rows(GridLength.Auto, GridLength.Auto);
            Grid.SetRow(HeaderActions, 1);
            Grid.SetColumn(HeaderActions, 0);
            Grid.SetColumnSpan(HeaderActions, 2);

            CardRow.ColumnSpacing = 0;
            CardRow.RowSpacing = 16;
            CardRow.ColumnDefinitions = Responsive.Columns(Responsive.Star());
            CardRow.RowDefinitions = Responsive.Rows(GridLength.Auto, GridLength.Auto, GridLength.Auto);
            Grid.SetRow(AcademicCard, 1);
            Grid.SetColumn(AcademicCard, 0);
            Grid.SetRow(FeeStatusCard, 2);
            Grid.SetColumn(FeeStatusCard, 0);
        }
        else
        {
            HeaderGrid.ColumnSpacing = 16;
            HeaderGrid.RowSpacing = 0;
            HeaderGrid.ColumnDefinitions = Responsive.Columns(GridLength.Auto, Responsive.Star(), GridLength.Auto);
            HeaderGrid.RowDefinitions = Responsive.Rows(GridLength.Auto);
            Grid.SetRow(HeaderActions, 0);
            Grid.SetColumn(HeaderActions, 2);
            Grid.SetColumnSpan(HeaderActions, 1);

            CardRow.ColumnSpacing = 16;
            CardRow.RowSpacing = 0;
            CardRow.ColumnDefinitions = Responsive.Columns(Responsive.Star(), Responsive.Star(), Responsive.Star());
            CardRow.RowDefinitions = Responsive.Rows(GridLength.Auto);
            Grid.SetRow(AcademicCard, 0);
            Grid.SetColumn(AcademicCard, 1);
            Grid.SetRow(FeeStatusCard, 0);
            Grid.SetColumn(FeeStatusCard, 2);
        }
    }
}
