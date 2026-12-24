using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NatoHrmsBackend.Data;
using NatoHrmsBackend.Models;
using NatoHrmsBackend.Services;
using System.Data;
using System.Globalization;
using System.Text.RegularExpressions;

namespace NatoHrmsBackend.Controllers
{
	[ApiController]
	[Route("api/[controller]")]
	public class EmployeeDetailsController : ControllerBase
	{
		private const long MaxFileBytes = 5 * 1024 * 1024; // 5 MB per file
		internal const int MaxCertificates = 10;
		internal const long MaxCertificatesTotalBytes = 5 * 1024 * 1024; // 5 MB for all certificates together

		private readonly ApplicationDbContext _context;
		private readonly IEmailService _emailService;
		private readonly IConfiguration _config;
		private readonly ILogger<EmailService> _logger;

		public EmployeeDetailsController(ApplicationDbContext context, IConfiguration config, IEmailService emailService, ILogger<EmailService> logger)
		{
			_context = context;
			_config = config;
			_emailService = emailService;
			_logger = logger;
		}

		// Public endpoint - the employee details form is shared by link, no login required
		[AllowAnonymous]
		[HttpPost("Submit")]
		[RequestSizeLimit(20 * 1024 * 1024)]   // 2 passport files (5 MB each) + certificates (5 MB in total)
		public async Task<IActionResult> Submit([FromForm] EmployeeDetailsRequest model)
		{
			var linkToken = Request.Form["linkToken"].FirstOrDefault();
			if (string.IsNullOrWhiteSpace(linkToken) || !Guid.TryParse(linkToken, out var parsedLinkToken))
				return BadRequest(new { message = "A valid onboarding link is required." });
			if (model == null)
				return BadRequest(new { message = "Invalid request." });

			// ---------- Server-side validation ----------
			var errors = Validate(model, out var dob);
			if (!string.IsNullOrWhiteSpace(model.SiemensGid) && (model.SiemensGid.Trim().Length > 100 || model.SiemensGid.Any(char.IsControl)))
				errors["siemensGid"] = "Siemens GID must be 100 characters or fewer.";
			var serverToday = await _context.Database.SqlQueryRaw<DateTime>("SELECT CONVERT(date,SYSDATETIME()) AS Value").FirstAsync();
			ValidateExpiryFields(model, errors, serverToday);
			if (errors.Count > 0)
				return BadRequest(new { message = errors.First().Value, errors });

			// ---------- Consent line is mandatory on the public form ----------
			if (!model.ConsentGiven)
			{
				const string consentMsg = "Please confirm that the information is shared with your consent.";
				return BadRequest(new { message = consentMsg, errors = new Dictionary<string, string> { ["consentGiven"] = consentMsg } });
			}

			// ---------- Files: both are mandatory ----------
			var fileErrors = new Dictionary<string, string>();
			UploadedFile? passportDocument = null;
			if (model.PassportDocument != null && model.PassportDocument.Length > 0)
				passportDocument = await ReadFileAsync(model.PassportDocument, "Passport document", new[] { ".jpg", ".jpeg", ".png", ".pdf" }, fileErrors, "passportDocument");
			var passportCopy = await ReadFileAsync(model.PassportCopy, "Passport copy", new[] { ".jpg", ".jpeg", ".png", ".pdf" }, fileErrors, "passportCopy");
			var passportPhoto = await ReadFileAsync(model.PassportPhoto, "Passport-size photo", new[] { ".jpg", ".jpeg", ".png", ".pdf" }, fileErrors, "passportPhoto");

			// Certificates are optional (max 10)
			var certificates = new List<UploadedFile>();
			var certFiles = model.Certificates?.Where(f => f != null && f.Length > 0).ToList() ?? new List<IFormFile>();
			if (certFiles.Count > MaxCertificates)
				fileErrors["certificates"] = $"You can upload a maximum of {MaxCertificates} certificates.";
			else if (certFiles.Sum(f => f.Length) > MaxCertificatesTotalBytes)
				fileErrors["certificates"] = "The total size of all certificates must not exceed 5 MB.";
			else
				for (int i = 0; i < certFiles.Count; i++)
				{
					var cert = await ReadFileAsync(certFiles[i], $"Certificate {i + 1}", new[] { ".jpg", ".jpeg", ".png", ".pdf" }, fileErrors, "certificates");
					if (cert != null) certificates.Add(cert);
				}

			if (fileErrors.Count > 0)
				return BadRequest(new { message = fileErrors.First().Value, errors = fileErrors });
			var certificationError = ValidateCertifications(model.EmployeeCertifications);
			if (certificationError != null) return BadRequest(new { message = certificationError, errors = new Dictionary<string, string> { ["employeeCertifications"] = certificationError } });

			var firstName = model.FirstName.Trim();
			var lastName = model.LastName.Trim();
			var passportNo = model.PassportNo.Trim().ToUpperInvariant();

			// Duplicate submission check (same passport number)
			bool alreadySubmitted = await _context.EmployeeDetailSubmissions
				.AnyAsync(s => s.PassportNo == passportNo && !s.IsDeleted);

			if (alreadySubmitted)
				return Conflict(new { message = "Details for this passport number have already been submitted. Please contact HR if you need to make a correction." });

			try
			{
				var submissionId = new SqlParameter("@SubmissionId", SqlDbType.Int) { Direction = ParameterDirection.Output };

				var parameters = new[]
				{
					new SqlParameter("@FirstName", firstName),
					new SqlParameter("@LastName", lastName),
					new SqlParameter("@DateOfBirth", SqlDbType.Date) { Value = dob },
					new SqlParameter("@PlaceOfBirth", model.PlaceOfBirth.Trim()),
					new SqlParameter("@MobileNumber", model.MobileNumber.Trim()),
					new SqlParameter("@PassportNo", passportNo),
					new SqlParameter("@SALCode", EmployeeDetailsController.DbOrNull(NormalizeSal(model.SALCode))),
					new SqlParameter("@City", model.City.Trim()),
					new SqlParameter("@Country", model.Country.Trim()),
					new SqlParameter("@CurrentAddress", model.CurrentAddress.Trim()),
					new SqlParameter("@NConsEmail", EmployeeDetailsController.DbOrNull(model.NConsEmail)),
					new SqlParameter("@NConsEmailStatus", EmployeeDetailsController.DbOrNull(model.NConsEmailStatus)),
					new SqlParameter("@PersonalEmail", model.PersonalEmail.Trim()),
					new SqlParameter("@VisaType", EmployeeDetailsController.DbOrNull(model.VisaType)),
					new SqlParameter("@WorkVisaExpiryDate", SqlDbType.Date) { Value = (object?)EmployeeDetailsController.ParseDmy(model.WorkVisaExpiryDate) ?? DBNull.Value },
					new SqlParameter("@HasSiemensIdCard", EmployeeDetailsController.DbOrNull(model.HasSiemensIdCard)),
					new SqlParameter("@SiemensIdReceivedMonth", SqlDbType.Date) { Value = model.HasSiemensIdCard?.Trim() == "Yes" ? (object?)EmployeeDetailsController.ParseMonthYear(model.SiemensIdReceivedMonth) ?? DBNull.Value : DBNull.Value },
					new SqlParameter("@WhatsAppNumber", EmployeeDetailsController.DbOrNull(model.WhatsAppNumber)),
					new SqlParameter("@ConsentGiven", SqlDbType.Bit) { Value = model.ConsentGiven },
					new SqlParameter("@SubmittedFromIp", (object?)HttpContext.Connection.RemoteIpAddress?.ToString() ?? DBNull.Value),
					new SqlParameter("@PassportCopyFileName", passportCopy.FileName),
					new SqlParameter("@PassportCopyContentType", passportCopy.ContentType),
					new SqlParameter("@PassportCopyData", SqlDbType.VarBinary) { Value = passportCopy.Content },
					new SqlParameter("@PassportPhotoFileName", passportPhoto.FileName),
					new SqlParameter("@PassportPhotoContentType", passportPhoto.ContentType),
					new SqlParameter("@PassportPhotoData", SqlDbType.VarBinary) { Value = passportPhoto.Content },
					submissionId
				};

				// Details, passport files and certificates are saved together - all or nothing
				await using var tx = await _context.Database.BeginTransactionAsync();

				// Atomic claim inside the submission transaction: concurrent requests can never
				// consume the same link or create two employee records.
				var claimed = await _context.Database.ExecuteSqlRawAsync(@"UPDATE dbo.EmployeeOnboardingLinks WITH (UPDLOCK, ROWLOCK)
					SET UsedAt = SYSUTCDATETIME() WHERE Token = @p0 AND UsedAt IS NULL AND IsDisabled=0 AND ExpiresAt > SYSUTCDATETIME()", parsedLinkToken);
				if (claimed != 1)
					return Conflict(new { message = "This onboarding link is invalid, expired, or has already been used." });

				await _context.Database.ExecuteSqlRawAsync(
					@"EXEC InsertEmployeeDetails
					@FirstName, @LastName, @DateOfBirth, @PlaceOfBirth, @MobileNumber, @PassportNo, @SALCode,
					@City, @Country, @CurrentAddress, @NConsEmail, @NConsEmailStatus, @PersonalEmail, @VisaType, @WorkVisaExpiryDate, @HasSiemensIdCard, @SiemensIdReceivedMonth, @WhatsAppNumber, @ConsentGiven, @SubmittedFromIp,
					@PassportCopyFileName, @PassportCopyContentType, @PassportCopyData,
					@PassportPhotoFileName, @PassportPhotoContentType, @PassportPhotoData,
					@SubmissionId OUTPUT",
					parameters
				);

				int id = submissionId.Value is int v ? v : 0;
				if (!string.IsNullOrWhiteSpace(model.SiemensGid))
					await _context.Database.ExecuteSqlRawAsync("UPDATE dbo.EmployeeDetailSubmissions SET SiemensGid=@p0 WHERE SubmissionId=@p1", model.SiemensGid.Trim(), id);

				foreach (var cert in certificates)
				{
					await _context.Database.ExecuteSqlRawAsync(
						"EXEC InsertEmployeeDetailCertificate @SubmissionId, @FileName, @ContentType, @FileData",
						new SqlParameter("@SubmissionId", id),
						new SqlParameter("@FileName", cert.FileName),
						new SqlParameter("@ContentType", cert.ContentType),
						new SqlParameter("@FileData", SqlDbType.VarBinary) { Value = cert.Content });
				}
				await SavePassportAndCertificationsAsync(_context, id, model, passportDocument, replaceCertifications: true);

				await tx.CommitAsync();

				// Notify HR (non-blocking - the submission is already saved)
				try
				{
					var toEmail = _config["EmployeeDetailsForm:ToEmail"];
					if (!string.IsNullOrWhiteSpace(toEmail))
					{
						var body = EmailTemplates.EmployeeDetailsSubmittedEmail(
							id, firstName, lastName, dob.ToString("dd/MM/yyyy"), model.PlaceOfBirth.Trim(),
							model.MobileNumber.Trim(), passportNo, OrDash(NormalizeSal(model.SALCode)), model.City.Trim(),
							model.Country.Trim(), model.CurrentAddress.Trim(), OrDash(model.NConsEmail),
							OrDash(model.NConsEmailStatus), model.PersonalEmail.Trim(),
							OrDash(model.VisaType), ParseDmy(model.WorkVisaExpiryDate)?.ToString("dd/MM/yyyy") ?? "-",
							OrDash(model.HasSiemensIdCard),
							ParseMonthYear(model.SiemensIdReceivedMonth) is DateTime sm && model.HasSiemensIdCard?.Trim() == "Yes" ? sm.ToString("MMM yyyy", CultureInfo.InvariantCulture) : "-",
							OrDash(model.WhatsAppNumber),
							certificates.Count == 0 ? "None" : $"{certificates.Count} file(s) uploaded - available in the HRMS portal",
							"Yes - the employee confirmed the information is shared with their consent",
							DateTime.Now.ToString("dd/MM/yyyy HH:mm"));

						await _emailService.SendEmail(
							to: toEmail,
							subject: $"Employee Details Received – {firstName} {lastName}",
							body: body,
							cc: _config["EmployeeDetailsForm:CcEmails"],
							attachments: new[]
							{
								new EmailAttachment { FileName = passportCopy.FileName, ContentType = passportCopy.ContentType, Content = passportCopy.Content },
								new EmailAttachment { FileName = passportPhoto.FileName, ContentType = passportPhoto.ContentType, Content = passportPhoto.Content }
							}
						);
					}
				}
				catch (Exception ex)
				{
					_logger.LogError(ex, "Failed to send employee details notification email");
				}

				return Ok(new { message = "Employee details submitted successfully.", submissionId = id });
			}
			catch (Exception ex)
			{
				_logger.LogError(ex, "Failed to save employee details");

				// Database storage full (SQL errors 1101 / 1105 / 9002): say so instead of a generic message
				if (IsStorageFull(ex))
				{
					_logger.LogCritical("The database is out of space - employee details cannot be saved until space is added.");
					return StatusCode(500, new { message = "We could not save your details because our storage is temporarily unavailable. Please contact the HR team." });
				}

				return StatusCode(500, new { message = "We could not save your details. Please try again later." });
			}
		}

		// ---------------------------------------------------------------------
		// Helpers
		// ---------------------------------------------------------------------
		private static readonly Regex NameRegex = new(@"^[\p{L}\p{M}][\p{L}\p{M} '.\-]*$", RegexOptions.Compiled);
		private static readonly Regex PassportRegex = new(@"^[A-Za-z0-9]{6,20}$", RegexOptions.Compiled);
		private static readonly Regex SalRegex = new(@"^[A-Za-z0-9\-_/ ]{1,50}$", RegexOptions.Compiled);   // one SAL code

		// An employee can have several SAL codes, separated by commas. Every comma is a separate value.
		// Returns the codes as "A, B" (trimmed, no empty or repeated codes), null when nothing was given.
		public static string? NormalizeSal(string? value)
		{
			var parts = (value ?? "").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0)
				.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
			return parts.Count == 0 ? null : string.Join(", ", parts);
		}

