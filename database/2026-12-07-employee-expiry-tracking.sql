/* Apply to the HRMS database before deploying the matching API. Safe to re-run. */
IF COL_LENGTH('dbo.EmployeeDetailSubmissions', 'PassportIssueDate') IS NULL
    ALTER TABLE dbo.EmployeeDetailSubmissions ADD PassportIssueDate date NULL;
IF COL_LENGTH('dbo.EmployeeDetailSubmissions', 'PassportExpiryDate') IS NULL
    ALTER TABLE dbo.EmployeeDetailSubmissions ADD PassportExpiryDate date NULL;
GO

IF OBJECT_ID('dbo.EmployeePassportDocuments', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.EmployeePassportDocuments
    (
        SubmissionId int NOT NULL CONSTRAINT PK_EmployeePassportDocuments PRIMARY KEY,
        FileName nvarchar(260) NOT NULL,
        ContentType nvarchar(150) NOT NULL,
        FileData varbinary(max) NOT NULL,
        UpdatedAt datetime2 NOT NULL CONSTRAINT DF_EmployeePassportDocuments_UpdatedAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_EmployeePassportDocuments_Submissions FOREIGN KEY (SubmissionId)
            REFERENCES dbo.EmployeeDetailSubmissions(SubmissionId)
    );
END;
GO

IF OBJECT_ID('dbo.EmployeeCertifications', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.EmployeeCertifications
    (
        CertificationId int IDENTITY(1,1) NOT NULL CONSTRAINT PK_EmployeeCertifications PRIMARY KEY,
        SubmissionId int NOT NULL,
        Name nvarchar(150) NOT NULL,
        Link nvarchar(2048) NULL,
        ExpiryDate date NOT NULL,
        CreatedAt datetime2 NOT NULL CONSTRAINT DF_EmployeeCertifications_CreatedAt DEFAULT SYSUTCDATETIME(),
        UpdatedAt datetime2 NULL,
        CONSTRAINT FK_EmployeeCertifications_Submissions FOREIGN KEY (SubmissionId)
            REFERENCES dbo.EmployeeDetailSubmissions(SubmissionId)
    );
    CREATE INDEX IX_EmployeeCertifications_ExpiryDate ON dbo.EmployeeCertifications(ExpiryDate, SubmissionId);
END;
GO

/* Event keys include the item and expiry date: renewal or date changes retire old
   events and create a single replacement event on the next dashboard refresh. */
IF OBJECT_ID('dbo.EmployeeExpiryNotifications', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.EmployeeExpiryNotifications
    (
        NotificationId bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_EmployeeExpiryNotifications PRIMARY KEY,
        SubmissionId int NOT NULL,
        ItemType varchar(20) NOT NULL,
        ItemId int NOT NULL,
        ExpiryDate date NOT NULL,
        IsActive bit NOT NULL CONSTRAINT DF_EmployeeExpiryNotifications_IsActive DEFAULT 1,
        CreatedAt datetime2 NOT NULL CONSTRAINT DF_EmployeeExpiryNotifications_CreatedAt DEFAULT SYSUTCDATETIME(),
        UpdatedAt datetime2 NULL,
        CONSTRAINT UQ_EmployeeExpiryNotifications_Item UNIQUE (ItemType, ItemId, ExpiryDate),
        CONSTRAINT FK_EmployeeExpiryNotifications_Submissions FOREIGN KEY (SubmissionId)
            REFERENCES dbo.EmployeeDetailSubmissions(SubmissionId)
    );
END;
GO
