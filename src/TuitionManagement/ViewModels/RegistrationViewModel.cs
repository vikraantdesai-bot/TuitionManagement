using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Maui.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TuitionManagement.Models;
using TuitionManagement.Services;
using TuitionManagement.Services.Logging;
using TuitionManagement.Services.Pdf;

namespace TuitionManagement.ViewModels;

/// <summary>
/// New student registration: captures the admission details, exports them as a printable PDF form
/// (which can be filled digitally and imported back) and turns submitted forms into students.
/// </summary>
public partial class RegistrationViewModel : ViewModelBase
{
    private const string DateFormat = "dd/MM/yyyy";

    private readonly IStudentService _students;
    private readonly ISubjectService _subjects;
    private readonly ISettingsService _settings;
    private readonly IAppNavigation _nav;
    private readonly INotificationService _notify;
    private readonly IFileSaver _saver;

    public RegistrationViewModel(IStudentService students, ISubjectService subjects, ISettingsService settings,
        IAppNavigation nav, INotificationService notify, IFileSaver saver)
    {
        _students = students;
        _subjects = subjects;
        _settings = settings;
        _nav = nav;
        _notify = notify;
        _saver = saver;
        Title = "New Registration";
    }

    [ObservableProperty] private Student student = new();
    [ObservableProperty] private DateTime admissionDate = DateTime.Today;
    [ObservableProperty] private string dateOfBirthText = string.Empty;
    [ObservableProperty] private string? validationMessage;
    [ObservableProperty] private string importMessage = string.Empty;
    [ObservableProperty] private bool importMessageIsError;
    [ObservableProperty] private string exportMessage = string.Empty;
    [ObservableProperty] private string subjectsSummary = string.Empty;

    public Array Genders { get; } = Enum.GetValues(typeof(Gender));
    public ObservableCollection<string> ClassOptions { get; } = new() { "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11", "12" };
    public ObservableCollection<SubjectOption> SubjectOptions { get; } = new();

    public override async Task OnNavigatedToAsync(object? parameter)
    {
        await RunBusyAsync(async () =>
        {
            await LoadSubjectsAsync();

            var admissionNumber = await _students.GetNextAdmissionNumberAsync();
            Student = new Student
            {
                AdmissionNumber = admissionNumber,
                AdmissionDate = DateTime.Today,
                AcademicYear = _settings.DefaultAcademicYear,
                Status = StudentStatus.Active
            };
            AdmissionDate = DateTime.Today;
            DateOfBirthText = string.Empty;
            ValidationMessage = null;
            ImportMessage = string.Empty;
            ExportMessage = string.Empty;
        });
    }

    [RelayCommand]
    private async Task RegisterAsync()
    {
        ValidationMessage = null;
        ImportMessage = string.Empty;

        await RunBusyAsync(async () =>
        {
            if (!TryApplyDates()) return;

            if (string.IsNullOrWhiteSpace(Student.AdmissionNumber))
                Student.AdmissionNumber = await _students.GetNextAdmissionNumberAsync();

            var validation = await _students.ValidateAsync(Student, true);
            if (!validation.IsValid)
            {
                ValidationMessage = validation.FirstError;
                return;
            }

            var studentId = await _students.CreateAsync(Student);
            await AssignSubjectsAsync(studentId);
            await _notify.ShowToastAsync($"Student registered ({Student.AdmissionNumber}).");
            _nav.ShowStudents();
        });
    }

    [RelayCommand]
    private async Task DownloadPdfAsync()
    {
        ExportMessage = string.Empty;

        await RunBusyAsync(async () =>
        {
            if (!TryApplyDates()) return;

            var fileName = FileName();
            AppLog.Info(nameof(RegistrationViewModel), $"Saving registration PDF as {fileName}.");
            var pdf = RegistrationPdfWriter.Create(ToForm(), Student.AdmissionNumber, DateTime.Now);
            var path = await SavePdfAsync(fileName, pdf);
            if (path is null) return;

            ExportMessage = $"PDF saved to {path}";
            AppLog.Info(nameof(RegistrationViewModel), ExportMessage);
            await _notify.ShowToastAsync(ExportMessage);
        });
    }

    /// <summary>
    /// Windows and Android write straight into Downloads: the toolkit's save picker can come back
    /// "cancelled" without ever showing a dialog, which looks like nothing happened.
    /// iOS and Mac keep the system picker so the file lands in the Files app.
    /// </summary>
    private async Task<string?> SavePdfAsync(string fileName, byte[] pdf)
    {
        if (OperatingSystem.IsWindows() || OperatingSystem.IsAndroid())
            return await PdfFileStore.SaveToDownloadsAsync(fileName, pdf);

        using var stream = new MemoryStream(pdf);
        var result = await _saver.SaveAsync(fileName, stream, CancellationToken.None);
        if (result.IsSuccessful) return result.FilePath;
        if (result.Exception is not null) throw result.Exception;
        return null;
    }

