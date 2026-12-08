# Privacy policy draft

**Status:** This is a repository-level draft based on the current source code, not a legal determination. The organization operating Natobotics HRMS should review and complete it before publishing it to employees, applicants, or other users.

## Scope

This notice describes categories of information that this API appears designed to process. The deployed application, database procedures, frontend, email provider, and organization practices may add or change processing. The organization operating the service is responsible for providing a complete, accurate, and legally reviewed notice.

## Information processed

Depending on the feature used, the system may process:

- Account and employment information, such as names, work email, employee identifiers, department, role, and account activity.
- HR workflow information, such as attendance, timesheets, leave requests, work status, schedules, projects, announcements, and salary-related records.
- Applicant information, such as contact details, application details, and resumes.
- Onboarding information, which can include date and place of birth, contact details, addresses, passport and visa details, expiry dates, photographs, passport copies, and certificates.
- Technical and operational information needed to authenticate users, deliver email, and operate the API. The precise logs and retention periods depend on deployment configuration.

Some information, especially identity documents and employment details, is sensitive. Only submit it through the organization's authorized HRMS workflows.

## Why information is used

The apparent purposes include providing HR and recruitment workflows, verifying accounts, administering attendance and timesheets, managing employee onboarding and documents, communicating workflow updates by email, and maintaining the security and operation of the service. The organization should identify its applicable legal bases and purposes in its published notice.

## Sharing and service providers

Information may be made available to authorized HRMS users according to their roles and may be processed by infrastructure or email providers configured by the operator. Some workflows send data or attachments by email. Confirm the actual providers, recipients, locations, and safeguards with the service operator before publishing this notice.

## Storage and retention

The API stores application records and uploaded files in the configured SQL Server database and uses configured SMTP services for email. The source does not define a complete retention schedule, backup policy, or deletion process. The operator should document these practices and retain personal information only as long as required for the stated purposes and applicable obligations.

## Security

The application uses JWT bearer authentication, role-based authorization on selected endpoints, and password hashing in account workflows. Security also depends on deployment configuration, database permissions, HTTPS, secret management, backup controls, monitoring, and operational practices. No internet-connected service can guarantee absolute security.

## User choices and requests

For questions or requests to access, correct, delete, or otherwise exercise rights over personal information, contact the organization’s HR or privacy contact. The operator should add a monitored contact address and instructions here before publication.

## Changes and contact

The organization operating the service should identify itself, provide a privacy contact, state the effective date, and explain how users will be notified of material changes before publishing this notice.

**Operator to complete before publication:** legal entity and address; privacy contact; effective date; lawful bases; actual processors and hosting locations; retention periods; rights and complaint process; and any jurisdiction-specific disclosures.
