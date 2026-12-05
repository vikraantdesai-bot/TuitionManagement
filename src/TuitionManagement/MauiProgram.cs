using System.Text;
using CommunityToolkit.Maui;
using CommunityToolkit.Maui.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TuitionManagement.Services;
using TuitionManagement.Services.Api;
using TuitionManagement.Services.Import;
using TuitionManagement.Services.Logging;
using TuitionManagement.Services.Sms;
using TuitionManagement.Services.WhatsApp;
using TuitionManagement.ViewModels;
using TuitionManagement.Views;

#if WINDOWS
using Microsoft.EntityFrameworkCore;
using TuitionManagement.Data;
using TuitionManagement.Platforms.Windows;
#endif
#if ANDROID
using TuitionManagement.Platforms.Android;
#endif

namespace TuitionManagement;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            // Bundled cross-platform icon font (see Icons.cs). Windows fonts such as
            // Segoe MDL2 Assets do not exist on Android/iOS.
            .ConfigureFonts(fonts => fonts.AddFont("Icons.ttf", "Icons"));

        // Rolling file log under app-data/Logs, surfaced in the in-app Logs screen.
        AppLog.Configure(Path.Combine(FileSystem.AppDataDirectory, "Logs"));

        // ---- Configuration (servers and connection strings are never hard-coded) ----
        var configuration = BuildConfiguration();
        builder.Services.AddSingleton<IConfiguration>(configuration);

        // ---- Platform-neutral services ----
        builder.Services.AddSingleton<IFileSaver>(FileSaver.Default);
        builder.Services.AddSingleton<ISessionService, SessionService>();
        builder.Services.AddSingleton<ISettingsService>(_ => new SettingsService(configuration));
        builder.Services.AddSingleton<IDialogService, DialogService>();
        builder.Services.AddSingleton<INotificationService, ToastNotificationService>();
        builder.Services.AddSingleton<ISmsService, SmsService>();
        builder.Services.AddSingleton<IWhatsAppService, WhatsAppService>();
        builder.Services.AddSingleton<IFeeReminderService, FeeReminderService>();

        // Syllabus import: spreadsheets and PDF text run on-device; OCR uses the Windows engine
        // locally and the API's OCR endpoint on mobile builds.
        builder.Services.AddSingleton<SyllabusFileImporter>();
#if WINDOWS
        builder.Services.AddSingleton<ITextRecognizer, WindowsOcrRecognizer>();
        builder.Services.AddSingleton<IPdfPageRenderer, WindowsPdfPageRenderer>();
#elif ANDROID
        builder.Services.AddSingleton<ITextRecognizer, ApiOcrRecognizer>();
        builder.Services.AddSingleton<IPdfPageRenderer, AndroidPdfPageRenderer>();
#else
        builder.Services.AddSingleton<ITextRecognizer, ApiOcrRecognizer>();
        builder.Services.AddSingleton<IPdfPageRenderer, UnsupportedPdfPageRenderer>();
#endif

        // ---- Data services ----
        if (UseLocalDatabase(configuration))
            AddLocalDataServices(builder.Services, configuration);
        else
            AddRemoteDataServices(builder.Services);

        // ---- ViewModels ----
        builder.Services.AddSingleton<AdminConsoleViewModel>();
        builder.Services.AddSingleton<IAppNavigation>(sp => sp.GetRequiredService<AdminConsoleViewModel>());
        builder.Services.AddTransient<LoginViewModel>();
        builder.Services.AddTransient<DashboardViewModel>();
        builder.Services.AddTransient<StudentsViewModel>();
        builder.Services.AddTransient<RegistrationViewModel>();
        builder.Services.AddTransient<StudentEditorViewModel>();
        builder.Services.AddTransient<StudentProfileViewModel>();
        builder.Services.AddTransient<SubjectsViewModel>();
        builder.Services.AddTransient<FeeCollectionViewModel>();
        builder.Services.AddTransient<FeeHistoryViewModel>();
        builder.Services.AddTransient<PendingFeesViewModel>();
        builder.Services.AddTransient<SyllabusViewModel>();
        builder.Services.AddTransient<StudentSyllabusViewModel>();
        builder.Services.AddTransient<AttendanceViewModel>();
        builder.Services.AddTransient<AttendanceReportViewModel>();
        builder.Services.AddTransient<ReportsViewModel>();
        builder.Services.AddTransient<SettingsViewModel>();
        builder.Services.AddTransient<LogsViewModel>();
        builder.Services.AddTransient<SmsViewModel>();

        // ---- Views ----
        builder.Services.AddTransient<LoginPage>();
        builder.Services.AddTransient<AdminConsolePage>();
        builder.Services.AddTransient<DashboardView>();
        builder.Services.AddTransient<StudentsView>();
        builder.Services.AddTransient<RegistrationView>();
        builder.Services.AddTransient<StudentEditorView>();
        builder.Services.AddTransient<StudentProfileView>();
        builder.Services.AddTransient<SubjectsView>();
        builder.Services.AddTransient<FeeCollectionView>();
        builder.Services.AddTransient<FeeHistoryView>();
        builder.Services.AddTransient<PendingFeesView>();
        builder.Services.AddTransient<SyllabusView>();
        builder.Services.AddTransient<StudentSyllabusView>();
        builder.Services.AddTransient<AttendanceView>();
        builder.Services.AddTransient<AttendanceReportView>();
        builder.Services.AddTransient<ReportsView>();
        builder.Services.AddTransient<SettingsView>();
        builder.Services.AddTransient<LogsView>();
        builder.Services.AddTransient<SmsView>();

        builder.Services.AddLogging();
        builder.Logging.AddProvider(new FileLoggerProvider());