		// null when valid, otherwise the message
		public static string? SalError(string? value)
		{
			var norm = NormalizeSal(value);
			if (norm == null) return null;
			if (norm.Length > 200) return "Too many SAL codes (maximum 200 characters in total).";
			if (norm.Split(", ").Any(c => !SalRegex.IsMatch(c))) return "SAL Code contains invalid characters.";
			return null;
		}
		private static readonly Regex EmailRegex = new(@"^[^\s@]+@[^\s@]+\.[^\s@]+$", RegexOptions.Compiled);

		private static bool HasControlChars(string v, bool allowNewLine = false) =>
			v.Any(c => char.IsControl(c) && !(allowNewLine && (c == '\n' || c == '\r')));

		internal static Dictionary<string, string> Validate(EmployeeDetailsRequest m, out DateTime dob)
		{
			var e = new Dictionary<string, string>();
			dob = default;

			void Required(string key, string label, string value, int max, bool allowNewLine = false)
			{
				var v = value?.Trim();
				if (string.IsNullOrEmpty(v)) { e[key] = $"{label} is required."; return; }
				if (v.Length > max) { e[key] = $"{label} must not exceed {max} characters."; return; }
				if (HasControlChars(v, allowNewLine)) e[key] = $"{label} contains invalid characters.";
			}

			Required("firstName", "First Name", m.FirstName, 100);
			if (!e.ContainsKey("firstName") && !NameRegex.IsMatch(m.FirstName.Trim())) e["firstName"] = "First Name contains invalid characters.";

			Required("lastName", "Last Name", m.LastName, 100);
			if (!e.ContainsKey("lastName") && !NameRegex.IsMatch(m.LastName.Trim())) e["lastName"] = "Last Name contains invalid characters.";

			// Date of birth - DD/MM/YYYY
			if (string.IsNullOrWhiteSpace(m.DateOfBirth))
				e["dateOfBirth"] = "Date of Birth is required.";
			else if (!DateTime.TryParseExact(m.DateOfBirth.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out dob))
				e["dateOfBirth"] = "Date of Birth must be in DD/MM/YYYY format.";
			else if (dob.Date > DateTime.Today || dob.Year < 1900)
				e["dateOfBirth"] = "Please enter a valid Date of Birth.";

			Required("placeOfBirth", "Place of Birth", m.PlaceOfBirth, 150);

			// Mobile number with country code, e.g. +91 98765 43210
			Required("mobileNumber", "Mobile Number", m.MobileNumber, 25);
			if (!e.ContainsKey("mobileNumber"))
			{
				var raw = m.MobileNumber.Trim();
				var digits = new string(raw.Where(char.IsDigit).ToArray());
				if (!raw.StartsWith("+") || !Regex.IsMatch(raw, @"^\+[0-9][0-9 \-]*$") || digits.Length < 8 || digits.Length > 15)
					e["mobileNumber"] = "Mobile Number must include the country code, e.g. +91 98765 43210.";
			}

			Required("passportNo", "Passport No.", m.PassportNo, 20);
			if (!e.ContainsKey("passportNo") && !PassportRegex.IsMatch(m.PassportNo.Trim()))
				e["passportNo"] = "Passport No. must be 6-20 letters or digits.";

			// SAL Code is optional
			var salErr = SalError(m.SALCode);
			if (salErr != null) e["salCode"] = salErr;

			Required("city", "City", m.City, 100);
			Required("country", "Country", m.Country, 100);
			Required("currentAddress", "Current Address", m.CurrentAddress, 500, allowNewLine: true);

			// N-Cons Email ID and N-Cons Email Status are optional
			if (!string.IsNullOrWhiteSpace(m.NConsEmail)
				&& (m.NConsEmail.Trim().Length > 150 || !EmailRegex.IsMatch(m.NConsEmail.Trim())))
				e["nConsEmail"] = "Please enter a valid N-Cons Email ID.";

			var status = m.NConsEmailStatus?.Trim();
			if (!string.IsNullOrEmpty(status) && status != "Enabled" && status != "Disabled")
				e["nConsEmailStatus"] = "N-Cons Email Status must be Enabled or Disabled.";

			Required("personalEmail", "Personal Email ID", m.PersonalEmail, 150);
			if (!e.ContainsKey("personalEmail") && !EmailRegex.IsMatch(m.PersonalEmail.Trim()))
				e["personalEmail"] = "Please enter a valid Personal Email ID.";

			// Work authorisation / contact - all optional
			if (!string.IsNullOrWhiteSpace(m.VisaType)
				&& (m.VisaType.Trim().Length > 100 || HasControlChars(m.VisaType.Trim())))
				e["visaType"] = "Visa / Work Permit Type is invalid or longer than 100 characters.";

			if (!string.IsNullOrWhiteSpace(m.WorkVisaExpiryDate) && ParseDmy(m.WorkVisaExpiryDate) == null)
				e["workVisaExpiryDate"] = "Work Visa Expiry Date must be a valid date in DD/MM/YYYY format.";

			// Siemens ID card - mandatory; the month the ID was received is mandatory when the answer is Yes
			var siemens = m.HasSiemensIdCard?.Trim();
			if (siemens != "Yes" && siemens != "No")
				e["hasSiemensIdCard"] = "Please select Yes or No for Siemens ID Card.";
			else if (siemens == "Yes")
			{
				var received = ParseMonthYear(m.SiemensIdReceivedMonth);
				if (string.IsNullOrWhiteSpace(m.SiemensIdReceivedMonth))
					e["siemensIdReceivedMonth"] = "Please select the month the Siemens ID was received.";
				else if (received == null || received.Value > new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1))
					e["siemensIdReceivedMonth"] = "Siemens ID received month must be a valid month (MM/YYYY), not in the future.";
			}

