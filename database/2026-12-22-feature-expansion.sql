/* Apply to the HRMS database before deploying the API. */
IF OBJECT_ID('dbo.EmployeeOnboardingLinks','U') IS NULL
BEGIN
  CREATE TABLE dbo.EmployeeOnboardingLinks(
    Token uniqueidentifier NOT NULL CONSTRAINT PK_EmployeeOnboardingLinks PRIMARY KEY,
    CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_EmployeeOnboardingLinks_CreatedAt DEFAULT SYSUTCDATETIME(),
    ExpiresAt datetime2(3) NOT NULL,
    UsedAt datetime2(3) NULL,
    IsDisabled bit NOT NULL CONSTRAINT DF_EmployeeOnboardingLinks_IsDisabled DEFAULT 0,
    CreatedBy nvarchar(256) NOT NULL
  );
  CREATE INDEX IX_EmployeeOnboardingLinks_Expiry ON dbo.EmployeeOnboardingLinks(ExpiresAt) INCLUDE (UsedAt);
END;
IF COL_LENGTH('dbo.EmployeeOnboardingLinks','IsDisabled') IS NULL
  ALTER TABLE dbo.EmployeeOnboardingLinks ADD IsD isabled bit NOT NULL CONSTRAINT DF_EmployeeOnboardingLinks_IsDisabled DEFAULT 0;

IF OBJECT_ID('dbo.SalCodes','U') IS NULL
CREATE TABLE dbo.SalCodes(
  SalCodeId int IDENTITY PRIMARY KEY, Code nvarchar(50) NOT NULL UNIQUE,
  IsActive bit NOT NULL CONSTRAINT DF_SalCodes_IsActive DEFAULT 1,
  CreatedAt datetime2(3) NOT NULL CONSTRAINT DF_SalCodes_CreatedAt DEFAULT SYSUTCDATETIME(),
  CreatedBy nvarchar(256) NOT NULL
);
IF OBJECT_ID('dbo.SalCodeNotes','U') IS NULL
CREATE TABLE dbo.SalCodeNotes(
  NoteId bigint IDENTITY PRIMARY KEY, SalCodeId int NOT NULL REFERENCES dbo.SalCodes(SalCodeId) ON DELETE CASCADE,
  Note nvarchar(2000) NOT NULL, CreatedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(), CreatedBy nvarchar(256) NOT NULL
);
IF OBJECT_ID('dbo.SalCodeComments','U') IS NULL
CREATE TABLE dbo.SalCodeComments(
  CommentId bigint IDENTITY PRIMARY KEY, SalCodeId int NOT NULL REFERENCES dbo.SalCodes(SalCodeId) ON DELETE CASCADE,
  Comment nvarchar(2000) NOT NULL, CreatedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(), CreatedBy nvarchar(256) NOT NULL
);
IF OBJECT_ID('dbo.SalCodeDocuments','U') IS NULL
CREATE TABLE dbo.SalCodeDocuments(
  DocumentId bigint IDENTITY PRIMARY KEY, SalCodeId int NOT NULL REFERENCES dbo.SalCodes(SalCodeId) ON DELETE CASCADE,
  Title nvarchar(200) NOT NULL, FileName nvarchar(260) NOT NULL, ContentType nvarchar(150) NOT NULL,
  FileData varbinary(max) NOT NULL, IsCritical bit NOT NULL DEFAULT 0,
  CreatedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(), CreatedBy nvarchar(256) NOT NULL
);
IF OBJECT_ID('dbo.SalCodeRequirements','U') IS NULL
CREATE TABLE dbo.SalCodeRequirements(
  RequirementId bigint IDENTITY PRIMARY KEY,
  SalCodeId int NOT NULL REFERENCES dbo.SalCodes(SalCodeId) ON DELETE CASCADE,
  Title nvarchar(200) NOT NULL, Details nvarchar(2000) NULL, IsCritical bit NOT NULL DEFAULT 0,
  CreatedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(), CreatedBy nvarchar(256) NOT NULL
);
IF OBJECT_ID('dbo.EmployeeRates','U') IS NULL
CREATE TABLE dbo.EmployeeRates(
  RateId bigint IDENTITY PRIMARY KEY, SubmissionId int NOT NULL REFERENCES dbo.EmployeeDetailSubmissions(SubmissionId),
  Currency char(3) NOT NULL CONSTRAINT DF_EmployeeRates_Currency DEFAULT 'EUR' CHECK (Currency='EUR'),
  OneHour decimal(12,2) NOT NULL CHECK(OneHour>=0), FourHours decimal(12,2) NOT NULL CHECK(FourHours>=0),
  EightHours decimal(12,2) NOT NULL CHECK(EightHours>=0), ExtraHour decimal(12,2) NOT NULL CHECK(ExtraHour>=0),
  Weekend decimal(12,2) NOT NULL CHECK(Weekend>=0), Notes nvarchar(500) NULL,
  CreatedAt datetime2(3) NOT NULL DEFAULT SYSUTCDATETIME(), CreatedBy nvarchar(256) NOT NULL
);
IF COL_LENGTH('dbo.EmployeeDetailSubmissions','SiemensGid') IS NULL
  ALTER TABLE dbo.EmployeeDetailSubmissions ADD SiemensGid nvarchar(100) NULL;
/* Preserve rates as internal management reference records, independent of public onboarding input. */