#if DEBUG
        builder.Logging.AddDebug();
#endif

        var app = builder.Build();

#if WINDOWS
        // WinUI gives every CheckBox a 120px minimum width, which pushes its label far away.
        Microsoft.Maui.Handlers.CheckBoxHandler.Mapper.AppendToMapping("CompactCheckBox",
            (handler, _) => handler.PlatformView.MinWidth = 0);

        if (UseLocalDatabase(configuration))
        {
            // Prepare the database at startup (tolerant of SQL-script or migration provisioning).
            // Runs off the UI thread: blocking the WinUI dispatcher here deadlocks the async
            // continuations inside EF Core and the window is never created.
            var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
            var db = app.Services.GetRequiredService<AppDbContext>();
            try
            {
                Task.Run(() => DbInitializer.InitializeAsync(db, logger)).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Database initialization failed. Check the connection string and MySQL availability.");
            }
        }
#endif

        return app;
    }

    /// <summary>
    /// Windows reads appsettings.json next to the executable (editable after publish); the
    /// mobile builds read the copy packaged into the app bundle as an asset.
    /// </summary>
    private static IConfigurationRoot BuildConfiguration()
    {
        var builder = new ConfigurationBuilder();

#if WINDOWS
        builder.SetBasePath(AppContext.BaseDirectory)
               .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
               .AddJsonFile("appsettings.Development.json", optional: true, reloadOnChange: false);
#else
        var packaged = Task.Run(ReadPackagedSettingsAsync).GetAwaiter().GetResult();
        if (!string.IsNullOrWhiteSpace(packaged))
            builder.AddJsonStream(new MemoryStream(Encoding.UTF8.GetBytes(packaged)));
#endif

        builder.AddEnvironmentVariables();
        return builder.Build();
    }

#if !WINDOWS
    private static async Task<string?> ReadPackagedSettingsAsync()
    {
        try
        {
            using var stream = await FileSystem.OpenAppPackageFileAsync("appsettings.json");
            using var reader = new StreamReader(stream);
            return await reader.ReadToEndAsync();
        }
        catch (Exception)
        {
            // No bundled configuration: settings fall back to their built-in defaults.
            return null;
        }
    }
#endif

    /// <summary>
    /// Windows uses MySQL directly; Android and iOS always go through the HTTP API.
    /// Set <c>DataAccess:Mode</c> to <c>Remote</c> on Windows to run the mobile code path.
    /// </summary>
    private static bool UseLocalDatabase(IConfiguration configuration)
    {
#if WINDOWS
        return !string.Equals(configuration["DataAccess:Mode"], "Remote", StringComparison.OrdinalIgnoreCase);
#else
        return false;
#endif
    }

    private static void AddLocalDataServices(IServiceCollection services, IConfiguration configuration)
    {
#if WINDOWS
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Connection string 'DefaultConnection' not found. Configure it in appsettings.json.");

        // Singleton is appropriate for a single-user desktop console.
        // UseLoggerFactory routes EF Core + SQL command traces into the same rolling file log.
        var dbOptions = new DbContextOptionsBuilder<AppDbContext>()
            .UseMySQL(connectionString)
            .UseLoggerFactory(AppLog.EfLoggerFactory)
            .Options;
        services.AddSingleton(new AppDbContext(dbOptions));

        services.AddSingleton<IAuthService, AuthService>();
        services.AddSingleton<IStudentService, StudentService>();
        services.AddSingleton<ISubjectService, SubjectService>();
        services.AddSingleton<IFeeService, FeeService>();
        services.AddSingleton<ISyllabusService, SyllabusService>();
        services.AddSingleton<IProgressService, ProgressService>();
        services.AddSingleton<IAttendanceService, AttendanceService>();
        services.AddSingleton<IDashboardService, DashboardService>();
        services.AddSingleton<IReportService, ReportService>();
        services.AddSingleton<IBackupService, BackupService>();
#else
        throw new InvalidOperationException("Direct database access is only available in the Windows desktop build.");
#endif
    }

    private static void AddRemoteDataServices(IServiceCollection services)
    {
        services.AddSingleton(sp =>
        {
            var settings = sp.GetRequiredService<ISettingsService>();
            return new ApiClient(new HttpClient(new LoggingHttpHandler()), () => settings.ApiBaseUrl);
        });

        services.AddSingleton<IAuthService, HttpAuthService>();
        services.AddSingleton<IStudentService, HttpStudentService>();
        services.AddSingleton<ISubjectService, HttpSubjectService>();
        services.AddSingleton<IFeeService, HttpFeeService>();
        services.AddSingleton<ISyllabusService, HttpSyllabusService>();
        services.AddSingleton<IProgressService, HttpProgressService>();
        services.AddSingleton<IAttendanceService, HttpAttendanceService>();
        services.AddSingleton<IDashboardService, HttpDashboardService>();
        services.AddSingleton<IReportService, HttpReportService>();
        services.AddSingleton<IBackupService, HttpBackupService>();
    }
}
