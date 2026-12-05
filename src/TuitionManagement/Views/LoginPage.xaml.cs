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
