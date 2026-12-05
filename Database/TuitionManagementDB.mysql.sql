/* =============================================================================
   TuitionManagementDB.mysql.sql
   Complete MySQL schema for the Tuition Management System.

   Converted from the SQL Server script (TuitionManagementDB.sql).
   Run this against a MySQL 8.0.13+ / MariaDB 10.6+ instance:

       mysql -u root -p < Database/TuitionManagementDB.mysql.sql

   It is idempotent-safe for a fresh database: it creates the schema if missing,
   then all tables, constraints, indexes, stored procedures and seed data.

   The EF Core model in the application mirrors this schema exactly. You may
   either (a) run this script, or (b) let EF Core migrations create the schema
   (see README). Do NOT do both against the same database.

   Notes on the conversion:
     * NVARCHAR(n)        -> VARCHAR(n) with utf8mb4 (full Unicode incl. emoji).
     * BIT                -> TINYINT(1)  (what the EF Core MySQL provider maps bool to).
     * DATETIME2(3)       -> DATETIME(3).
     * SYSUTCDATETIME()   -> UTC_TIMESTAMP(3).
     * IDENTITY(1,1)      -> AUTO_INCREMENT.
     * SQL Server SEQUENCE (dbo.seq_ReceiptNumber) has no MySQL equivalent, so it
       is replaced by the `Sequences` helper table (see usp_RecordFeePayment).
     * THROW              -> SIGNAL SQLSTATE '45000'.
     * Stored procedures use DELIMITER blocks; MySQL has no default parameter
       values, so usp_Dashboard_StudentStats treats NULL as the 30-day default.

   Seed admin credentials:
       Username: admin
       Password: Admin@123
   The PasswordHash below is PBKDF2-HMAC-SHA256, 100000 iterations,
   16-byte salt, 32-byte key, formatted "{iterations}.{saltBase64}.{keyBase64}".
   CHANGE THIS PASSWORD AFTER FIRST LOGIN.
   ============================================================================= */

CREATE DATABASE IF NOT EXISTS `TuitionManagementDB`
    CHARACTER SET utf8mb4
    COLLATE utf8mb4_unicode_ci;

USE `TuitionManagementDB`;

/* -----------------------------------------------------------------------------
   Drop in reverse-dependency order (safe re-run during development)
   -------------------------------------------------------------------------- */
DROP PROCEDURE IF EXISTS `usp_RecalculateFeeStatus`;
DROP PROCEDURE IF EXISTS `usp_RecordFeePayment`;
DROP PROCEDURE IF EXISTS `usp_Dashboard_StudentStats`;
DROP PROCEDURE IF EXISTS `usp_Dashboard_FeeStats`;
DROP PROCEDURE IF EXISTS `usp_Dashboard_SyllabusStats`;
DROP PROCEDURE IF EXISTS `usp_PendingFees`;
DROP PROCEDURE IF EXISTS `usp_StudentFeeHistory`;

DROP TABLE IF EXISTS `SmsReminders`;
DROP TABLE IF EXISTS `FeePayments`;
DROP TABLE IF EXISTS `StudentFees`;
DROP TABLE IF EXISTS `StudentAttendance`;
DROP TABLE IF EXISTS `StudentChapterProgress`;
DROP TABLE IF EXISTS `StudentTopicProgress`;
DROP TABLE IF EXISTS `SyllabusTopics`;
DROP TABLE IF EXISTS `SyllabusChapters`;
DROP TABLE IF EXISTS `Syllabus`;
DROP TABLE IF EXISTS `StudentSubjects`;
DROP TABLE IF EXISTS `Subjects`;
DROP TABLE IF EXISTS `Students`;
DROP TABLE IF EXISTS `AcademicYears`;
DROP TABLE IF EXISTS `Users`;
DROP TABLE IF EXISTS `Sequences`;

/* =============================================================================
   TABLES
   ============================================================================= */

