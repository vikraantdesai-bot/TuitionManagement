/* =============================================================================
   TuitionManagementDB.sql
   Complete SQL Server schema for the Tuition Management System.

   Run this in SSMS / sqlcmd against a SQL Server 2019+ instance.
   It is idempotent-safe for a fresh database: it creates the DB if missing,
   then all tables, constraints, indexes, stored procedures and seed data.

   The EF Core model in the application mirrors this schema exactly. You may
   either (a) run this script, or (b) let EF Core migrations create the schema
   (see README). Do NOT do both against the same database.

   Seed admin credentials:
       Username: admin
       Password: Admin@123
   The PasswordHash below is PBKDF2-HMAC-SHA256, 100000 iterations,
   16-byte salt, 32-byte key, formatted "{iterations}.{saltBase64}.{keyBase64}".
   CHANGE THIS PASSWORD AFTER FIRST LOGIN.
   ============================================================================= */

IF DB_ID(N'TuitionManagementDB') IS NULL
    CREATE DATABASE TuitionManagementDB;
GO

USE TuitionManagementDB;
GO

SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

/* -----------------------------------------------------------------------------
   Drop in reverse-dependency order (safe re-run during development)
   -------------------------------------------------------------------------- */
IF OBJECT_ID(N'dbo.FeePayments', N'U')          IS NOT NULL DROP TABLE dbo.FeePayments;
IF OBJECT_ID(N'dbo.StudentFees', N'U')          IS NOT NULL DROP TABLE dbo.StudentFees;
IF OBJECT_ID(N'dbo.StudentTopicProgress', N'U') IS NOT NULL DROP TABLE dbo.StudentTopicProgress;
IF OBJECT_ID(N'dbo.SyllabusTopics', N'U')       IS NOT NULL DROP TABLE dbo.SyllabusTopics;
IF OBJECT_ID(N'dbo.SyllabusChapters', N'U')     IS NOT NULL DROP TABLE dbo.SyllabusChapters;
IF OBJECT_ID(N'dbo.Syllabus', N'U')             IS NOT NULL DROP TABLE dbo.Syllabus;
IF OBJECT_ID(N'dbo.StudentSubjects', N'U')      IS NOT NULL DROP TABLE dbo.StudentSubjects;
IF OBJECT_ID(N'dbo.Subjects', N'U')             IS NOT NULL DROP TABLE dbo.Subjects;
IF OBJECT_ID(N'dbo.Students', N'U')             IS NOT NULL DROP TABLE dbo.Students;
IF OBJECT_ID(N'dbo.AcademicYears', N'U')        IS NOT NULL DROP TABLE dbo.AcademicYears;
IF OBJECT_ID(N'dbo.Users', N'U')                IS NOT NULL DROP TABLE dbo.Users;
GO

/* =============================================================================
   TABLES
   ============================================================================= */

CREATE TABLE dbo.Users
(
    UserId         INT            IDENTITY(1,1) NOT NULL,
    Username       NVARCHAR(50)   NOT NULL,
    PasswordHash   NVARCHAR(500)  NOT NULL,
    FullName       NVARCHAR(150)  NOT NULL,
    Role           NVARCHAR(30)   NOT NULL CONSTRAINT DF_Users_Role DEFAULT (N'Admin'),
    IsActive       BIT            NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT (1),
    CreatedDate    DATETIME2(3)   NOT NULL CONSTRAINT DF_Users_CreatedDate DEFAULT (SYSUTCDATETIME()),
    LastLoginDate  DATETIME2(3)   NULL,
    CONSTRAINT PK_Users PRIMARY KEY CLUSTERED (UserId),
    CONSTRAINT UQ_Users_Username UNIQUE (Username)
);
GO

CREATE TABLE dbo.AcademicYears
(
    AcademicYearId INT           IDENTITY(1,1) NOT NULL,
    YearName       NVARCHAR(20)  NOT NULL,
    StartDate      DATE          NOT NULL,
    EndDate        DATE          NOT NULL,
    IsActive       BIT           NOT NULL CONSTRAINT DF_AcademicYears_IsActive DEFAULT (1),
    CONSTRAINT PK_AcademicYears PRIMARY KEY CLUSTERED (AcademicYearId),
    CONSTRAINT UQ_AcademicYears_YearName UNIQUE (YearName),
    CONSTRAINT CK_AcademicYears_DateRange CHECK (EndDate >= StartDate)
);
GO

CREATE TABLE dbo.Students
(
    StudentId            INT            IDENTITY(1,1) NOT NULL,
    AdmissionNumber      NVARCHAR(30)   NOT NULL,
    FullName             NVARCHAR(150)  NOT NULL,
    DateOfBirth          DATE           NULL,
    Gender               NVARCHAR(10)   NULL,
    GuardianName         NVARCHAR(150)  NULL,
    MobileNumber         NVARCHAR(20)   NOT NULL,
    AlternateMobileNumber NVARCHAR(20)  NULL,
    Email                NVARCHAR(150)  NULL,
    Address              NVARCHAR(500)  NULL,
    SchoolName           NVARCHAR(150)  NULL,
    ClassName            NVARCHAR(30)   NOT NULL,
    AcademicYear         NVARCHAR(20)   NULL,
    AdmissionDate        DATE           NOT NULL,
    MonthlyFee           DECIMAL(12,2)  NOT NULL CONSTRAINT DF_Students_MonthlyFee DEFAULT (0),
    Status               NVARCHAR(20)   NOT NULL CONSTRAINT DF_Students_Status DEFAULT (N'Active'),
    Remarks              NVARCHAR(500)  NULL,
    CreatedDate          DATETIME2(3)   NOT NULL CONSTRAINT DF_Students_CreatedDate DEFAULT (SYSUTCDATETIME()),
    CreatedBy            NVARCHAR(50)   NULL,
    ModifiedDate         DATETIME2(3)   NULL,
    ModifiedBy           NVARCHAR(50)   NULL,
    IsActive             BIT            NOT NULL CONSTRAINT DF_Students_IsActive DEFAULT (1),
    CONSTRAINT PK_Students PRIMARY KEY CLUSTERED (StudentId),
    CONSTRAINT UQ_Students_AdmissionNumber UNIQUE (AdmissionNumber),
    CONSTRAINT CK_Students_MonthlyFee CHECK (MonthlyFee >= 0),
    CONSTRAINT CK_Students_Status CHECK (Status IN (N'Active', N'Inactive', N'Completed', N'Left')),
    CONSTRAINT CK_Students_Email CHECK (Email IS NULL OR Email LIKE N'%_@__%.__%')
);
GO

