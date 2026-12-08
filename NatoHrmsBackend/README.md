# NatoHrmsBackend

ASP.NET Core 8 Web API for the Natobotics HRMS application. It provides employee and account management, attendance, timesheets, leave, projects, announcements, company documents, onboarding, and job application endpoints.

## Requirements

- .NET 8 SDK
- SQL Server database with the schema and stored procedures expected by this API
- SMTP credentials for email features

## Configuration

The application requires configuration values for `ConnectionStrings:DefaultConnection`, `Jwt:Key`, `Jwt:Issuer`, `Jwt:Audience`, `Jwt:TokenExpiry`, and the `Email` SMTP settings. Supply these through user secrets, environment variables, or a deployment secret store. For example, environment variables use double underscores:

```text
ConnectionStrings__DefaultConnection
Jwt__Key
Jwt__Issuer
Jwt__Audience
Jwt__TokenExpiry
Email__SmtpHost
Email__SmtpPort
Email__SmtpUser
Email__SmtpPass
Email__FromEmail
```

Do not commit credentials or production connection strings. If any real credentials have been committed previously, rotate them and remove them from repository history as appropriate.

## Run locally

1. Configure the required settings and point the connection string at a prepared database.
2. From the repository root, run:

   ```sh
   dotnet restore
   dotnet run
   ```

3. Swagger is registered by the application for API exploration. The exact local URL is printed by `dotnet run` and can also be found in `Properties/launchSettings.json`.

The API uses JWT bearer authentication. Most HRMS endpoints require a valid token; endpoint-specific public routes and role restrictions are documented in controller attributes.

## Architecture

- `Controllers/` — HTTP endpoints and request handling
- `Models/` — API and persistence model types
- `Data/ApplicationDbContext.cs` — EF Core SQL Server context
- `Services/` — email delivery and scheduled attendance/timesheet jobs
- `Helpers/` — authentication helpers

Several data operations call SQL Server stored procedures directly. Ensure the matching database objects exist before using those features. Hosted services send scheduled reports and process attendance-related work; configure their recipients and schedule settings for each environment.

## Security and personal data

This system handles employee, applicant, attendance, account, and identity-document data. Restrict database and API access, use HTTPS, configure secrets outside source control, and limit access to backups and uploaded documents. See [PRIVACY_POLICY.md](PRIVACY_POLICY.md) for a project privacy notice draft and [PROJECT_CONTEXT.md](PROJECT_CONTEXT.md) for maintenance context.

## License

No license is specified in this repository. Contact the project owner before redistributing or reusing it.