CREATE TABLE `Users`
(
    `UserId`         INT            NOT NULL AUTO_INCREMENT,
    `Username`       VARCHAR(50)    NOT NULL,
    `PasswordHash`   VARCHAR(500)   NOT NULL,
    `FullName`       VARCHAR(150)   NOT NULL,
    `Role`           VARCHAR(30)    NOT NULL DEFAULT 'Admin',
    `IsActive`       TINYINT(1)     NOT NULL DEFAULT 1,
    `CreatedDate`    DATETIME(3)    NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
    `LastLoginDate`  DATETIME(3)    NULL,
    CONSTRAINT `PK_Users` PRIMARY KEY (`UserId`),
    CONSTRAINT `UQ_Users_Username` UNIQUE (`Username`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE `AcademicYears`
(
    `AcademicYearId` INT           NOT NULL AUTO_INCREMENT,
    `YearName`       VARCHAR(20)   NOT NULL,
    `StartDate`      DATE          NOT NULL,
    `EndDate`        DATE          NOT NULL,
    `IsActive`       TINYINT(1)    NOT NULL DEFAULT 1,
    CONSTRAINT `PK_AcademicYears` PRIMARY KEY (`AcademicYearId`),
    CONSTRAINT `UQ_AcademicYears_YearName` UNIQUE (`YearName`),
    CONSTRAINT `CK_AcademicYears_DateRange` CHECK (`EndDate` >= `StartDate`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE `Students`
(
    `StudentId`             INT            NOT NULL AUTO_INCREMENT,
    `AdmissionNumber`       VARCHAR(30)    NOT NULL,
    `FullName`              VARCHAR(150)   NOT NULL,
    `DateOfBirth`           DATE           NULL,
    `Gender`                VARCHAR(10)    NULL,
    `GuardianName`          VARCHAR(150)   NULL,
    `MobileNumber`          VARCHAR(20)    NOT NULL,
    `AlternateMobileNumber` VARCHAR(20)    NULL,
    `Email`                 VARCHAR(150)   NULL,
    `Address`               VARCHAR(500)   NULL,
    `SchoolName`            VARCHAR(150)   NULL,
    `ClassName`             VARCHAR(30)    NOT NULL,
    `AcademicYear`          VARCHAR(20)    NULL,
    `AdmissionDate`         DATE           NOT NULL,
    `MonthlyFee`            DECIMAL(12,2)  NOT NULL DEFAULT 0,
    `Status`                VARCHAR(20)    NOT NULL DEFAULT 'Active',
    `Remarks`               VARCHAR(500)   NULL,
    `CreatedDate`           DATETIME(3)    NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
    `CreatedBy`             VARCHAR(50)    NULL,
    `ModifiedDate`          DATETIME(3)    NULL,
    `ModifiedBy`            VARCHAR(50)    NULL,
    `IsActive`              TINYINT(1)     NOT NULL DEFAULT 1,
    CONSTRAINT `PK_Students` PRIMARY KEY (`StudentId`),
    CONSTRAINT `UQ_Students_AdmissionNumber` UNIQUE (`AdmissionNumber`),
    CONSTRAINT `CK_Students_MonthlyFee` CHECK (`MonthlyFee` >= 0),
    CONSTRAINT `CK_Students_Status` CHECK (`Status` IN ('Active', 'Inactive', 'Completed', 'Left')),
    CONSTRAINT `CK_Students_Email` CHECK (`Email` IS NULL OR `Email` LIKE '%_@__%.__%')
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE `Subjects`
(
    `SubjectId`    INT            NOT NULL AUTO_INCREMENT,
    `SubjectCode`  VARCHAR(20)    NOT NULL,
    `SubjectName`  VARCHAR(100)   NOT NULL,
    `ClassName`    VARCHAR(30)    NULL,
    `Board`        VARCHAR(20)    NOT NULL DEFAULT 'CBSE',
    `Description`  VARCHAR(500)   NULL,
    `Fee`          DECIMAL(12,2)  NOT NULL DEFAULT 0,
    `IsActive`     TINYINT(1)     NOT NULL DEFAULT 1,
    `CreatedDate`  DATETIME(3)    NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
    CONSTRAINT `PK_Subjects` PRIMARY KEY (`SubjectId`),
    CONSTRAINT `UQ_Subjects_SubjectCode` UNIQUE (`SubjectCode`),
    CONSTRAINT `CK_Subjects_Fee` CHECK (`Fee` >= 0)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE `StudentSubjects`
(
    `StudentSubjectId` INT           NOT NULL AUTO_INCREMENT,
    `StudentId`        INT           NOT NULL,
    `SubjectId`        INT           NOT NULL,
    `AcademicYear`     VARCHAR(20)   NULL,
    `Fee`              DECIMAL(12,2) NULL,
    `StartDate`        DATE          NULL,
    `EndDate`          DATE          NULL,
    `IsActive`         TINYINT(1)    NOT NULL DEFAULT 1,
    CONSTRAINT `PK_StudentSubjects` PRIMARY KEY (`StudentSubjectId`),
    CONSTRAINT `FK_StudentSubjects_Students` FOREIGN KEY (`StudentId`) REFERENCES `Students` (`StudentId`) ON DELETE CASCADE,
    CONSTRAINT `FK_StudentSubjects_Subjects` FOREIGN KEY (`SubjectId`) REFERENCES `Subjects` (`SubjectId`) ON DELETE CASCADE,
    CONSTRAINT `UQ_StudentSubjects_Mapping` UNIQUE (`StudentId`, `SubjectId`, `AcademicYear`),
    CONSTRAINT `CK_StudentSubjects_Fee` CHECK (`Fee` IS NULL OR `Fee` >= 0)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE `Syllabus`
(
    `SyllabusId`    INT            NOT NULL AUTO_INCREMENT,
    `ClassName`     VARCHAR(30)    NOT NULL,
    `SubjectId`     INT            NOT NULL,
    `Board`         VARCHAR(20)    NOT NULL DEFAULT 'CBSE',
    `AcademicYear`  VARCHAR(20)    NOT NULL,
    `Description`   VARCHAR(500)   NULL,
    `CreatedDate`   DATETIME(3)    NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
    CONSTRAINT `PK_Syllabus` PRIMARY KEY (`SyllabusId`),
    CONSTRAINT `FK_Syllabus_Subjects` FOREIGN KEY (`SubjectId`) REFERENCES `Subjects` (`SubjectId`) ON DELETE CASCADE,
    CONSTRAINT `UQ_Syllabus_Class_Subject_Year` UNIQUE (`SubjectId`, `ClassName`, `AcademicYear`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE `SyllabusChapters`
(
    `ChapterId`      INT            NOT NULL AUTO_INCREMENT,
    `SyllabusId`     INT            NOT NULL,
    `ChapterNumber`  INT            NOT NULL,
    `ChapterName`    VARCHAR(200)   NOT NULL,
    `DisplayOrder`   INT            NOT NULL DEFAULT 0,
    CONSTRAINT `PK_SyllabusChapters` PRIMARY KEY (`ChapterId`),
    CONSTRAINT `FK_SyllabusChapters_Syllabus` FOREIGN KEY (`SyllabusId`) REFERENCES `Syllabus` (`SyllabusId`) ON DELETE CASCADE,
    CONSTRAINT `UQ_SyllabusChapters_Number` UNIQUE (`SyllabusId`, `ChapterNumber`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE `SyllabusTopics`
(
    `TopicId`      INT            NOT NULL AUTO_INCREMENT,
    `ChapterId`    INT            NOT NULL,
    `TopicName`    VARCHAR(200)   NOT NULL,
    `Description`  VARCHAR(500)   NULL,
    `DisplayOrder` INT            NOT NULL DEFAULT 0,
    CONSTRAINT `PK_SyllabusTopics` PRIMARY KEY (`TopicId`),
    CONSTRAINT `FK_SyllabusTopics_Chapters` FOREIGN KEY (`ChapterId`) REFERENCES `SyllabusChapters` (`ChapterId`) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE `StudentTopicProgress`
(
    `ProgressId`   INT            NOT NULL AUTO_INCREMENT,
    `StudentId`    INT            NOT NULL,
    `TopicId`      INT            NOT NULL,
    `Status`       VARCHAR(20)    NOT NULL DEFAULT 'NotStarted',
    `Remarks`      VARCHAR(500)   NULL,
    `UpdatedDate`  DATETIME(3)    NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
    `UpdatedBy`    VARCHAR(50)    NULL,
    CONSTRAINT `PK_StudentTopicProgress` PRIMARY KEY (`ProgressId`),
    CONSTRAINT `FK_StudentTopicProgress_Students` FOREIGN KEY (`StudentId`) REFERENCES `Students` (`StudentId`) ON DELETE CASCADE,
    CONSTRAINT `FK_StudentTopicProgress_Topics` FOREIGN KEY (`TopicId`) REFERENCES `SyllabusTopics` (`TopicId`) ON DELETE CASCADE,
    CONSTRAINT `UQ_StudentTopicProgress_Student_Topic` UNIQUE (`StudentId`, `TopicId`),
    CONSTRAINT `CK_StudentTopicProgress_Status` CHECK (`Status` IN ('NotStarted', 'InProgress', 'Completed', 'Revision'))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE `StudentChapterProgress`
(
    `ChapterProgressId` INT            NOT NULL AUTO_INCREMENT,
    `StudentId`         INT            NOT NULL,
    `ChapterId`         INT            NOT NULL,
    `Status`            VARCHAR(20)    NOT NULL DEFAULT 'NotStarted',
    `Remarks`           VARCHAR(500)   NULL,
    `UpdatedDate`       DATETIME(3)    NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
    `UpdatedBy`         VARCHAR(50)    NULL,
    CONSTRAINT `PK_StudentChapterProgress` PRIMARY KEY (`ChapterProgressId`),
    CONSTRAINT `FK_StudentChapterProgress_Students` FOREIGN KEY (`StudentId`) REFERENCES `Students` (`StudentId`) ON DELETE CASCADE,
    CONSTRAINT `FK_StudentChapterProgress_Chapters` FOREIGN KEY (`ChapterId`) REFERENCES `SyllabusChapters` (`ChapterId`) ON DELETE CASCADE,
    CONSTRAINT `UQ_StudentChapterProgress_Student_Chapter` UNIQUE (`StudentId`, `ChapterId`),
    CONSTRAINT `CK_StudentChapterProgress_Status` CHECK (`Status` IN ('NotStarted', 'InProgress', 'Completed', 'Revision'))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE `StudentFees`
(
    `StudentFeeId`  INT            NOT NULL AUTO_INCREMENT,
    `StudentId`     INT            NOT NULL,
    `FeeMonth`      INT            NOT NULL,
    `FeeYear`       INT            NOT NULL,
    `ExpectedFee`   DECIMAL(12,2)  NOT NULL DEFAULT 0,
    `PaidAmount`    DECIMAL(12,2)  NOT NULL DEFAULT 0,
    `PaymentStatus` VARCHAR(20)    NOT NULL DEFAULT 'Pending',
    `CreatedDate`   DATETIME(3)    NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
    `ModifiedDate`  DATETIME(3)    NULL,
    CONSTRAINT `PK_StudentFees` PRIMARY KEY (`StudentFeeId`),
    CONSTRAINT `FK_StudentFees_Students` FOREIGN KEY (`StudentId`) REFERENCES `Students` (`StudentId`) ON DELETE CASCADE,
    CONSTRAINT `UQ_StudentFees_Student_Month_Year` UNIQUE (`StudentId`, `FeeMonth`, `FeeYear`),
    CONSTRAINT `CK_StudentFees_Month` CHECK (`FeeMonth` BETWEEN 1 AND 12),
    CONSTRAINT `CK_StudentFees_Expected` CHECK (`ExpectedFee` >= 0),
    CONSTRAINT `CK_StudentFees_Paid` CHECK (`PaidAmount` >= 0),
    CONSTRAINT `CK_StudentFees_Status` CHECK (`PaymentStatus` IN ('Pending', 'PartiallyPaid', 'Paid'))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE `FeePayments`
(
    `PaymentId`            INT            NOT NULL AUTO_INCREMENT,
    `StudentFeeId`         INT            NOT NULL,
    `StudentId`            INT            NOT NULL,
    `Amount`               DECIMAL(12,2)  NOT NULL,
    `PaymentDate`          DATE           NOT NULL,
    `PaymentMode`          VARCHAR(20)    NOT NULL,
    `TransactionReference` VARCHAR(100)   NULL,
    `ReceiptNumber`        VARCHAR(30)    NOT NULL,
    `Remarks`              VARCHAR(500)   NULL,
    `EnteredBy`            VARCHAR(50)    NULL,
    `CreatedDate`          DATETIME(3)    NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
    CONSTRAINT `PK_FeePayments` PRIMARY KEY (`PaymentId`),
    CONSTRAINT `FK_FeePayments_StudentFees` FOREIGN KEY (`StudentFeeId`) REFERENCES `StudentFees` (`StudentFeeId`) ON DELETE CASCADE,
    CONSTRAINT `FK_FeePayments_Students` FOREIGN KEY (`StudentId`) REFERENCES `Students` (`StudentId`),
    CONSTRAINT `UQ_FeePayments_ReceiptNumber` UNIQUE (`ReceiptNumber`),
    CONSTRAINT `CK_FeePayments_Amount` CHECK (`Amount` > 0),
    CONSTRAINT `CK_FeePayments_Mode` CHECK (`PaymentMode` IN ('Cash', 'UPI', 'BankTransfer', 'Cheque', 'Other'))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

/* Replacement for the SQL Server SEQUENCE used for receipt numbering. */
CREATE TABLE `Sequences`
(
    `Name`      VARCHAR(50) NOT NULL,
    `NextValue` BIGINT      NOT NULL DEFAULT 0,
    CONSTRAINT `PK_Sequences` PRIMARY KEY (`Name`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

/* One reminder attempt per student per month. Stores the exact wording that was sent
   (or would have been sent), the channel, the delivery result and who triggered it. */
CREATE TABLE `SmsReminders`
(
    `SmsReminderId`     INT            NOT NULL AUTO_INCREMENT,
    `StudentId`         INT            NOT NULL,
    `FeeMonth`          INT            NOT NULL,
    `FeeYear`           INT            NOT NULL,
    `StudentFeeId`      INT            NULL,
    `AmountDue`         DECIMAL(12,2)  NOT NULL DEFAULT 0,
    `MobileNumber`      VARCHAR(20)    NOT NULL,
    `Message`           VARCHAR(500)   NOT NULL,
    `Channel`           VARCHAR(20)    NOT NULL DEFAULT 'SMS',
    `Status`            VARCHAR(20)    NOT NULL,
    `ProviderMessageId` VARCHAR(100)   NULL,
    `ErrorDetail`       VARCHAR(500)   NULL,
    `SentAtUtc`         DATETIME(6)    NULL,
    `SentBy`            VARCHAR(50)    NULL,
    `CreatedUtc`        DATETIME(6)    NOT NULL DEFAULT (UTC_TIMESTAMP(6)),
    `ModifiedUtc`       DATETIME(6)    NOT NULL DEFAULT (UTC_TIMESTAMP(6)),
    CONSTRAINT `PK_SmsReminders` PRIMARY KEY (`SmsReminderId`),
    CONSTRAINT `FK_SmsReminders_Students` FOREIGN KEY (`StudentId`) REFERENCES `Students` (`StudentId`) ON DELETE CASCADE,
    CONSTRAINT `FK_SmsReminders_StudentFees` FOREIGN KEY (`StudentFeeId`) REFERENCES `StudentFees` (`StudentFeeId`) ON DELETE SET NULL,
    CONSTRAINT `UQ_SmsReminders_Student_Period` UNIQUE (`StudentId`, `FeeYear`, `FeeMonth`),
    CONSTRAINT `CK_SmsReminders_Month` CHECK (`FeeMonth` BETWEEN 1 AND 12),
    CONSTRAINT `CK_SmsReminders_Status` CHECK (`Status` IN ('Sent', 'Failed', 'FeesNotGenerated', 'NoDues', 'NotConfigured'))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

/* Daily attendance register: one row per student per day. Recording attendance has no
   effect on fee generation. "Note" carries the reason for a Leave. */
CREATE TABLE `StudentAttendance`
(
    `AttendanceId`   INT            NOT NULL AUTO_INCREMENT,
    `StudentId`      INT            NOT NULL,
    `AttendanceDate` DATE           NOT NULL,
    `Status`         VARCHAR(20)    NOT NULL DEFAULT 'Present',
    `Note`           VARCHAR(300)   NULL,
    `CreatedDate`    DATETIME(3)    NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
    `ModifiedDate`   DATETIME(3)    NULL,
    `MarkedBy`       VARCHAR(50)    NULL,
    CONSTRAINT `PK_StudentAttendance` PRIMARY KEY (`AttendanceId`),
    CONSTRAINT `FK_StudentAttendance_Students` FOREIGN KEY (`StudentId`) REFERENCES `Students` (`StudentId`) ON DELETE CASCADE,
    CONSTRAINT `UQ_StudentAttendance_Student_Date` UNIQUE (`StudentId`, `AttendanceDate`),
    CONSTRAINT `CK_StudentAttendance_Status` CHECK (`Status` IN ('Present', 'Absent', 'Late', 'Leave'))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

/* =============================================================================
   INDEXES (search + FK performance)
   ============================================================================= */
CREATE INDEX `IX_Students_ClassName`           ON `Students` (`ClassName`);
CREATE INDEX `IX_Students_Status`              ON `Students` (`Status`);
CREATE INDEX `IX_Students_MobileNumber`        ON `Students` (`MobileNumber`);
CREATE INDEX `IX_Students_FullName`            ON `Students` (`FullName`);
CREATE INDEX `IX_StudentSubjects_StudentId`    ON `StudentSubjects` (`StudentId`);
CREATE INDEX `IX_StudentSubjects_SubjectId`    ON `StudentSubjects` (`SubjectId`);
CREATE INDEX `IX_Syllabus_Class_Subject`       ON `Syllabus` (`ClassName`, `SubjectId`);
CREATE INDEX `IX_SyllabusChapters_Syllabus`    ON `SyllabusChapters` (`SyllabusId`, `DisplayOrder`);
CREATE INDEX `IX_SyllabusTopics_Chapter`       ON `SyllabusTopics` (`ChapterId`, `DisplayOrder`);
CREATE INDEX `IX_StudentTopicProgress_Student` ON `StudentTopicProgress` (`StudentId`);
CREATE INDEX `IX_StudentTopicProgress_Topic`   ON `StudentTopicProgress` (`TopicId`);
CREATE INDEX `IX_StudentFees_Student`          ON `StudentFees` (`StudentId`);
CREATE INDEX `IX_StudentFees_Month_Year`       ON `StudentFees` (`FeeYear`, `FeeMonth`);
CREATE INDEX `IX_StudentFees_Status`           ON `StudentFees` (`PaymentStatus`);
CREATE INDEX `IX_FeePayments_StudentFee`       ON `FeePayments` (`StudentFeeId`);
CREATE INDEX `IX_FeePayments_Student`          ON `FeePayments` (`StudentId`);
CREATE INDEX `IX_FeePayments_Date`             ON `FeePayments` (`PaymentDate`);
CREATE INDEX `IX_StudentAttendance_Date`       ON `StudentAttendance` (`AttendanceDate`);

/* =============================================================================
   STORED PROCEDURES
   ============================================================================= */

DELIMITER $$

/* Recomputes PaidAmount (sum of payments) and PaymentStatus for one fee row. */
CREATE PROCEDURE `usp_RecalculateFeeStatus`(IN `pStudentFeeId` INT)
BEGIN
    DECLARE vExpected DECIMAL(12,2);
    DECLARE vPaid     DECIMAL(12,2);
    DECLARE vStatus   VARCHAR(20);

    SELECT `ExpectedFee` INTO vExpected FROM `StudentFees` WHERE `StudentFeeId` = pStudentFeeId;
    SELECT IFNULL(SUM(`Amount`), 0) INTO vPaid FROM `FeePayments` WHERE `StudentFeeId` = pStudentFeeId;

    SET vStatus = CASE
                    WHEN vPaid <= 0 THEN 'Pending'
                    WHEN vPaid >= vExpected THEN 'Paid'
                    ELSE 'PartiallyPaid'
                  END;

    UPDATE `StudentFees`
       SET `PaidAmount` = vPaid, `PaymentStatus` = vStatus, `ModifiedDate` = UTC_TIMESTAMP(3)
     WHERE `StudentFeeId` = pStudentFeeId;
END$$

/* Transactional payment entry. Rejects over-payment unless pAllowAdvance = 1.
   Generates a receipt number (from the Sequences helper table) and returns it. */
CREATE PROCEDURE `usp_RecordFeePayment`(
    IN  `pStudentFeeId`         INT,
    IN  `pAmount`               DECIMAL(12,2),
    IN  `pPaymentDate`          DATE,
    IN  `pPaymentMode`          VARCHAR(20),
    IN  `pTransactionReference` VARCHAR(100),
    IN  `pRemarks`              VARCHAR(500),
    IN  `pEnteredBy`            VARCHAR(50),
    IN  `pAllowAdvance`         TINYINT(1),
    OUT `oReceiptNumber`        VARCHAR(30))
BEGIN
    DECLARE vStudentId INT;
    DECLARE vExpected  DECIMAL(12,2);
    DECLARE vPaid      DECIMAL(12,2);
    DECLARE vBalance   DECIMAL(12,2);
    DECLARE vSeq       BIGINT;

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    IF pAmount IS NULL OR pAmount <= 0 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Payment amount must be greater than zero.';
    END IF;

    SELECT `StudentId`, `ExpectedFee`, `PaidAmount`
      INTO vStudentId, vExpected, vPaid
      FROM `StudentFees` WHERE `StudentFeeId` = pStudentFeeId;

    IF vStudentId IS NULL THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Fee record not found.';
    END IF;

    SET vBalance = vExpected - vPaid;
    IF pAllowAdvance = 0 AND pAmount > vBalance THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Payment exceeds outstanding balance. Enable advance payment to allow this.';
    END IF;

    START TRANSACTION;

    UPDATE `Sequences` SET `NextValue` = LAST_INSERT_ID(`NextValue` + 1) WHERE `Name` = 'ReceiptNumber';
    SET vSeq = LAST_INSERT_ID();
    SET oReceiptNumber = CONCAT('RCP-', DATE_FORMAT(pPaymentDate, '%Y%m%d'), '-', LPAD(vSeq, 6, '0'));

    INSERT INTO `FeePayments`
        (`StudentFeeId`, `StudentId`, `Amount`, `PaymentDate`, `PaymentMode`, `TransactionReference`, `ReceiptNumber`, `Remarks`, `EnteredBy`)
    VALUES
        (pStudentFeeId, vStudentId, pAmount, pPaymentDate, pPaymentMode, pTransactionReference, oReceiptNumber, pRemarks, pEnteredBy);

    CALL `usp_RecalculateFeeStatus`(pStudentFeeId);

    COMMIT;
END$$

CREATE PROCEDURE `usp_Dashboard_StudentStats`(IN `pNewAdmissionWithinDays` INT)
BEGIN
    IF pNewAdmissionWithinDays IS NULL THEN
        SET pNewAdmissionWithinDays = 30;
    END IF;

    SELECT
        COUNT(*)                                                                            AS `TotalStudents`,
        SUM(CASE WHEN `Status` = 'Active'   THEN 1 ELSE 0 END)                               AS `ActiveStudents`,
        SUM(CASE WHEN `Status` = 'Inactive' THEN 1 ELSE 0 END)                               AS `InactiveStudents`,
        SUM(CASE WHEN `AdmissionDate` >= DATE_SUB(DATE(UTC_TIMESTAMP()), INTERVAL pNewAdmissionWithinDays DAY) THEN 1 ELSE 0 END) AS `NewAdmissions`
    FROM `Students`
    WHERE `IsActive` = 1;
END$$

CREATE PROCEDURE `usp_Dashboard_FeeStats`(IN `pMonth` INT, IN `pYear` INT)
BEGIN
    DECLARE vExpected    DECIMAL(14,2);
    DECLARE vPaid        DECIMAL(14,2);
    DECLARE vOutstanding DECIMAL(14,2);

    SELECT IFNULL(SUM(`ExpectedFee`), 0) INTO vExpected FROM `StudentFees` WHERE `FeeMonth` = pMonth AND `FeeYear` = pYear;
    SELECT IFNULL(SUM(`PaidAmount`),  0) INTO vPaid     FROM `StudentFees` WHERE `FeeMonth` = pMonth AND `FeeYear` = pYear;
    SELECT IFNULL(SUM(`ExpectedFee` - `PaidAmount`), 0) INTO vOutstanding FROM `StudentFees` WHERE `ExpectedFee` - `PaidAmount` > 0;

    SELECT vExpected          AS `CurrentMonthExpected`,
           vPaid              AS `CurrentMonthPaid`,
           vExpected - vPaid  AS `CurrentMonthPending`,
           vOutstanding       AS `TotalOutstanding`;
END$$

CREATE PROCEDURE `usp_Dashboard_SyllabusStats`()
BEGIN
    SELECT
        (SELECT COUNT(*) FROM `Subjects` WHERE `IsActive` = 1)                    AS `TotalSubjects`,
        (SELECT COUNT(*) FROM `StudentTopicProgress` WHERE `Status` = 'Completed')  AS `CompletedTopics`,
        (SELECT COUNT(*) FROM `StudentTopicProgress` WHERE `Status` = 'InProgress') AS `TopicsInProgress`,
        (SELECT COUNT(*) FROM `StudentTopicProgress` WHERE `Status` = 'NotStarted') AS `TopicsPending`;
END$$

CREATE PROCEDURE `usp_PendingFees`()
BEGIN
    SELECT
        s.`StudentId`,
        s.`FullName`,
        s.`ClassName`,
        s.`MobileNumber`,
        f.`FeeMonth`,
        f.`FeeYear`,
        f.`ExpectedFee`,
        f.`PaidAmount`,
        f.`ExpectedFee` - f.`PaidAmount` AS `Outstanding`,
        DATEDIFF(DATE(UTC_TIMESTAMP()), STR_TO_DATE(CONCAT(f.`FeeYear`, '-', f.`FeeMonth`, '-01'), '%Y-%m-%d')) AS `DaysPending`
    FROM `StudentFees` f
    INNER JOIN `Students` s ON s.`StudentId` = f.`StudentId`
    WHERE s.`IsActive` = 1 AND f.`ExpectedFee` - f.`PaidAmount` > 0
    ORDER BY `DaysPending` DESC, s.`FullName`;
END$$

CREATE PROCEDURE `usp_StudentFeeHistory`(IN `pStudentId` INT)
BEGIN
    SELECT
        f.`StudentFeeId`, f.`FeeMonth`, f.`FeeYear`, f.`ExpectedFee`, f.`PaidAmount`,
        f.`ExpectedFee` - f.`PaidAmount` AS `Balance`, f.`PaymentStatus`
    FROM `StudentFees` f
    WHERE f.`StudentId` = pStudentId
    ORDER BY f.`FeeYear` DESC, f.`FeeMonth` DESC;
END$$

DELIMITER ;

/* =============================================================================
   SEED DATA
   ============================================================================= */

INSERT INTO `Sequences` (`Name`, `NextValue`) VALUES ('ReceiptNumber', 0);

INSERT INTO `Users` (`UserId`, `Username`, `PasswordHash`, `FullName`, `Role`, `IsActive`)
VALUES (1, 'admin', '100000.HqVxwsCCdjKM4dzm9mnmzQ==.oOmxF7KHTbKXCnCIW0m5ag9lIL3ZfhbzqZR6aYIlmrk=', 'System Administrator', 'Admin', 1);

INSERT INTO `AcademicYears` (`AcademicYearId`, `YearName`, `StartDate`, `EndDate`, `IsActive`)
VALUES (1, '2026-27', '2026-04-01', '2027-03-31', 1);

INSERT INTO `Subjects` (`SubjectId`, `SubjectCode`, `SubjectName`, `ClassName`, `Description`, `IsActive`) VALUES
 (1, 'MATH', 'Mathematics',    NULL, 'Mathematics for all classes',   1),
 (2, 'SCI',  'Science',        NULL, 'General Science',               1),
 (3, 'ENG',  'English',        NULL, 'English language & literature', 1),
 (4, 'SOC',  'Social Science', NULL, 'History, Civics, Geography',    1),
 (5, 'HIN',  'Hindi',          NULL, 'Hindi language',                1),
 (6, 'MAR',  'Marathi',        NULL, 'Marathi language',              1),
 (7, 'COMP', 'Computer',       NULL, 'Computer science',              1);

INSERT INTO `Students`
 (`StudentId`, `AdmissionNumber`, `FullName`, `DateOfBirth`, `Gender`, `GuardianName`, `MobileNumber`, `AlternateMobileNumber`, `Email`, `Address`, `SchoolName`, `ClassName`, `AcademicYear`, `AdmissionDate`, `MonthlyFee`, `Status`, `CreatedBy`, `IsActive`) VALUES
 (1, 'ADM-2026-001', 'Rahul Sharma', '2012-05-14', 'Male',   'Suresh Sharma', '9820012345', NULL, 'rahul@example.com', '12 MG Road, Pune', 'St. Marys School', '8', '2026-27', '2026-04-05', 3000, 'Active', 'admin', 1),
 (2, 'ADM-2026-002', 'Priya Desai',  '2012-09-02', 'Female', 'Nilesh Desai',  '9820054321', NULL, 'priya@example.com', '45 FC Road, Pune', 'Vidya Bhavan',     '8', '2026-27', '2026-04-06', 3000, 'Active', 'admin', 1),
 (3, 'ADM-2026-003', 'Amit Patil',   '2011-01-22', 'Male',   'Rakesh Patil',  '9820098765', NULL, 'amit@example.com',  '78 JM Road, Pune', 'City High School', '9', '2026-27', '2026-04-07', 3500, 'Active', 'admin', 1);

INSERT INTO `StudentSubjects` (`StudentSubjectId`, `StudentId`, `SubjectId`, `AcademicYear`, `StartDate`, `IsActive`) VALUES
 (1, 1, 1, '2026-27', '2026-04-05', 1),
 (2, 1, 2, '2026-27', '2026-04-05', 1),
 (3, 1, 3, '2026-27', '2026-04-05', 1),
 (4, 1, 4, '2026-27', '2026-04-05', 1),
 (5, 2, 1, '2026-27', '2026-04-06', 1),
 (6, 2, 2, '2026-27', '2026-04-06', 1),
 (7, 3, 1, '2026-27', '2026-04-07', 1),
 (8, 3, 3, '2026-27', '2026-04-07', 1);

/* Syllabi for the subjects students are assigned to */
INSERT INTO `Syllabus` (`SyllabusId`, `ClassName`, `SubjectId`, `AcademicYear`, `Description`) VALUES
 (1, '8', 1, '2026-27', 'Class 8 Mathematics syllabus'),
 (2, '8', 2, '2026-27', 'Class 8 Science syllabus'),
 (3, '8', 3, '2026-27', 'Class 8 English syllabus'),
 (4, '8', 4, '2026-27', 'Class 8 Social Science syllabus'),
 (5, '9', 1, '2026-27', 'Class 9 Mathematics syllabus'),
 (6, '9', 3, '2026-27', 'Class 9 English syllabus');

INSERT INTO `SyllabusChapters` (`ChapterId`, `SyllabusId`, `ChapterNumber`, `ChapterName`, `DisplayOrder`) VALUES
 (1,  1, 1, 'Rational Numbers',                        1),
 (2,  1, 2, 'Linear Equations in One Variable',        2),
 (3,  1, 3, 'Understanding Quadrilaterals',            3),
 (4,  1, 4, 'Data Handling',                           4),
 (5,  2, 1, 'Crop Production and Management',          1),
 (6,  2, 2, 'Microorganisms: Friend and Foe',          2),
 (7,  2, 3, 'Cell Structure and Functions',            3),
 (8,  2, 4, 'Force and Pressure',                      4),
 (9,  2, 5, 'Light',                                   5),
 (10, 3, 1, 'The Best Christmas Present in the World', 1),
 (11, 3, 2, 'The Ant and the Cricket (Poem)',          2),
 (12, 3, 3, 'Grammar: Tenses',                         3),
 (13, 3, 4, 'Writing Skills',                          4),
 (14, 4, 1, 'From Trade to Territory',                 1),
 (15, 4, 2, 'Resources and Development',               2),
 (16, 4, 3, 'The Indian Constitution',                 3),
 (17, 5, 1, 'Number Systems',                          1),
 (18, 5, 2, 'Polynomials',                             2),
 (19, 5, 3, 'Coordinate Geometry',                     3),
 (20, 5, 4, 'Linear Equations in Two Variables',       4),
 (21, 6, 1, 'The Fun They Had',                        1),
 (22, 6, 2, 'The Road Not Taken (Poem)',               2),
 (23, 6, 3, 'Grammar and Writing',                     3);

INSERT INTO `SyllabusTopics` (`TopicId`, `ChapterId`, `TopicName`, `DisplayOrder`) VALUES
 (1,  1,  'Properties of rational numbers',            1),
 (2,  1,  'Operations on rational numbers',            2),
 (3,  2,  'Solving linear equations',                  1),
 (4,  2,  'Word problems on equations',                2),
 (5,  3,  'Quadrilaterals and properties',             1),
 (6,  3,  'Sum of exterior angles',                    2),
 (7,  4,  'Bar graphs and pie charts',                 1),
 (8,  4,  'Probability basics',                        2),
 (9,  5,  'Agricultural practices',                    1),
 (10, 5,  'Irrigation and harvesting',                 2),
 (11, 6,  'Useful microorganisms',                     1),
 (12, 6,  'Harmful microorganisms and diseases',       2),
 (13, 7,  'The cell and its parts',                    1),
 (14, 7,  'Plant and animal cells',                    2),
 (15, 8,  'Force and its effects',                     1),
 (16, 8,  'Pressure in liquids and gases',             2),
 (17, 9,  'Reflection and the laws of reflection',     1),
 (18, 9,  'The human eye',                             2),
 (19, 10, 'Reading and comprehension',                 1),
 (20, 10, 'Character sketch',                          2),
 (21, 11, 'Recitation and explanation',                1),
 (22, 11, 'Theme and moral',                           2),
 (23, 12, 'Present and past tense',                    1),
 (24, 12, 'Future tense',                              2),
 (25, 13, 'Letter writing',                            1),
 (26, 13, 'Paragraph writing',                         2),
 (27, 14, 'Advent of the British',                     1),
 (28, 14, 'Battle of Plassey and expansion',           1),
 (29, 15, 'Types of resources',                        1),
 (30, 15, 'Conservation of resources',                 2),
 (31, 16, 'Key features of the Constitution',          1),
 (32, 16, 'Fundamental rights',                        2),
 (33, 17, 'Irrational numbers',                        1),
 (34, 17, 'Real numbers and decimal expansions',       2),
 (35, 18, 'Zeroes of a polynomial',                    1),
 (36, 18, 'Remainder theorem',                         2),
 (37, 19, 'The Cartesian plane',                       1),
 (38, 19, 'Plotting points and graphs',                2),
 (39, 20, 'Solutions of linear equations',             1),
 (40, 20, 'Graph of a linear equation',                2),
 (41, 21, 'Reading and discussion',                    1),
 (42, 21, 'Question answers',                          2),
 (43, 22, 'Recitation',                                1),
 (44, 22, 'Theme discussion',                          2),
 (45, 23, 'Subject-verb concord',                      1),
 (46, 23, 'Descriptive paragraph',                     2);

/* Progress rows: a realistic mix of Completed / InProgress / Revision / NotStarted
   across all three active students (Rahul-8, Priya-8, Amit-9). Topics with no row
   default to NotStarted, so only touched topics are listed. */
INSERT INTO `StudentTopicProgress` (`ProgressId`, `StudentId`, `TopicId`, `Status`, `UpdatedBy`) VALUES
 (1,  1,  1,  'Completed',  'admin'),
 (2,  1,  2,  'Completed',  'admin'),
 (3,  1,  3,  'Completed',  'admin'),
 (4,  1,  4,  'Completed',  'admin'),
 (5,  1,  5,  'InProgress', 'admin'),
 (6,  1,  6,  'NotStarted', 'admin'),
 (7,  1,  7,  'NotStarted', 'admin'),
 (8,  1,  8,  'NotStarted', 'admin'),
 (9,  1,  9,  'Completed',  'admin'),
 (10, 1,  10, 'Completed',  'admin'),
 (11, 1,  11, 'Completed',  'admin'),
 (12, 1,  12, 'Completed',  'admin'),
 (13, 1,  13, 'InProgress', 'admin'),
 (14, 1,  14, 'NotStarted', 'admin'),
 (15, 1,  19, 'Completed',  'admin'),
 (16, 1,  20, 'Completed',  'admin'),
 (17, 1,  21, 'Completed',  'admin'),
 (18, 1,  22, 'InProgress', 'admin'),
 (19, 2,  1,  'Completed',  'admin'),
 (20, 2,  2,  'Completed',  'admin'),
 (21, 2,  3,  'Completed',  'admin'),
 (22, 2,  4,  'InProgress', 'admin'),
 (23, 2,  9,  'Completed',  'admin'),
 (24, 2,  10, 'Completed',  'admin'),
 (25, 2,  11, 'InProgress', 'admin'),
 (26, 3,  33, 'Completed',  'admin'),
 (27, 3,  34, 'Completed',  'admin'),
 (28, 3,  35, 'Completed',  'admin'),
 (29, 3,  36, 'InProgress', 'admin'),
 (30, 3,  41, 'Completed',  'admin'),
 (31, 3,  42, 'Completed',  'admin'),
 (32, 3,  43, 'Completed',  'admin'),
 (33, 3,  44, 'Revision',   'admin'),
 (34, 3,  45, 'InProgress', 'admin'),
 (35, 3,  46, 'NotStarted', 'admin');

/* Monthly fee records (April=4, May=5, June=6 of 2026) */
INSERT INTO `StudentFees` (`StudentFeeId`, `StudentId`, `FeeMonth`, `FeeYear`, `ExpectedFee`, `PaidAmount`, `PaymentStatus`) VALUES
 (1, 1, 4, 2026, 3000, 3000, 'Paid'),
 (2, 1, 5, 2026, 3000, 2000, 'PartiallyPaid'),
 (3, 1, 6, 2026, 3000, 0,    'Pending'),
 (4, 2, 4, 2026, 3000, 3000, 'Paid'),
 (5, 2, 5, 2026, 3000, 0,    'Pending'),
 (6, 3, 4, 2026, 3500, 3500, 'Paid');

INSERT INTO `FeePayments` (`PaymentId`, `StudentFeeId`, `StudentId`, `Amount`, `PaymentDate`, `PaymentMode`, `TransactionReference`, `ReceiptNumber`, `Remarks`, `EnteredBy`) VALUES
 (1, 1, 1, 3000, '2026-04-10', 'UPI',          'UPI-88213',  'RCP-20260410-000001', 'April fee',    'admin'),
 (2, 2, 1, 2000, '2026-05-12', 'Cash',         NULL,         'RCP-20260512-000002', 'Part payment', 'admin'),
 (3, 4, 2, 3000, '2026-04-11', 'Cash',         NULL,         'RCP-20260411-000003', 'April fee',    'admin'),
 (4, 6, 3, 3500, '2026-04-15', 'BankTransfer', 'NEFT-55120', 'RCP-20260415-000004', 'April fee',    'admin');

/* Keep the receipt sequence ahead of the seeded receipts so the next generated
   number does not collide with RCP-...-000004. */
UPDATE `Sequences` SET `NextValue` = 4 WHERE `Name` = 'ReceiptNumber';

/* Advance each AUTO_INCREMENT counter past the explicitly-seeded ids so the next
   record inserted by the app continues from max(id)+1 instead of colliding. */
ALTER TABLE `Users`                AUTO_INCREMENT = 2;
ALTER TABLE `AcademicYears`        AUTO_INCREMENT = 2;
ALTER TABLE `Subjects`             AUTO_INCREMENT = 8;
ALTER TABLE `Students`             AUTO_INCREMENT = 4;
ALTER TABLE `StudentSubjects`      AUTO_INCREMENT = 9;
ALTER TABLE `Syllabus`             AUTO_INCREMENT = 7;
ALTER TABLE `SyllabusChapters`     AUTO_INCREMENT = 24;
ALTER TABLE `SyllabusTopics`       AUTO_INCREMENT = 47;
ALTER TABLE `StudentTopicProgress` AUTO_INCREMENT = 36;
ALTER TABLE `StudentFees`          AUTO_INCREMENT = 7;
ALTER TABLE `FeePayments`          AUTO_INCREMENT = 5;

SELECT 'TuitionManagementDB created and seeded successfully.' AS `Message`;
SELECT 'Login with Username: admin  Password: Admin@123' AS `Message`;