CREATE TABLE dbo.Subjects
(
    SubjectId    INT            IDENTITY(1,1) NOT NULL,
    SubjectCode  NVARCHAR(20)   NOT NULL,
    SubjectName  NVARCHAR(100)  NOT NULL,
    ClassName    NVARCHAR(30)   NULL,
    Board        NVARCHAR(20)   NOT NULL CONSTRAINT DF_Subjects_Board DEFAULT (N'CBSE'),
    Description  NVARCHAR(500)  NULL,
    Fee          DECIMAL(12,2)  NOT NULL CONSTRAINT DF_Subjects_Fee DEFAULT (0),
    IsActive     BIT            NOT NULL CONSTRAINT DF_Subjects_IsActive DEFAULT (1),
    CreatedDate  DATETIME2(3)   NOT NULL CONSTRAINT DF_Subjects_CreatedDate DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_Subjects PRIMARY KEY CLUSTERED (SubjectId),
    CONSTRAINT UQ_Subjects_SubjectCode UNIQUE (SubjectCode),
    CONSTRAINT CK_Subjects_Fee CHECK (Fee >= 0)
);
GO

CREATE TABLE dbo.StudentSubjects
(
    StudentSubjectId INT           IDENTITY(1,1) NOT NULL,
    StudentId        INT           NOT NULL,
    SubjectId        INT           NOT NULL,
    AcademicYear     NVARCHAR(20)  NULL,
    Fee              DECIMAL(12,2) NULL,
    StartDate        DATE          NULL,
    EndDate          DATE          NULL,
    IsActive         BIT           NOT NULL CONSTRAINT DF_StudentSubjects_IsActive DEFAULT (1),
    CONSTRAINT PK_StudentSubjects PRIMARY KEY CLUSTERED (StudentSubjectId),
    CONSTRAINT FK_StudentSubjects_Students FOREIGN KEY (StudentId) REFERENCES dbo.Students (StudentId) ON DELETE CASCADE,
    CONSTRAINT FK_StudentSubjects_Subjects FOREIGN KEY (SubjectId) REFERENCES dbo.Subjects (SubjectId) ON DELETE CASCADE,
    CONSTRAINT UQ_StudentSubjects_Mapping UNIQUE (StudentId, SubjectId, AcademicYear),
    CONSTRAINT CK_StudentSubjects_Fee CHECK (Fee IS NULL OR Fee >= 0)
);
GO

CREATE TABLE dbo.Syllabus
(
    SyllabusId    INT            IDENTITY(1,1) NOT NULL,
    ClassName     NVARCHAR(30)   NOT NULL,
    SubjectId     INT            NOT NULL,
    Board         NVARCHAR(20)   NOT NULL CONSTRAINT DF_Syllabus_Board DEFAULT (N'CBSE'),
    AcademicYear  NVARCHAR(20)   NOT NULL,
    Description   NVARCHAR(500)  NULL,
    CreatedDate   DATETIME2(3)   NOT NULL CONSTRAINT DF_Syllabus_CreatedDate DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_Syllabus PRIMARY KEY CLUSTERED (SyllabusId),
    CONSTRAINT FK_Syllabus_Subjects FOREIGN KEY (SubjectId) REFERENCES dbo.Subjects (SubjectId) ON DELETE CASCADE,
    CONSTRAINT UQ_Syllabus_Class_Subject_Year UNIQUE (SubjectId, ClassName, AcademicYear)
);
GO

CREATE TABLE dbo.SyllabusChapters
(
    ChapterId      INT            IDENTITY(1,1) NOT NULL,
    SyllabusId     INT            NOT NULL,
    ChapterNumber  INT            NOT NULL,
    ChapterName    NVARCHAR(200)  NOT NULL,
    DisplayOrder   INT            NOT NULL CONSTRAINT DF_SyllabusChapters_DisplayOrder DEFAULT (0),
    CONSTRAINT PK_SyllabusChapters PRIMARY KEY CLUSTERED (ChapterId),
    CONSTRAINT FK_SyllabusChapters_Syllabus FOREIGN KEY (SyllabusId) REFERENCES dbo.Syllabus (SyllabusId) ON DELETE CASCADE,
    CONSTRAINT UQ_SyllabusChapters_Number UNIQUE (SyllabusId, ChapterNumber)
);
GO

