using TuitionManagement.ViewModels;

namespace TuitionManagement.Views;

public partial class AdminConsolePage : ContentPage
{
    private const double SidebarWidth = 248;

    private bool? _isCompact;
    private bool _drawerBusy;

    public AdminConsolePage(AdminConsoleViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (BindingContext is AdminConsoleViewModel vm)
            await vm.OnNavigatedToAsync(null);
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width <= 0) return;

        // Layout is driven by device width in device-independent pixels, not by platform.
        var compact = width < Responsive.CompactBreakpoint;
        if (_isCompact == compact) return;
        _isCompact = compact;
        ApplyLayout(compact);
    }

    /// <summary>Wide: sidebar docked. Compact: sidebar hidden off-canvas behind a hamburger.</summary>
    private void ApplyLayout(bool compact)
    {
        // Hosted pages read this via DynamicResource so their outer padding shrinks on phones.
        if (Application.Current is { } app)
            app.Resources["PagePadding"] = compact ? new Thickness(14) : new Thickness(28);

        HamburgerButton.IsVisible = compact;
        TodayLabel.IsVisible = !compact;
        QuickActions.IsVisible = !compact;
        TopBar.Padding = compact ? new Thickness(10, 10) : new Thickness(28, 16);
        ContentHost.Margin = compact ? new Thickness(0) : new Thickness(SidebarWidth, 0, 0, 0);

        Scrim.IsVisible = false;
        Sidebar.TranslationX = 0;
        Sidebar.IsVisible = !compact;
    }

    private async void OnHamburgerClicked(object? sender, EventArgs e)
    {
        if (_drawerBusy) return;
        _drawerBusy = true;
        try
        {
            if (Sidebar.IsVisible) return;

            Scrim.Opacity = 0;
            Scrim.IsVisible = true;
            Sidebar.IsVisible = true;
            Sidebar.TranslationX = -SidebarWidth;

            await Task.WhenAll(
                Sidebar.TranslateToAsync(0, 0, 180, Easing.CubicOut),
                Scrim.FadeToAsync(1, 180));
        }
        finally
        {
            _drawerBusy = false;
        }
    }

    // Hover highlight for sidebar items (desktop). Selected items keep their own color.
    private void OnMenuPointerEntered(object? sender, PointerEventArgs e)
    {
        if (sender is Border { BindingContext: NavItem { IsSelected: false } } border &&
            Application.Current?.Resources.TryGetValue("SidebarHover", out var hover) == true && hover is Color color)
            border.BackgroundColor = color;
    }

    private void OnMenuPointerExited(object? sender, PointerEventArgs e)
    {
        if (sender is Border border) border.ClearValue(VisualElement.BackgroundColorProperty);
    }

    private async void OnScrimTapped(object? sender, TappedEventArgs e) => await CloseDrawerAsync();

    // Also fires when re-selecting the current page, which should still close the drawer.
    private async void OnMenuTapped(object? sender, TappedEventArgs e) => await CloseDrawerAsync();

    private async Task CloseDrawerAsync()
    {
        if (_drawerBusy || !Sidebar.IsVisible || _isCompact == false) return;
        _drawerBusy = true;
        try
        {
            await Task.WhenAll(
                Sidebar.TranslateToAsync(-SidebarWidth, 0, 140, Easing.CubicIn),
                Scrim.FadeToAsync(0, 140));

            Sidebar.IsVisible = false;
            Sidebar.TranslationX = 0;
            Scrim.IsVisible = false;
        }
        finally
        {
            _drawerBusy = false;
        }
    }
}
