namespace TuitionManagement.Views;

/// <summary>Shared pieces for the code-behind compact (phone) re-flow used by the shell and hosted pages.</summary>
internal static class Responsive
{
    // Below this width in device-independent pixels the shell overlays its sidebar and pages stack.
    public const double CompactBreakpoint = 720;

    public static GridLength Star(double value = 1) => new(value, GridUnitType.Star);

    public static GridLength Fixed(double value) => new(value);

    public static ColumnDefinitionCollection Columns(params GridLength[] lengths)
    {
        var columns = new ColumnDefinitionCollection();
        foreach (var length in lengths)
            columns.Add(new ColumnDefinition(length));
        return columns;
    }

    public static RowDefinitionCollection Rows(params GridLength[] lengths)
    {
        var rows = new RowDefinitionCollection();
        foreach (var length in lengths)
            rows.Add(new RowDefinition(length));
        return rows;
    }

    public static ColumnDefinitionCollection StarColumns(int count) => Columns(Enumerable.Repeat(Star(), count).ToArray());

    public static RowDefinitionCollection AutoRows(int count) => Rows(Enumerable.Repeat(GridLength.Auto, count).ToArray());

    /// <summary>Assigns cells to a grid's children in declaration order; each tuple is (row, column, columnSpan).</summary>
    public static void Place(Grid grid, params (int Row, int Column, int Span)[] cells)
    {
        for (var i = 0; i < grid.Children.Count && i < cells.Length; i++)
        {
            var child = (BindableObject)grid.Children[i];
            var (row, column, span) = cells[i];
            Grid.SetRow(child, row);
            Grid.SetColumn(child, column);
            Grid.SetColumnSpan(child, span);
        }
    }

    /// <summary>Single-column stack: one child per row, in declaration order.</summary>
    public static void Stack(Grid grid)
    {
        for (var i = 0; i < grid.Children.Count; i++)
        {
            var child = (BindableObject)grid.Children[i];
            Grid.SetRow(child, i);
            Grid.SetColumn(child, 0);
            Grid.SetColumnSpan(child, 1);
        }
    }
}