CREATE TABLE dbo.SyllabusTopics
(
    TopicId      INT            IDENTITY(1,1) NOT NULL,
    ChapterId    INT            NOT NULL,
    TopicName    NVARCHAR(200)  NOT NULL,
    Description  NVARCHAR(500)  NULL,
    DisplayOrder INT            NOT NULL CONSTRAINT DF_SyllabusTopics_DisplayOrder DEFAULT (0),
    CONSTRAINT PK_SyllabusTopics PRIMARY KEY CLUSTERED (TopicId),
    CONSTRAINT FK_SyllabusTopics_Chapters FOREIGN KEY (ChapterId) REFERENCES dbo.SyllabusChapters (ChapterId) ON DELETE CASCADE
);
GO

CREATE TABLE dbo.StudentTopicProgress
(
    ProgressId   INT            IDENTITY(1,1) NOT NULL,
    StudentId    INT            NOT NULL,
    TopicId      INT            NOT NULL,
    Status       NVARCHAR(20)   NOT NULL CONSTRAINT DF_StudentTopicProgress_Status DEFAULT (N'NotStarted'),
    Remarks      NVARCHAR(500)  NULL,
    UpdatedDate  DATETIME2(3)   NOT NULL CONSTRAINT DF_StudentTopicProgress_UpdatedDate DEFAULT (SYSUTCDATETIME()),
    UpdatedBy    NVARCHAR(50)   NULL,
    CONSTRAINT PK_StudentTopicProgress PRIMARY KEY CLUSTERED (ProgressId),
    CONSTRAINT FK_StudentTopicProgress_Students FOREIGN KEY (StudentId) REFERENCES dbo.Students (StudentId) ON DELETE CASCADE,
    CONSTRAINT FK_StudentTopicProgress_Topics FOREIGN KEY (TopicId) REFERENCES dbo.SyllabusTopics (TopicId) ON DELETE CASCADE,
    CONSTRAINT UQ_StudentTopicProgress_Student_Topic UNIQUE (StudentId, TopicId),
    CONSTRAINT CK_StudentTopicProgress_Status CHECK (Status IN (N'NotStarted', N'InProgress', N'Completed', N'Revision'))
);
GO

CREATE TABLE dbo.StudentFees
(
    StudentFeeId  INT            IDENTITY(1,1) NOT NULL,
    StudentId     INT            NOT NULL,
    FeeMonth      INT            NOT NULL,
    FeeYear       INT            NOT NULL,
    ExpectedFee   DECIMAL(12,2)  NOT NULL CONSTRAINT DF_StudentFees_ExpectedFee DEFAULT (0),
    PaidAmount    DECIMAL(12,2)  NOT NULL CONSTRAINT DF_StudentFees_PaidAmount DEFAULT (0),
    PaymentStatus NVARCHAR(20)   NOT NULL CONSTRAINT DF_StudentFees_PaymentStatus DEFAULT (N'Pending'),
    CreatedDate   DATETIME2(3)   NOT NULL CONSTRAINT DF_StudentFees_CreatedDate DEFAULT (SYSUTCDATETIME()),
    ModifiedDate  DATETIME2(3)   NULL,
    CONSTRAINT PK_StudentFees PRIMARY KEY CLUSTERED (StudentFeeId),
    CONSTRAINT FK_StudentFees_Students FOREIGN KEY (StudentId) REFERENCES dbo.Students (StudentId) ON DELETE CASCADE,
    CONSTRAINT UQ_StudentFees_Student_Month_Year UNIQUE (StudentId, FeeMonth, FeeYear),
    CONSTRAINT CK_StudentFees_Month CHECK (FeeMonth BETWEEN 1 AND 12),
    CONSTRAINT CK_StudentFees_Expected CHECK (ExpectedFee >= 0),
    CONSTRAINT CK_StudentFees_Paid CHECK (PaidAmount >= 0),
    CONSTRAINT CK_StudentFees_Status CHECK (PaymentStatus IN (N'Pending', N'PartiallyPaid', N'Paid'))
);
GO

CREATE TABLE dbo.FeePayments
(
    PaymentId            INT            IDENTITY(1,1) NOT NULL,
    StudentFeeId         INT            NOT NULL,
    StudentId            INT            NOT NULL,
    Amount               DECIMAL(12,2)  NOT NULL,
    PaymentDate          DATE           NOT NULL,
    PaymentMode          NVARCHAR(20)   NOT NULL,
    TransactionReference NVARCHAR(100)  NULL,
    ReceiptNumber        NVARCHAR(30)   NOT NULL,
    Remarks              NVARCHAR(500)  NULL,
    EnteredBy            NVARCHAR(50)   NULL,
    CreatedDate          DATETIME2(3)   NOT NULL CONSTRAINT DF_FeePayments_CreatedDate DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_FeePayments PRIMARY KEY CLUSTERED (PaymentId),
    CONSTRAINT FK_FeePayments_StudentFees FOREIGN KEY (StudentFeeId) REFERENCES dbo.StudentFees (StudentFeeId) ON DELETE CASCADE,
    CONSTRAINT FK_FeePayments_Students FOREIGN KEY (StudentId) REFERENCES dbo.Students (StudentId),
    CONSTRAINT UQ_FeePayments_ReceiptNumber UNIQUE (ReceiptNumber),
    CONSTRAINT CK_FeePayments_Amount CHECK (Amount > 0),
    CONSTRAINT CK_FeePayments_Mode CHECK (PaymentMode IN (N'Cash', N'UPI', N'BankTransfer', N'Cheque', N'Other'))
);
GO

/* =============================================================================
   INDEXES (search + FK performance)
   ============================================================================= */
