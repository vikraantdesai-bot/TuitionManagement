namespace TuitionManagement.Views;

public partial class StudentEditorView : ContentView
{
    private bool? _isCompact;

    public StudentEditorView() => InitializeComponent();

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
            PersonalGrid.ColumnDefinitions = Responsive.StarColumns(1);
            PersonalGrid.RowDefinitions = Responsive.AutoRows(10);
            Responsive.Stack(PersonalGrid);

            AcademicGrid.ColumnDefinitions = Responsive.StarColumns(1);
            AcademicGrid.RowDefinitions = Responsive.AutoRows(6);
            Responsive.Stack(AcademicGrid);

            SubjectLayout.Span = 1;
        }
        else
        {
            PersonalGrid.ColumnDefinitions = Responsive.StarColumns(3);
            PersonalGrid.RowDefinitions = Responsive.AutoRows(4);
            // 3 x 3 fields, then a full-width address editor.
            Responsive.Place(PersonalGrid,
                (0, 0, 1), (0, 1, 1), (0, 2, 1),
                (1, 0, 1), (1, 1, 1), (1, 2, 1),
                (2, 0, 1), (2, 1, 1), (2, 2, 1),
                (3, 0, 3));

            AcademicGrid.ColumnDefinitions = Responsive.StarColumns(4);
            AcademicGrid.RowDefinitions = Responsive.AutoRows(2);
            // 4 fields, then status plus a remarks entry spanning the rest of the row.
            Responsive.Place(AcademicGrid,
                (0, 0, 1), (0, 1, 1), (0, 2, 1), (0, 3, 1),
                (1, 0, 1), (1, 1, 3));

            SubjectLayout.Span = 3;
        }
    }
}