    /// <summary>Hands the PDF to the OS: the default viewer prints it, or share sends it to a print app.</summary>
    [RelayCommand]
    private async Task PrintAsync()
    {
        await RunBusyAsync(async () =>
        {
            if (!TryApplyDates()) return;

            var path = Path.Combine(FileSystem.CacheDirectory, FileName());
            await File.WriteAllBytesAsync(path, RegistrationPdfWriter.Create(ToForm(), Student.AdmissionNumber, DateTime.Now));

            var opened = await Launcher.Default.OpenAsync(new OpenFileRequest("Registration form", new ReadOnlyFile(path)));
            if (opened)
            {
                await _notify.ShowToastAsync("Opened in your PDF viewer — print from there.");
                return;
            }

            await Share.Default.RequestAsync(new ShareFileRequest("Registration form", new ShareFile(path)));
        });
    }

    [RelayCommand]
    private async Task ImportPdfAsync()
    {
        ImportMessage = string.Empty;
        ImportMessageIsError = false;

        await RunBusyAsync(async () =>
        {
            var picked = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Select a filled registration PDF" });
            if (picked is null) return;

            if (!picked.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                ImportMessageIsError = true;
                ImportMessage = "Select a registration PDF.";
                return;
            }

            byte[] bytes;
            using (var source = await picked.OpenReadAsync())
            using (var buffer = new MemoryStream())
            {
                await source.CopyToAsync(buffer);
                bytes = buffer.ToArray();
            }

            RegistrationPdfReadResult read;
            try
            {
                read = RegistrationPdfReader.Read(bytes);
            }
            catch (Exception ex)
            {
                ImportMessageIsError = true;
                ImportMessage = "Could not read that PDF: " + ex.Message;
                return;
            }

            if (read.FieldsFound == 0)
            {
                ImportMessageIsError = true;
                ImportMessage = "No registration fields found in this PDF. Fill the downloaded form digitally " +
                                "(or scan the paper form with OCR) and import again.";
                return;
            }

            ApplyForm(read.Form);

            ImportMessageIsError = read.FieldsFound < 3;
            ImportMessage = $"Imported {read.FieldsFound} field(s) from {picked.FileName}. Review the details, then Register.";
            await _notify.ShowToastAsync($"{read.FieldsFound} field(s) imported.");
        });
    }

    [RelayCommand]
    private async Task ClearAsync()
    {
        var admissionNumber = Student.AdmissionNumber;
        Student = new Student
        {
            AdmissionNumber = string.IsNullOrWhiteSpace(admissionNumber)
                ? await _students.GetNextAdmissionNumberAsync()
                : admissionNumber,
            AdmissionDate = DateTime.Today,
            AcademicYear = _settings.DefaultAcademicYear,
            Status = StudentStatus.Active
        };
        AdmissionDate = DateTime.Today;
        DateOfBirthText = string.Empty;
        ValidationMessage = null;
        ImportMessage = string.Empty;
        ImportMessageIsError = false;
        ExportMessage = string.Empty;
        foreach (var option in SubjectOptions) option.IsSelected = false;
        RecalculateSubjectsSummary();
    }

    [RelayCommand]
    private void ToggleSubject(SubjectOption? option)
    {
        if (option is null) return;
        option.IsSelected = !option.IsSelected;
    }

    private async Task LoadSubjectsAsync()
    {
        var subjects = await _subjects.GetActiveAsync();
        SubjectOptions.Clear();
        foreach (var subject in subjects)
        {
            var option = new SubjectOption { Subject = subject };
            option.Changed += RecalculateSubjectsSummary;
            SubjectOptions.Add(option);
        }
        RecalculateSubjectsSummary();
    }

    private async Task AssignSubjectsAsync(int studentId)
    {
        foreach (var option in SubjectOptions.Where(o => o.IsSelected))
            await _subjects.AssignAsync(studentId, option.Subject.SubjectId, Student.AcademicYear);
    }

    private void RecalculateSubjectsSummary()
    {
        var selected = SubjectOptions.Where(o => o.IsSelected).ToList();
        if (SubjectOptions.Count == 0)
            SubjectsSummary = "No subjects available — add them in Subject Master.";
        else if (selected.Count == 0)
            SubjectsSummary = "No subjects selected.";
        else
            SubjectsSummary = string.Format(CultureInfo.GetCultureInfo("en-IN"),
                "{0} subject(s) selected · standard monthly total {1:C2}",
                selected.Count, selected.Sum(o => o.Subject.Fee));
    }