CREATE INDEX IX_Students_ClassName        ON dbo.Students (ClassName);
CREATE INDEX IX_Students_Status           ON dbo.Students (Status);
CREATE INDEX IX_Students_MobileNumber     ON dbo.Students (MobileNumber);
CREATE INDEX IX_Students_FullName         ON dbo.Students (FullName);
CREATE INDEX IX_StudentSubjects_StudentId ON dbo.StudentSubjects (StudentId);
CREATE INDEX IX_StudentSubjects_SubjectId ON dbo.StudentSubjects (SubjectId);
CREATE INDEX IX_Syllabus_Class_Subject    ON dbo.Syllabus (ClassName, SubjectId);
CREATE INDEX IX_SyllabusChapters_Syllabus ON dbo.SyllabusChapters (SyllabusId, DisplayOrder);
CREATE INDEX IX_SyllabusTopics_Chapter    ON dbo.SyllabusTopics (ChapterId, DisplayOrder);
CREATE INDEX IX_StudentTopicProgress_Student ON dbo.StudentTopicProgress (StudentId);
CREATE INDEX IX_StudentTopicProgress_Topic   ON dbo.StudentTopicProgress (TopicId);
CREATE INDEX IX_StudentFees_Student       ON dbo.StudentFees (StudentId);
CREATE INDEX IX_StudentFees_Month_Year    ON dbo.StudentFees (FeeYear, FeeMonth);
CREATE INDEX IX_StudentFees_Status        ON dbo.StudentFees (PaymentStatus);
CREATE INDEX IX_FeePayments_StudentFee    ON dbo.FeePayments (StudentFeeId);
CREATE INDEX IX_FeePayments_Student       ON dbo.FeePayments (StudentId);
CREATE INDEX IX_FeePayments_Date          ON dbo.FeePayments (PaymentDate);
GO

/* One reminder attempt per student per month. Stores the exact wording that was sent
   (or would have been sent), the delivery result and who triggered it. */
CREATE TABLE dbo.SmsReminders
(
    SmsReminderId     INT            IDENTITY(1,1) NOT NULL,
    StudentId         INT            NOT NULL,
    FeeMonth          INT            NOT NULL,
    FeeYear           INT            NOT NULL,
    StudentFeeId      INT            NULL,
    AmountDue         DECIMAL(12,2)  NOT NULL CONSTRAINT DF_SmsReminders_AmountDue DEFAULT (0),
    MobileNumber      NVARCHAR(20)   NOT NULL CONSTRAINT DF_SmsReminders_Mobile DEFAULT (N''),
    Message           NVARCHAR(500)  NOT NULL CONSTRAINT DF_SmsReminders_Message DEFAULT (N''),
    Channel           NVARCHAR(20)   NOT NULL CONSTRAINT DF_SmsReminders_Channel DEFAULT (N'SMS'),
    Status            NVARCHAR(20)   NOT NULL CONSTRAINT DF_SmsReminders_Status DEFAULT (N'Failed'),
    ProviderMessageId NVARCHAR(100)  NULL,
    ErrorDetail       NVARCHAR(500)  NULL,
    SentAtUtc         DATETIME2(3)   NULL,
    SentBy            NVARCHAR(50)   NULL,
    CreatedUtc        DATETIME2(3)   NOT NULL CONSTRAINT DF_SmsReminders_CreatedUtc DEFAULT (SYSUTCDATETIME()),
    ModifiedUtc       DATETIME2(3)   NOT NULL CONSTRAINT DF_SmsReminders_ModifiedUtc DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_SmsReminders PRIMARY KEY CLUSTERED (SmsReminderId),
    CONSTRAINT FK_SmsReminders_Students FOREIGN KEY (StudentId) REFERENCES dbo.Students (StudentId) ON DELETE CASCADE,
    -- NO ACTION rather than SET NULL: Students already cascades into StudentFees,
    -- so SET NULL would be a second (rejected) cascade path.
    CONSTRAINT FK_SmsReminders_StudentFees FOREIGN KEY (StudentFeeId) REFERENCES dbo.StudentFees (StudentFeeId) ON DELETE NO ACTION,
    CONSTRAINT UQ_SmsReminders_Student_Period UNIQUE (StudentId, FeeYear, FeeMonth),
    CONSTRAINT CK_SmsReminders_Month CHECK (FeeMonth BETWEEN 1 AND 12),
    CONSTRAINT CK_SmsReminders_Status CHECK (Status IN (N'Sent', N'Failed', N'FeesNotGenerated', N'NoDues', N'NotConfigured'))
);
GO

CREATE INDEX IX_SmsReminders_Student ON dbo.SmsReminders (StudentId);
CREATE INDEX IX_SmsReminders_Period  ON dbo.SmsReminders (FeeYear, FeeMonth);
GO

/* =============================================================================
   STORED PROCEDURES
   ============================================================================= */

IF OBJECT_ID(N'dbo.usp_RecalculateFeeStatus', N'P') IS NOT NULL DROP PROCEDURE dbo.usp_RecalculateFeeStatus;
GO
/* Recomputes PaidAmount (sum of payments) and PaymentStatus for one fee row. */
CREATE PROCEDURE dbo.usp_RecalculateFeeStatus
    @StudentFeeId INT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Expected DECIMAL(12,2), @Paid DECIMAL(12,2), @Status NVARCHAR(20);

    SELECT @Expected = ExpectedFee FROM dbo.StudentFees WHERE StudentFeeId = @StudentFeeId;
    SELECT @Paid = ISNULL(SUM(Amount), 0) FROM dbo.FeePayments WHERE StudentFeeId = @StudentFeeId;

    SET @Status = CASE
                    WHEN @Paid <= 0 THEN N'Pending'
                    WHEN @Paid >= @Expected THEN N'Paid'
                    ELSE N'PartiallyPaid'
                  END;

    UPDATE dbo.StudentFees
       SET PaidAmount = @Paid, PaymentStatus = @Status, ModifiedDate = SYSUTCDATETIME()
     WHERE StudentFeeId = @StudentFeeId;
