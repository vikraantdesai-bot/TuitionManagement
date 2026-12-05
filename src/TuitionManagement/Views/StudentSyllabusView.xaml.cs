using TuitionManagement.ViewModels;

namespace TuitionManagement.Views;

public partial class StudentSyllabusView : ContentView
{
    private bool? _isCompact;

    public StudentSyllabusView() => InitializeComponent();

    // Saves a topic's or chapter's remarks when the field loses focus (avoids writing on every keystroke).
    private async void OnRemarksUnfocused(object? sender, FocusEventArgs e)
    {
        if (sender is not Entry { BindingContext: { } row }) return;
        if (BindingContext is not StudentSyllabusViewModel vm) return;

        switch (row)
        {
            case TopicRow topic:
                await vm.SaveRemarksAsync(topic);
                break;
            case ChapterRow chapter:
                await vm.SaveChapterRemarksAsync(chapter);
                break;
        }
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
            PickerBar.ColumnSpacing = 12;
            PickerBar.RowSpacing = 10;
            PickerBar.ColumnDefinitions = Responsive.Columns(Responsive.Star(), GridLength.Auto);
            PickerBar.RowDefinitions = Responsive.Rows(GridLength.Auto, GridLength.Auto);
            Grid.SetRow(StudentPicker, 1);
            Grid.SetColumn(StudentPicker, 0);
            Grid.SetRow(ProgressChip, 1);
            Grid.SetColumn(ProgressChip, 1);

            PaneGrid.ColumnSpacing = 0;
            PaneGrid.RowSpacing = 14;
            PaneGrid.ColumnDefinitions = Responsive.Columns(Responsive.Star());
            PaneGrid.RowDefinitions = Responsive.Rows(Responsive.Star(0.85), Responsive.Star(1.15));
            Grid.SetRow(TreePane, 1);
            Grid.SetColumn(TreePane, 0);
        }
        else
        {
            PickerBar.ColumnSpacing = 12;
            PickerBar.RowSpacing = 0;
            PickerBar.ColumnDefinitions = Responsive.Columns(Responsive.Star(2), GridLength.Auto, Responsive.Star(2), Responsive.Star());
            PickerBar.RowDefinitions = Responsive.Rows(GridLength.Auto);
            Grid.SetRow(StudentPicker, 0);
            Grid.SetColumn(StudentPicker, 2);
            Grid.SetRow(ProgressChip, 0);
            Grid.SetColumn(ProgressChip, 3);

            PaneGrid.ColumnSpacing = 16;
            PaneGrid.RowSpacing = 0;
            PaneGrid.ColumnDefinitions = Responsive.Columns(Responsive.Fixed(280), Responsive.Star());
            PaneGrid.RowDefinitions = Responsive.Rows(Responsive.Star());
            Grid.SetRow(TreePane, 0);
            Grid.SetColumn(TreePane, 1);
        }
    }
}
