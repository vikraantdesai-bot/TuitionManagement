using TuitionManagement.Services;
using TuitionManagement.ViewModels;

namespace TuitionManagement.Views;

public partial class LoginPage : ContentPage
{
    private bool? _isCompact;

    public LoginPage(LoginViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;

        // Enter in the username box moves to the password box.
        UsernameEntry.Completed += (_, _) => PasswordEntry.Focus();

        ApplyBrandGradient();
        ThemeService.ThemeChanged += (_, _) => ApplyBrandGradient();
    }

    private void ApplyBrandGradient()
    {
        var colors = ThemeService.Current?.Colors;
        if (colors is null) return;
        BrandPanel.Background = new LinearGradientBrush(
            new GradientStopCollection
            {
                new GradientStop(colors["BrandGradientStart"], 0f),
                new GradientStop(colors["BrandGradientEnd"], 1f),
            },
            new Point(0, 0), new Point(1, 1));
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0) return;

        // The brand panel needs room; below this width only the form is shown.
        var compact = width < 900;
        if (_isCompact == compact) return;
        _isCompact = compact;

        BrandPanel.IsVisible = !compact;
        CompactLogo.IsVisible = compact;
        Grid.SetColumn(FormPanel, compact ? 0 : 1);
        Grid.SetColumnSpan(FormPanel, compact ? 2 : 1);
    }
}
