using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using TuitionManagement.Api.Endpoints;
using TuitionManagement.Api.Security;
using TuitionManagement.Data;
using TuitionManagement.Services;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    // A Windows Service starts with C:\Windows\System32 as its working directory, so pin
    // the content root to the executable folder or appsettings.json won't be found.
    ContentRootPath = AppContext.BaseDirectory
});

// Runs as a Windows Service when started by the SCM, and as a normal console app otherwise.
builder.Host.UseWindowsService(options => options.ServiceName = "VeersAcademyApi");

builder.Services.AddHttpContextAccessor();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Connection string 'DefaultConnection' not found. Configure it in appsettings.json " +
        "or the ConnectionStrings__DefaultConnection environment variable.");

builder.Services.AddDbContext<AppDbContext>(options => options.UseMySQL(connectionString));

// The EF services stamp CreatedBy/ModifiedBy from the bearer token of the current request.
builder.Services.AddScoped<ISessionService, ApiSessionService>();

builder.Services.AddScoped<IStudentService, StudentService>();
builder.Services.AddScoped<ISubjectService, SubjectService>();
builder.Services.AddScoped<IFeeService, FeeService>();
builder.Services.AddScoped<ISyllabusService, SyllabusService>();
builder.Services.AddScoped<IProgressService, ProgressService>();
builder.Services.AddScoped<IAttendanceService, AttendanceService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<IBackupService, BackupService>();

JwtOptions jwtOptions;
using (var startupLoggers = LoggerFactory.Create(logging => logging.AddConsole()))
{
    jwtOptions = JwtTokenFactory.ReadOptions(
        builder.Configuration, startupLoggers.CreateLogger("Startup"), builder.Environment.ContentRootPath);
}
builder.Services.AddSingleton(jwtOptions);

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
        };
    });
builder.Services.AddAuthorization();

builder.Services.ConfigureHttpJsonOptions(options =>
{
    // Students, fees and syllabi are object graphs; send cycles as null rather than failing.
    options.SerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
});

var app = builder.Build();

// Same provisioning path as the desktop app: existing SQL script, migrations, or EnsureCreated.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    try
    {
        await DbInitializer.InitializeAsync(db, app.Logger);
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "Database initialization failed. Check the connection string and MySQL availability.");
    }
}

app.UseAuthentication();
app.UseAuthorization();

app.MapAuthEndpoints();
app.MapStudentEndpoints();
app.MapSubjectEndpoints();
app.MapFeeEndpoints();
app.MapSyllabusEndpoints();
app.MapProgressEndpoints();
app.MapAttendanceEndpoints();
app.MapDashboardEndpoints();
app.MapReportEndpoints();
app.MapOcrEndpoints();
app.MapBackupEndpoints();

app.Run();