			if (!string.IsNullOrWhiteSpace(m.WhatsAppNumber))
			{
				var raw = m.WhatsAppNumber.Trim();
				var digits = new string(raw.Where(char.IsDigit).ToArray());
				if (!raw.StartsWith("+") || !Regex.IsMatch(raw, @"^\+[0-9][0-9 \-]*$") || digits.Length < 8 || digits.Length > 15)
					e["whatsAppNumber"] = "WhatsApp Number must include the country code, e.g. +91 98765 43210.";
			}

			return e;
		}

		internal static void ValidateExpiryFields(EmployeeDetailsRequest model, Dictionary<string, string> errors, DateTime serverToday)
		{
			var issue = ParseDmy(model.PassportIssueDate);
			var expiry = ParseDmy(model.PassportExpiryDate);
			if (issue == null) errors["passportIssueDate"] = "Passport Issue Date is required and must be a valid DD/MM/YYYY date.";
			else if (issue.Value.Date > serverToday.Date) errors["passportIssueDate"] = "Passport Issue Date cannot be in the future.";
			if (expiry == null) errors["passportExpiryDate"] = "Passport Expiry Date is required and must be a valid DD/MM/YYYY date.";
			else if (issue != null && expiry.Value.Date <= issue.Value.Date) errors["passportExpiryDate"] = "Passport Expiry Date must be after Passport Issue Date.";
		}

