using Microsoft.EntityFrameworkCore;
using TuitionManagement.Models;

namespace TuitionManagement.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<AcademicYear> AcademicYears => Set<AcademicYear>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<StudentSubject> StudentSubjects => Set<StudentSubject>();
    public DbSet<Syllabus> Syllabus => Set<Syllabus>();
    public DbSet<SyllabusChapter> SyllabusChapters => Set<SyllabusChapter>();
    public DbSet<SyllabusTopic> SyllabusTopics => Set<SyllabusTopic>();
    public DbSet<StudentTopicProgress> StudentTopicProgress => Set<StudentTopicProgress>();
    public DbSet<StudentChapterProgress> StudentChapterProgress => Set<StudentChapterProgress>();
    public DbSet<StudentFee> StudentFees => Set<StudentFee>();
    public DbSet<FeePayment> FeePayments => Set<FeePayment>();
    public DbSet<SmsReminder> SmsReminders => Set<SmsReminder>();
    public DbSet<Attendance> StudentAttendance => Set<Attendance>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ---- Users ----
        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("Users");
            e.HasKey(x => x.UserId);
            e.Property(x => x.Username).HasMaxLength(50).IsRequired();
            e.HasIndex(x => x.Username).IsUnique();
            e.Property(x => x.PasswordHash).HasMaxLength(500).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            e.Property(x => x.Role).HasConversion<string>().HasMaxLength(30);
        });

        // ---- AcademicYears ----
        modelBuilder.Entity<AcademicYear>(e =>
        {
            e.ToTable("AcademicYears");
            e.HasKey(x => x.AcademicYearId);
            e.Property(x => x.YearName).HasMaxLength(20).IsRequired();
            e.HasIndex(x => x.YearName).IsUnique();
        });

        // ---- Students ----
        modelBuilder.Entity<Student>(e =>
        {
            e.ToTable("Students");
            e.HasKey(x => x.StudentId);
            e.Property(x => x.AdmissionNumber).HasMaxLength(30).IsRequired();
            e.HasIndex(x => x.AdmissionNumber).IsUnique();
            e.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            e.Property(x => x.MobileNumber).HasMaxLength(20).IsRequired();
            e.Property(x => x.AlternateMobileNumber).HasMaxLength(20);
            e.Property(x => x.Email).HasMaxLength(150);
            e.Property(x => x.GuardianName).HasMaxLength(150);
            e.Property(x => x.Address).HasMaxLength(500);
            e.Property(x => x.SchoolName).HasMaxLength(150);
            e.Property(x => x.ClassName).HasMaxLength(30).IsRequired();
            e.Property(x => x.AcademicYear).HasMaxLength(20);
            e.Property(x => x.MonthlyFee).HasColumnType("decimal(12,2)");
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Gender).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Remarks).HasMaxLength(500);
            e.Property(x => x.CreatedBy).HasMaxLength(50);
            e.Property(x => x.ModifiedBy).HasMaxLength(50);
        });

        // ---- Subjects ----
        modelBuilder.Entity<Subject>(e =>
        {
            e.ToTable("Subjects");
            e.HasKey(x => x.SubjectId);
            e.Property(x => x.SubjectCode).HasMaxLength(20).IsRequired();
            e.HasIndex(x => x.SubjectCode).IsUnique();
            e.Property(x => x.SubjectName).HasMaxLength(100).IsRequired();
            e.Property(x => x.ClassName).HasMaxLength(30);
            e.Property(x => x.Board).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Description).HasMaxLength(500);
            e.Property(x => x.Fee).HasColumnType("decimal(12,2)");
        });

        // ---- StudentSubjects ----
        modelBuilder.Entity<StudentSubject>(e =>
        {
            e.ToTable("StudentSubjects");
            e.HasKey(x => x.StudentSubjectId);
            e.Property(x => x.AcademicYear).HasMaxLength(20);
            e.Property(x => x.Fee).HasColumnType("decimal(12,2)");
            e.Ignore(x => x.EffectiveFee);
            e.HasIndex(x => new { x.StudentId, x.SubjectId, x.AcademicYear }).IsUnique();
            e.HasOne(x => x.Student).WithMany(s => s.StudentSubjects).HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Subject).WithMany(s => s.StudentSubjects).HasForeignKey(x => x.SubjectId).OnDelete(DeleteBehavior.Cascade);
        });

        // ---- Syllabus ----
        modelBuilder.Entity<Syllabus>(e =>
        {
            e.ToTable("Syllabus");
            e.HasKey(x => x.SyllabusId);
            e.Property(x => x.ClassName).HasMaxLength(30).IsRequired();
            e.Property(x => x.AcademicYear).HasMaxLength(20).IsRequired();
            e.Property(x => x.Board).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Description).HasMaxLength(500);
            e.HasIndex(x => new { x.SubjectId, x.ClassName, x.AcademicYear }).IsUnique();
            e.HasOne(x => x.Subject).WithMany(s => s.Syllabi).HasForeignKey(x => x.SubjectId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SyllabusChapter>(e =>
        {
            e.ToTable("SyllabusChapters");
            e.HasKey(x => x.ChapterId);
            e.Property(x => x.ChapterName).HasMaxLength(200).IsRequired();
            e.HasIndex(x => new { x.SyllabusId, x.ChapterNumber }).IsUnique();
            e.HasOne(x => x.Syllabus).WithMany(s => s.Chapters).HasForeignKey(x => x.SyllabusId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SyllabusTopic>(e =>
        {
            e.ToTable("SyllabusTopics");
            e.HasKey(x => x.TopicId);
            e.Property(x => x.TopicName).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(500);
            e.HasOne(x => x.Chapter).WithMany(c => c.Topics).HasForeignKey(x => x.ChapterId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StudentTopicProgress>(e =>
        {
            e.ToTable("StudentTopicProgress");
            e.HasKey(x => x.ProgressId);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Remarks).HasMaxLength(500);
            e.Property(x => x.UpdatedBy).HasMaxLength(50);
            e.HasIndex(x => new { x.StudentId, x.TopicId }).IsUnique();
            e.HasOne(x => x.Student).WithMany(s => s.TopicProgress).HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Topic).WithMany(t => t.Progress).HasForeignKey(x => x.TopicId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<StudentChapterProgress>(e =>
        {
            e.ToTable("StudentChapterProgress");
            e.HasKey(x => x.ChapterProgressId);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Remarks).HasMaxLength(500);
            e.Property(x => x.UpdatedBy).HasMaxLength(50);
            e.HasIndex(x => new { x.StudentId, x.ChapterId }).IsUnique();
            e.HasOne(x => x.Student).WithMany(s => s.ChapterProgress).HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Chapter).WithMany(c => c.Progress).HasForeignKey(x => x.ChapterId).OnDelete(DeleteBehavior.Cascade);
        });

        // ---- StudentFees ----
        modelBuilder.Entity<StudentFee>(e =>
        {
            e.ToTable("StudentFees");
            e.HasKey(x => x.StudentFeeId);
            e.Property(x => x.ExpectedFee).HasColumnType("decimal(12,2)");
            e.Property(x => x.PaidAmount).HasColumnType("decimal(12,2)");
            e.Property(x => x.PaymentStatus).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => new { x.StudentId, x.FeeMonth, x.FeeYear }).IsUnique();
            e.Ignore(x => x.Balance);
            e.Ignore(x => x.MonthName);
            e.Ignore(x => x.Period);
            e.HasOne(x => x.Student).WithMany(s => s.StudentFees).HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Cascade);
        });

        // ---- FeePayments ----
        modelBuilder.Entity<FeePayment>(e =>
        {
            e.ToTable("FeePayments");
            e.HasKey(x => x.PaymentId);
            e.Property(x => x.Amount).HasColumnType("decimal(12,2)");
            e.Property(x => x.PaymentMode).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.TransactionReference).HasMaxLength(100);
            e.Property(x => x.ReceiptNumber).HasMaxLength(30).IsRequired();
            e.HasIndex(x => x.ReceiptNumber).IsUnique();
            e.Property(x => x.Remarks).HasMaxLength(500);
            e.Property(x => x.EnteredBy).HasMaxLength(50);
            e.HasOne(x => x.StudentFee).WithMany(f => f.Payments).HasForeignKey(x => x.StudentFeeId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Student).WithMany(s => s.FeePayments).HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
        });

        // ---- SmsReminders (one row per student per month) ----
        modelBuilder.Entity<SmsReminder>(e =>
        {
            e.ToTable("SmsReminders");
            e.HasKey(x => x.SmsReminderId);
            e.Property(x => x.AmountDue).HasColumnType("decimal(12,2)");
            e.Property(x => x.MobileNumber).HasMaxLength(20).IsRequired();
            e.Property(x => x.Message).HasMaxLength(500).IsRequired();
            e.Property(x => x.Channel).HasMaxLength(20).IsRequired();
            e.Property(x => x.Status).HasMaxLength(20).IsRequired();
            e.Property(x => x.ProviderMessageId).HasMaxLength(100);
            e.Property(x => x.ErrorDetail).HasMaxLength(500);
            e.Property(x => x.SentBy).HasMaxLength(50);
            e.HasIndex(x => new { x.StudentId, x.FeeYear, x.FeeMonth }).IsUnique();
            e.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.StudentFee).WithMany().HasForeignKey(x => x.StudentFeeId).OnDelete(DeleteBehavior.SetNull);
        });

        // ---- StudentAttendance (one row per student per day) ----
        modelBuilder.Entity<Attendance>(e =>
        {
            e.ToTable("StudentAttendance");
            e.HasKey(x => x.AttendanceId);
            e.Property(x => x.AttendanceDate).HasColumnType("date");
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Note).HasMaxLength(300);
            e.Property(x => x.MarkedBy).HasMaxLength(50);
            e.HasIndex(x => new { x.StudentId, x.AttendanceDate }).IsUnique();
            e.HasIndex(x => x.AttendanceDate);
            e.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