END
GO

IF OBJECT_ID(N'dbo.usp_RecordFeePayment', N'P') IS NOT NULL DROP PROCEDURE dbo.usp_RecordFeePayment;
GO
/* Transactional payment entry. Rejects over-payment unless @AllowAdvance = 1.
   Generates a receipt number and returns it. */
CREATE PROCEDURE dbo.usp_RecordFeePayment
    @StudentFeeId         INT,
    @Amount               DECIMAL(12,2),
    @PaymentDate          DATE,
    @PaymentMode          NVARCHAR(20),
    @TransactionReference NVARCHAR(100) = NULL,
    @Remarks              NVARCHAR(500) = NULL,
    @EnteredBy            NVARCHAR(50)  = NULL,
    @AllowAdvance         BIT           = 0,
    @ReceiptNumber        NVARCHAR(30)  OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @Amount IS NULL OR @Amount <= 0
        THROW 50001, N'Payment amount must be greater than zero.', 1;

    DECLARE @StudentId INT, @Expected DECIMAL(12,2), @Paid DECIMAL(12,2), @Balance DECIMAL(12,2);

    SELECT @StudentId = StudentId, @Expected = ExpectedFee, @Paid = PaidAmount
      FROM dbo.StudentFees WHERE StudentFeeId = @StudentFeeId;

    IF @StudentId IS NULL
        THROW 50002, N'Fee record not found.', 1;

    SET @Balance = @Expected - @Paid;
    IF @AllowAdvance = 0 AND @Amount > @Balance
        THROW 50003, N'Payment exceeds outstanding balance. Enable advance payment to allow this.', 1;

    BEGIN TRY
        BEGIN TRANSACTION;

        SET @ReceiptNumber = N'RCP-' + FORMAT(@PaymentDate, N'yyyyMMdd') + N'-' +
                             RIGHT(N'000000' + CAST(NEXT VALUE FOR dbo.seq_ReceiptNumber AS NVARCHAR(6)), 6);

        INSERT INTO dbo.FeePayments
            (StudentFeeId, StudentId, Amount, PaymentDate, PaymentMode, TransactionReference, ReceiptNumber, Remarks, EnteredBy)
        VALUES
            (@StudentFeeId, @StudentId, @Amount, @PaymentDate, @PaymentMode, @TransactionReference, @ReceiptNumber, @Remarks, @EnteredBy);

        EXEC dbo.usp_RecalculateFeeStatus @StudentFeeId;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO

IF OBJECT_ID(N'dbo.usp_Dashboard_StudentStats', N'P') IS NOT NULL DROP PROCEDURE dbo.usp_Dashboard_StudentStats;
GO
CREATE PROCEDURE dbo.usp_Dashboard_StudentStats
    @NewAdmissionWithinDays INT = 30
AS
BEGIN
    SET NOCOUNT ON;
    SELECT
        TotalStudents   = COUNT(*) ,
        ActiveStudents  = SUM(CASE WHEN Status = N'Active'   THEN 1 ELSE 0 END),
        InactiveStudents= SUM(CASE WHEN Status = N'Inactive' THEN 1 ELSE 0 END),
        NewAdmissions   = SUM(CASE WHEN AdmissionDate >= DATEADD(DAY, -@NewAdmissionWithinDays, CAST(SYSUTCDATETIME() AS DATE)) THEN 1 ELSE 0 END)
    FROM dbo.Students
    WHERE IsActive = 1;
END
GO

IF OBJECT_ID(N'dbo.usp_Dashboard_FeeStats', N'P') IS NOT NULL DROP PROCEDURE dbo.usp_Dashboard_FeeStats;
GO
CREATE PROCEDURE dbo.usp_Dashboard_FeeStats
    @Month INT,
    @Year  INT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Expected DECIMAL(14,2) = ISNULL((SELECT SUM(ExpectedFee) FROM dbo.StudentFees WHERE FeeMonth = @Month AND FeeYear = @Year), 0);
    DECLARE @Paid     DECIMAL(14,2) = ISNULL((SELECT SUM(PaidAmount)  FROM dbo.StudentFees WHERE FeeMonth = @Month AND FeeYear = @Year), 0);
    DECLARE @Outstanding DECIMAL(14,2) = ISNULL((SELECT SUM(ExpectedFee - PaidAmount) FROM dbo.StudentFees WHERE ExpectedFee - PaidAmount > 0), 0);

    SELECT CurrentMonthExpected = @Expected,
           CurrentMonthPaid     = @Paid,
           CurrentMonthPending  = @Expected - @Paid,
           TotalOutstanding     = @Outstanding;
END
GO

IF OBJECT_ID(N'dbo.usp_Dashboard_SyllabusStats', N'P') IS NOT NULL DROP PROCEDURE dbo.usp_Dashboard_SyllabusStats;
GO
CREATE PROCEDURE dbo.usp_Dashboard_SyllabusStats
AS
BEGIN
    SET NOCOUNT ON;
    SELECT
        TotalSubjects     = (SELECT COUNT(*) FROM dbo.Subjects WHERE IsActive = 1),
        CompletedTopics   = (SELECT COUNT(*) FROM dbo.StudentTopicProgress WHERE Status = N'Completed'),
        TopicsInProgress  = (SELECT COUNT(*) FROM dbo.StudentTopicProgress WHERE Status = N'InProgress'),
        TopicsPending     = (SELECT COUNT(*) FROM dbo.StudentTopicProgress WHERE Status = N'NotStarted');