		internal static string? ValidateCertifications(List<CertificationInput>? certifications)
		{
			if (certifications == null || certifications.Count == 0) return null;
			if (certifications.Count > 50) return "A maximum of 50 certifications is allowed per employee.";
			foreach (var item in certifications)
			{
				if (string.IsNullOrWhiteSpace(item.Name) || item.Name.Trim().Length > 150) return "Each certification needs a name of up to 150 characters.";
				if (ParseDmy(item.ExpiryDate) == null) return "Each certification needs a valid expiry date in DD/MM/YYYY format.";
				if (!string.IsNullOrWhiteSpace(item.Link) && (!Uri.TryCreate(item.Link.Trim(), UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) || item.Link.Trim().Length > 2048))
					return "Certification links must be valid HTTP or HTTPS URLs up to 2048 characters.";
			}
			return null;
		}

		internal static async Task SavePassportAndCertificationsAsync(ApplicationDbContext context, int submissionId, EmployeeDetailsRequest model, UploadedFile? document, bool replaceCertifications)
		{
			await context.Database.ExecuteSqlRawAsync(
				"UPDATE dbo.EmployeeDetailSubmissions SET PassportIssueDate=@IssueDate, PassportExpiryDate=@ExpiryDate WHERE SubmissionId=@Id",
				new SqlParameter("@IssueDate", SqlDbType.Date) { Value = ParseDmy(model.PassportIssueDate)!.Value.Date },
				new SqlParameter("@ExpiryDate", SqlDbType.Date) { Value = ParseDmy(model.PassportExpiryDate)!.Value.Date },
				new SqlParameter("@Id", submissionId));
			if (document != null)
				await context.Database.ExecuteSqlRawAsync(@"MERGE dbo.EmployeePassportDocuments AS t
				USING (SELECT @Id AS SubmissionId) AS s ON t.SubmissionId=s.SubmissionId
				WHEN MATCHED THEN UPDATE SET FileName=@Name, ContentType=@Type, FileData=@Data, UpdatedAt=SYSUTCDATETIME()
				WHEN NOT MATCHED THEN INSERT (SubmissionId,FileName,ContentType,FileData) VALUES (@Id,@Name,@Type,@Data);",
				new SqlParameter("@Id", submissionId), new SqlParameter("@Name", document.FileName), new SqlParameter("@Type", document.ContentType),
				new SqlParameter("@Data", SqlDbType.VarBinary, -1) { Value = document.Content });
			if (replaceCertifications)
			{
				await context.Database.ExecuteSqlRawAsync("DELETE FROM dbo.EmployeeCertifications WHERE SubmissionId=@Id", new SqlParameter("@Id", submissionId));
				foreach (var item in model.EmployeeCertifications ?? new List<CertificationInput>())
					await context.Database.ExecuteSqlRawAsync("INSERT dbo.EmployeeCertifications (SubmissionId,Name,Link,ExpiryDate) VALUES (@Id,@Name,@Link,@Expiry)",
						new SqlParameter("@Id", submissionId), new SqlParameter("@Name", item.Name.Trim()), DbParam("@Link", item.Link),
						new SqlParameter("@Expiry", SqlDbType.Date) { Value = ParseDmy(item.ExpiryDate)!.Value.Date });
			}
		}