    private void SelectSubjects(string value)
    {
        var names = value.Split(new[] { ',', ';', '\r', '\n' },
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var option in SubjectOptions)
            option.IsSelected = names.Any(name =>
                string.Equals(name, option.Subject.SubjectName, StringComparison.OrdinalIgnoreCase));
    }

    private string SelectedSubjectsText() =>
        string.Join(", ", SubjectOptions.Where(o => o.IsSelected).Select(o => o.Subject.SubjectName));

    private bool TryApplyDates()
    {
        if (string.IsNullOrWhiteSpace(DateOfBirthText))
        {
            Student.DateOfBirth = null;
        }
        else if (DateTime.TryParseExact(DateOfBirthText.Trim(), new[] { "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "yyyy-MM-dd" },
                     null, System.Globalization.DateTimeStyles.None, out var dob))
        {
            if (dob > DateTime.Today)
            {
                ValidationMessage = "Date of birth cannot be in the future.";
                return false;
            }
            Student.DateOfBirth = dob;
        }
        else
        {
            ValidationMessage = "Enter the date of birth as DD/MM/YYYY.";
            return false;
        }

        Student.AdmissionDate = AdmissionDate;
        return true;
    }

    private RegistrationForm ToForm() => new()
    {
        FullName = Student.FullName,
        GuardianName = Student.GuardianName ?? string.Empty,
        DateOfBirth = Student.DateOfBirth?.ToString(DateFormat, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty,
        Gender = Student.Gender?.ToString() ?? string.Empty,
        ClassName = Student.ClassName,
        AcademicYear = Student.AcademicYear ?? string.Empty,
        Subjects = SelectedSubjectsText(),
        AvailableSubjects = SubjectOptions.Select(o => o.Subject.SubjectName).ToList(),
        AdmissionDate = AdmissionDate.ToString(DateFormat, System.Globalization.CultureInfo.InvariantCulture),
        MonthlyFee = Student.MonthlyFee.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
        MobileNumber = Student.MobileNumber,
        AlternateMobile = Student.AlternateMobileNumber ?? string.Empty,
        Email = Student.Email ?? string.Empty,
        SchoolName = Student.SchoolName ?? string.Empty,
        Address = Student.Address ?? string.Empty,
        Remarks = Student.Remarks ?? string.Empty
    };

    private void ApplyForm(RegistrationForm form)
    {
        Student = new Student
        {
            AdmissionNumber = Student.AdmissionNumber,
            FullName = form.FullName.Trim(),
            GuardianName = Blank(form.GuardianName),
            DateOfBirth = ParseDate(form.DateOfBirth),
            Gender = ParseGender(form.Gender),
            MobileNumber = form.MobileNumber.Trim(),
            AlternateMobileNumber = Blank(form.AlternateMobile),
            Email = Blank(form.Email),
            Address = Blank(form.Address),
            SchoolName = Blank(form.SchoolName),
            ClassName = form.ClassName.Trim(),
            AcademicYear = Blank(form.AcademicYear) ?? Student.AcademicYear,
            AdmissionDate = ParseDate(form.AdmissionDate) ?? Student.AdmissionDate,
            MonthlyFee = ParseMoney(form.MonthlyFee),
            Status = StudentStatus.Active,
            Remarks = Blank(form.Remarks)
        };

        DateOfBirthText = Student.DateOfBirth?.ToString(DateFormat, System.Globalization.CultureInfo.InvariantCulture)
                          ?? form.DateOfBirth.Trim();
        AdmissionDate = Student.AdmissionDate;
        SelectSubjects(form.Subjects);
    }

    private string FileName()
    {
        var admission = Student.AdmissionNumber;
        var safe = string.Concat(admission.Where(ch => !Path.GetInvalidFileNameChars().Contains(ch)));
        if (safe.Length == 0) safe = "New";
        return $"Registration-{safe}-{DateTime.Now:yyyyMMdd}.pdf";
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static DateTime? ParseDate(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return DateTime.TryParseExact(value.Trim(), new[] { "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "yyyy-MM-dd" },
            System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var date)
            ? date
            : null;
    }

    private static Gender? ParseGender(string value) =>
        Enum.TryParse<Gender>(value.Trim(), true, out var gender) ? gender : null;

    private static decimal ParseMoney(string value)
    {
        var raw = new string(value.Where(ch => char.IsDigit(ch) || ch is '.' or ',').ToArray()).Replace(",", "");
        return decimal.TryParse(raw, System.Globalization.NumberStyles.Number,
            System.Globalization.CultureInfo.InvariantCulture, out var amount)
            ? amount
            : 0m;
    }
}