END
GO

IF OBJECT_ID(N'dbo.usp_PendingFees', N'P') IS NOT NULL DROP PROCEDURE dbo.usp_PendingFees;
GO
CREATE PROCEDURE dbo.usp_PendingFees
AS
BEGIN
    SET NOCOUNT ON;
    SELECT
        s.StudentId,
        s.FullName,
        s.ClassName,
        s.MobileNumber,
        f.FeeMonth,
        f.FeeYear,
        f.ExpectedFee,
        f.PaidAmount,
        Outstanding = f.ExpectedFee - f.PaidAmount,
        DaysPending = DATEDIFF(DAY, DATEFROMPARTS(f.FeeYear, f.FeeMonth, 1), CAST(SYSUTCDATETIME() AS DATE))
    FROM dbo.StudentFees f
    INNER JOIN dbo.Students s ON s.StudentId = f.StudentId
    WHERE s.IsActive = 1 AND f.ExpectedFee - f.PaidAmount > 0
    ORDER BY DaysPending DESC, s.FullName;
END
GO

IF OBJECT_ID(N'dbo.usp_StudentFeeHistory', N'P') IS NOT NULL DROP PROCEDURE dbo.usp_StudentFeeHistory;
GO
CREATE PROCEDURE dbo.usp_StudentFeeHistory
    @StudentId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT
        f.StudentFeeId, f.FeeMonth, f.FeeYear, f.ExpectedFee, f.PaidAmount,
        Balance = f.ExpectedFee - f.PaidAmount, f.PaymentStatus
    FROM dbo.StudentFees f
    WHERE f.StudentId = @StudentId
    ORDER BY f.FeeYear DESC, f.FeeMonth DESC;
END
GO

/* =============================================================================
   SEQUENCE (receipt numbering)
   ============================================================================= */
IF NOT EXISTS (SELECT 1 FROM sys.sequences WHERE name = N'seq_ReceiptNumber')
    CREATE SEQUENCE dbo.seq_ReceiptNumber AS INT START WITH 1 INCREMENT BY 1;
GO

/* =============================================================================
   SEED DATA
   ============================================================================= */

SET IDENTITY_INSERT dbo.Users ON;
INSERT INTO dbo.Users (UserId, Username, PasswordHash, FullName, Role, IsActive)
VALUES (1, N'admin', N'100000.HqVxwsCCdjKM4dzm9mnmzQ==.oOmxF7KHTbKXCnCIW0m5ag9lIL3ZfhbzqZR6aYIlmrk=', N'System Administrator', N'Admin', 1);
SET IDENTITY_INSERT dbo.Users OFF;
GO

SET IDENTITY_INSERT dbo.AcademicYears ON;
INSERT INTO dbo.AcademicYears (AcademicYearId, YearName, StartDate, EndDate, IsActive)
VALUES (1, N'2026-27', N'2026-04-01', N'2027-03-31', 1);
SET IDENTITY_INSERT dbo.AcademicYears OFF;
GO

SET IDENTITY_INSERT dbo.Subjects ON;
INSERT INTO dbo.Subjects (SubjectId, SubjectCode, SubjectName, ClassName, Description, IsActive) VALUES
 (1, N'MATH', N'Mathematics',    NULL, N'Mathematics for all classes', 1),
 (2, N'SCI',  N'Science',        NULL, N'General Science',             1),
 (3, N'ENG',  N'English',        NULL, N'English language & literature',1),
 (4, N'SOC',  N'Social Science', NULL, N'History, Civics, Geography',  1),
 (5, N'HIN',  N'Hindi',          NULL, N'Hindi language',              1),
 (6, N'MAR',  N'Marathi',        NULL, N'Marathi language',            1),
 (7, N'COMP', N'Computer',       NULL, N'Computer science',            1);
SET IDENTITY_INSERT dbo.Subjects OFF;
GO

SET IDENTITY_INSERT dbo.Students ON;
INSERT INTO dbo.Students
 (StudentId, AdmissionNumber, FullName, DateOfBirth, Gender, GuardianName, MobileNumber, AlternateMobileNumber, Email, Address, SchoolName, ClassName, AcademicYear, AdmissionDate, MonthlyFee, Status, CreatedBy, IsActive) VALUES
 (1, N'ADM-2026-001', N'Rahul Sharma',  N'2012-05-14', N'Male',   N'Suresh Sharma', N'9820012345', NULL, N'rahul@example.com',  N'12 MG Road, Pune',   N'St. Marys School',  N'8', N'2026-27', N'2026-04-05', 3000, N'Active', N'admin', 1),
 (2, N'ADM-2026-002', N'Priya Desai',   N'2012-09-02', N'Female', N'Nilesh Desai',  N'9820054321', NULL, N'priya@example.com',  N'45 FC Road, Pune',   N'Vidya Bhavan',      N'8', N'2026-27', N'2026-04-06', 3000, N'Active', N'admin', 1),
 (3, N'ADM-2026-003', N'Amit Patil',    N'2011-01-22', N'Male',   N'Rakesh Patil',  N'9820098765', NULL, N'amit@example.com',   N'78 JM Road, Pune',   N'City High School',  N'9', N'2026-27', N'2026-04-07', 3500, N'Active', N'admin', 1);
