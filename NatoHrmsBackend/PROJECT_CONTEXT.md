# Project context

## Purpose

NatoHrmsBackend is the server-side API for the Natobotics HRMS application. It supports internal workforce workflows and public-facing job application and employee details submission flows.

## Technology

- ASP.NET Core Web API targeting .NET 8
- Entity Framework Core with SQL Server
- JWT bearer authentication and role claims
- BCrypt password hashing in account workflows
- SMTP email delivery
- ClosedXML for spreadsheet/report generation
- Swagger/OpenAPI registration

## Main capabilities

- Authentication, account and employee records
- Attendance, work status, timesheets, leave, holidays, and department schedules
- Projects, announcements, and company documents
- Employee onboarding/details, including passport and certification files
- Job listings and applicant submissions with resume files
- Background attendance and monthly timesheet reporting services

## Repository conventions and dependencies

- Controllers are routed under `api/[controller]` unless explicitly overridden.
- Data access includes both EF Core queries and direct SQL/stored procedure calls. The database schema and stored procedures are external dependencies and are not defined in this project file set.
- CORS currently allows the configured Natobotics frontend origins and localhost development origin in `Program.cs`.
- Authorization is applied per controller/action. Review `[Authorize]`, role lists, and `[AllowAnonymous]` attributes when changing endpoint behavior.
- Uploaded employee and applicant documents can contain sensitive personal data. Preserve authorization, validation, and file-size/type checks when modifying upload or download paths.

## Configuration and operations

Configuration is loaded through ASP.NET Core configuration. Supply SQL Server, JWT, SMTP, recipient, and report settings through environment-specific configuration or a secret manager. Never add credentials, tokens, or real personal data to source control or documentation.

Before deploying, verify database procedures/schema, email delivery settings, frontend CORS origins, JWT key rotation, scheduled job timing/recipients, and the access controls of database backups and stored files.

## Documentation note

This file describes the repository based on the current source. Treat code and deployed configuration as authoritative when they differ, and update this document when major services or data flows change.
