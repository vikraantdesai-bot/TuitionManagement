using Microsoft.Extensions.DependencyInjection;
using TuitionManagement.Services;
using TuitionManagement.Views;

namespace TuitionManagement;

public partial class App : Application
{
    private readonly IServiceProvider _services;

    public App(IServiceProvider services)
    {
        _services = services;
        InitializeComponent();
        ThemeService.ApplySaved();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(_services.GetRequiredService<LoginPage>())
        {
            Title = "Veers Academy",
            MinimumWidth = 420,
            MinimumHeight = 600,
        };
        return window;
    }
}