SET IDENTITY_INSERT dbo.Students OFF;
GO

SET IDENTITY_INSERT dbo.StudentSubjects ON;
INSERT INTO dbo.StudentSubjects (StudentSubjectId, StudentId, SubjectId, AcademicYear, StartDate, IsActive) VALUES
 (1, 1, 1, N'2026-27', N'2026-04-05', 1),
 (2, 1, 2, N'2026-27', N'2026-04-05', 1),
 (3, 1, 3, N'2026-27', N'2026-04-05', 1),
 (4, 1, 4, N'2026-27', N'2026-04-05', 1),
 (5, 2, 1, N'2026-27', N'2026-04-06', 1),
 (6, 2, 2, N'2026-27', N'2026-04-06', 1),
 (7, 3, 1, N'2026-27', N'2026-04-07', 1),
 (8, 3, 3, N'2026-27', N'2026-04-07', 1);
SET IDENTITY_INSERT dbo.StudentSubjects OFF;
GO

/* Syllabi for the subjects students are assigned to */
SET IDENTITY_INSERT dbo.Syllabus ON;
INSERT INTO dbo.Syllabus (SyllabusId, ClassName, SubjectId, AcademicYear, Description) VALUES
 (1, N'8', 1, N'2026-27', N'Class 8 Mathematics syllabus'),
 (2, N'8', 2, N'2026-27', N'Class 8 Science syllabus'),
 (3, N'8', 3, N'2026-27', N'Class 8 English syllabus'),
 (4, N'8', 4, N'2026-27', N'Class 8 Social Science syllabus'),
 (5, N'9', 1, N'2026-27', N'Class 9 Mathematics syllabus'),
 (6, N'9', 3, N'2026-27', N'Class 9 English syllabus');
SET IDENTITY_INSERT dbo.Syllabus OFF;
GO

SET IDENTITY_INSERT dbo.SyllabusChapters ON;
INSERT INTO dbo.SyllabusChapters (ChapterId, SyllabusId, ChapterNumber, ChapterName, DisplayOrder) VALUES
 (1,  1, 1, N'Rational Numbers',                1),
 (2,  1, 2, N'Linear Equations in One Variable',2),
 (3,  1, 3, N'Understanding Quadrilaterals',    3),
 (4,  1, 4, N'Data Handling',                   4),
 (5,  2, 1, N'Crop Production and Management',  1),
 (6,  2, 2, N'Microorganisms: Friend and Foe',  2),
 (7,  2, 3, N'Cell Structure and Functions',    3),
 (8,  2, 4, N'Force and Pressure',              4),
 (9,  2, 5, N'Light',                           5),
 (10, 3, 1, N'The Best Christmas Present in the World', 1),
 (11, 3, 2, N'The Ant and the Cricket (Poem)',  2),
 (12, 3, 3, N'Grammar: Tenses',                 3),
 (13, 3, 4, N'Writing Skills',                  4),
 (14, 4, 1, N'From Trade to Territory',         1),
 (15, 4, 2, N'Resources and Development',       2),
 (16, 4, 3, N'The Indian Constitution',         3),
 (17, 5, 1, N'Number Systems',                  1),
 (18, 5, 2, N'Polynomials',                     2),
 (19, 5, 3, N'Coordinate Geometry',             3),
 (20, 5, 4, N'Linear Equations in Two Variables', 4),
 (21, 6, 1, N'The Fun They Had',                1),
 (22, 6, 2, N'The Road Not Taken (Poem)',       2),
 (23, 6, 3, N'Grammar and Writing',             3);
SET IDENTITY_INSERT dbo.SyllabusChapters OFF;
GO

SET IDENTITY_INSERT dbo.SyllabusTopics ON;
INSERT INTO dbo.SyllabusTopics (TopicId, ChapterId, TopicName, DisplayOrder) VALUES
 (1,  1,  N'Properties of rational numbers', 1),
 (2,  1,  N'Operations on rational numbers', 2),
 (3,  2,  N'Solving linear equations',       1),
 (4,  2,  N'Word problems on equations',     2),
 (5,  3,  N'Quadrilaterals and properties',  1),
 (6,  3,  N'Sum of exterior angles',         2),
 (7,  4,  N'Bar graphs and pie charts',      1),
 (8,  4,  N'Probability basics',             2),
 (9,  5,  N'Agricultural practices',         1),
 (10, 5,  N'Irrigation and harvesting',      2),
 (11, 6,  N'Useful microorganisms',          1),
 (12, 6,  N'Harmful microorganisms and diseases', 2),
 (13, 7,  N'The cell and its parts',         1),
 (14, 7,  N'Plant and animal cells',         2),
 (15, 8,  N'Force and its effects',          1),
 (16, 8,  N'Pressure in liquids and gases',  2),
 (17, 9,  N'Reflection and the laws of reflection', 1),
 (18, 9,  N'The human eye',                  2),
 (19, 10, N'Reading and comprehension',      1),
 (20, 10, N'Character sketch',               2),
 (21, 11, N'Recitation and explanation',     1),
 (22, 11, N'Theme and moral',                2),
 (23, 12, N'Present and past tense',         1),
 (24, 12, N'Future tense',                   2),
 (25, 13, N'Letter writing',                 1),
 (26, 13, N'Paragraph writing',              2),
 (27, 14, N'Advent of the British',          1),
 (28, 14, N'Battle of Plassey and expansion',1),
 (29, 15, N'Types of resources',             1),
 (30, 15, N'Conservation of resources',      2),
 (31, 16, N'Key features of the Constitution',1),
 (32, 16, N'Fundamental rights',             2),
 (33, 17, N'Irrational numbers',             1),
 (34, 17, N'Real numbers and decimal expansions', 2),
 (35, 18, N'Zeroes of a polynomial',         1),
 (36, 18, N'Remainder theorem',              2),
 (37, 19, N'The Cartesian plane',            1),
 (38, 19, N'Plotting points and graphs',     2),
 (39, 20, N'Solutions of linear equations',  1),
 (40, 20, N'Graph of a linear equation',     2),
 (41, 21, N'Reading and discussion',         1),
 (42, 21, N'Question answers',               2),
 (43, 22, N'Recitation',                     1),
 (44, 22, N'Theme discussion',               2),
 (45, 23, N'Subject-verb concord',           1),
 (46, 23, N'Descriptive paragraph',          2);