		private static SqlParameter DbParam(string name, string? value) => new(name, string.IsNullOrWhiteSpace(value) ? DBNull.Value : value.Trim());

		private static bool IsStorageFull(Exception ex)
		{
			for (var e = ex; e != null; e = e.InnerException)
				if (e is SqlException sql && sql.Errors.Cast<SqlError>().Any(x => x.Number == 1101 || x.Number == 1105 || x.Number == 9002))
					return true;
			return false;
		}

		// DD/MM/YYYY -> date (null when blank / invalid)
		internal static DateTime? ParseDmy(string? value)
		{
			if (string.IsNullOrWhiteSpace(value)) return null;
			if (!DateTime.TryParseExact(value.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
				return null;
			return d.Year < 1900 || d.Year > 2100 ? null : d;
		}

		// MM/YYYY -> first day of that month (null when blank / invalid)
		internal static DateTime? ParseMonthYear(string? value)
		{
			if (string.IsNullOrWhiteSpace(value)) return null;
			if (!DateTime.TryParseExact(value.Trim(), "MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
				return null;
			return d.Year < 1990 ? null : d;
		}

		// Optional text -> NULL in the database when left blank
		internal static object DbOrNull(string? value) =>
			string.IsNullOrWhiteSpace(value) ? (object)DBNull.Value : value.Trim();

		// Optional text -> "-" in the email when left blank
		internal static string OrDash(string? value) =>
			string.IsNullOrWhiteSpace(value) ? "-" : value.Trim();

		internal sealed class UploadedFile
		{
			public string FileName { get; set; } = "";
			public string ContentType { get; set; } = "";
			public byte[] Content { get; set; } = Array.Empty<byte>();
		}

		// Validates extension, size and real file signature, then returns the bytes.
		// The stored content type is derived from the file signature, not from what the client claims.
		internal static async Task<UploadedFile> ReadFileAsync(IFormFile file, string label, string[] allowedExtensions, Dictionary<string, string> errors, string key)
		{
			if (file == null || file.Length == 0)
			{
				errors[key] = $"{label} is required.";
				return null;
			}
			if (file.Length > MaxFileBytes)
			{
				errors[key] = $"{label} must not exceed 5 MB.";
				return null;
			}

			var ext = Path.GetExtension(Path.GetFileName(file.FileName ?? "")).ToLowerInvariant();
			if (!allowedExtensions.Contains(ext))
			{
				errors[key] = $"{label} must be a {string.Join(", ", allowedExtensions.Select(x => x.TrimStart('.').ToUpperInvariant()))} file.";
				return null;
			}

			byte[] bytes;
			using (var ms = new MemoryStream())
			{
				await file.CopyToAsync(ms);
				bytes = ms.ToArray();
			}

			string detected = null;
			if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF) detected = "image/jpeg";
			else if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47) detected = "image/png";
			else if (bytes.Length >= 5 && bytes[0] == 0x25 && bytes[1] == 0x50 && bytes[2] == 0x44 && bytes[3] == 0x46 && bytes[4] == 0x2D) detected = "application/pdf";

			var allowedTypes = allowedExtensions.Select(x => x == ".pdf" ? "application/pdf" : x == ".png" ? "image/png" : "image/jpeg");
			if (detected == null || !allowedTypes.Contains(detected))
			{
				errors[key] = $"{label} is not a valid file.";
				return null;
			}

			// Keep a safe display name only (no path, no unusual characters)
			var baseName = Regex.Replace(Path.GetFileNameWithoutExtension(file.FileName ?? ""), @"[^\w\.\- ()]", "_");
			if (string.IsNullOrWhiteSpace(baseName)) baseName = key;
			if (baseName.Length > 200) baseName = baseName.Substring(0, 200);

			return new UploadedFile { FileName = baseName + ext, ContentType = detected, Content = bytes };
		}
	}
}