SET IDENTITY_INSERT dbo.SyllabusTopics OFF;
GO

/* Progress rows: a realistic mix of Completed / InProgress / Revision / NotStarted
   across all three active students (Rahul-8, Priya-8, Amit-9). Topics with no row
   default to NotStarted, so only touched topics are listed. */
SET IDENTITY_INSERT dbo.StudentTopicProgress ON;
INSERT INTO dbo.StudentTopicProgress (ProgressId, StudentId, TopicId, Status, UpdatedBy) VALUES
 (1,  1,  1, N'Completed',  N'admin'),
 (2,  1,  2, N'Completed',  N'admin'),
 (3,  1,  3, N'Completed',  N'admin'),
 (4,  1,  4, N'Completed',  N'admin'),
 (5,  1,  5, N'InProgress', N'admin'),
 (6,  1,  6, N'NotStarted', N'admin'),
 (7,  1,  7, N'NotStarted', N'admin'),
 (8,  1,  8, N'NotStarted', N'admin'),
 (9,  1,  9, N'Completed',  N'admin'),
 (10, 1, 10, N'Completed',  N'admin'),
 (11, 1, 11, N'Completed',  N'admin'),
 (12, 1, 12, N'Completed',  N'admin'),
 (13, 1, 13, N'InProgress', N'admin'),
 (14, 1, 14, N'NotStarted', N'admin'),
 (15, 1, 19, N'Completed',  N'admin'),
 (16, 1, 20, N'Completed',  N'admin'),
 (17, 1, 21, N'Completed',  N'admin'),
 (18, 1, 22, N'InProgress', N'admin'),
 (19, 2,  1, N'Completed',  N'admin'),
 (20, 2,  2, N'Completed',  N'admin'),
 (21, 2,  3, N'Completed',  N'admin'),
 (22, 2,  4, N'InProgress', N'admin'),
 (23, 2,  9, N'Completed',  N'admin'),
 (24, 2, 10, N'Completed',  N'admin'),
 (25, 2, 11, N'InProgress', N'admin'),
 (26, 3, 33, N'Completed',  N'admin'),
 (27, 3, 34, N'Completed',  N'admin'),
 (28, 3, 35, N'Completed',  N'admin'),
 (29, 3, 36, N'InProgress', N'admin'),
 (30, 3, 41, N'Completed',  N'admin'),
 (31, 3, 42, N'Completed',  N'admin'),
 (32, 3, 43, N'Completed',  N'admin'),
 (33, 3, 44, N'Revision',   N'admin'),
 (34, 3, 45, N'InProgress', N'admin'),
 (35, 3, 46, N'NotStarted', N'admin');
SET IDENTITY_INSERT dbo.StudentTopicProgress OFF;
GO

/* Monthly fee records (April=4, May=5, June=6 of 2026) */
SET IDENTITY_INSERT dbo.StudentFees ON;
INSERT INTO dbo.StudentFees (StudentFeeId, StudentId, FeeMonth, FeeYear, ExpectedFee, PaidAmount, PaymentStatus) VALUES
 (1, 1, 4, 2026, 3000, 3000, N'Paid'),
 (2, 1, 5, 2026, 3000, 2000, N'PartiallyPaid'),
 (3, 1, 6, 2026, 3000, 0,    N'Pending'),
 (4, 2, 4, 2026, 3000, 3000, N'Paid'),
 (5, 2, 5, 2026, 3000, 0,    N'Pending'),
 (6, 3, 4, 2026, 3500, 3500, N'Paid');
SET IDENTITY_INSERT dbo.StudentFees OFF;
GO

SET IDENTITY_INSERT dbo.FeePayments ON;
INSERT INTO dbo.FeePayments (PaymentId, StudentFeeId, StudentId, Amount, PaymentDate, PaymentMode, TransactionReference, ReceiptNumber, Remarks, EnteredBy) VALUES
 (1, 1, 1, 3000, N'2026-04-10', N'UPI',   N'UPI-88213', N'RCP-20260410-000001', N'April fee', N'admin'),
 (2, 2, 1, 2000, N'2026-05-12', N'Cash',  NULL,        N'RCP-20260512-000002', N'Part payment', N'admin'),
 (3, 4, 2, 3000, N'2026-04-11', N'Cash',  NULL,        N'RCP-20260411-000003', N'April fee', N'admin'),
 (4, 6, 3, 3500, N'2026-04-15', N'BankTransfer', N'NEFT-55120', N'RCP-20260415-000004', N'April fee', N'admin');
SET IDENTITY_INSERT dbo.FeePayments OFF;
GO

PRINT N'TuitionManagementDB created and seeded successfully.';
PRINT N'Login with Username: admin  Password: Admin@123';
GO
