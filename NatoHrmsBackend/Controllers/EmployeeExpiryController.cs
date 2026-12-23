using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using NatoHrmsBackend.Data;
using NatoHrmsBackend.Models;

namespace NatoHrmsBackend.Controllers
{
	[Authorize(Roles = "Admin,Manager")]
	[ApiController]
	[Route("api/EmployeeExpiry")]
	public class EmployeeExpiryController : ControllerBase
	{
		private readonly ApplicationDbContext _context;
		public EmployeeExpiryController(ApplicationDbContext context) => _context = context;

		[HttpGet("Dashboard")]
		public async Task<IActionResult> Dashboard()
		{
			const string rowsSql = @"SELECT s.SubmissionId,s.FirstName,s.LastName,
				CASE WHEN LEN(s.PassportNo)>4 THEN CONCAT('••••',RIGHT(s.PassportNo,4)) ELSE '••••' END AS PassportNo,
				s.PassportExpiryDate,CAST(NULL AS int) AS CertificationId,CAST(NULL AS nvarchar(150)) AS CertificationName,
				CAST(NULL AS nvarchar(2048)) AS CertificationLink,CAST(NULL AS date) AS CertificationExpiryDate,
				DATEDIFF(day,CONVERT(date,SYSDATETIME()),s.PassportExpiryDate) AS DaysRemaining,'Passport' AS ItemType
				FROM dbo.EmployeeDetailSubmissions s
				WHERE s.IsDeleted=0 AND s.PassportExpiryDate IS NOT NULL AND s.PassportExpiryDate<=DATEADD(day,15,CONVERT(date,SYSDATETIME()))
				UNION ALL
				SELECT s.SubmissionId,s.FirstName,s.LastName,CAST(NULL AS nvarchar(32)) AS PassportNo,CAST(NULL AS date) AS PassportExpiryDate,
				c.CertificationId,c.Name AS CertificationName,c.Link AS CertificationLink,c.ExpiryDate AS CertificationExpiryDate,
				DATEDIFF(day,CONVERT(date,SYSDATETIME()),c.ExpiryDate) AS DaysRemaining,'Certification' AS ItemType
				FROM dbo.EmployeeCertifications c JOIN dbo.EmployeeDetailSubmissions s ON s.SubmissionId=c.SubmissionId
				WHERE s.IsDeleted=0 AND c.ExpiryDate<=DATEADD(day,15,CONVERT(date,SYSDATETIME()))";
			var rows = await _context.EmployeeExpiryRows.FromSqlRaw(rowsSql).AsNoTracking().ToListAsync();

			// Each (kind, record, expiry) event is stored once. A renewed or removed record
			// retires the old event, and the new expiry gets its own idempotent event.
			await _context.Database.ExecuteSqlRawAsync(@"UPDATE n SET IsActive=0,UpdatedAt=SYSUTCDATETIME()
				FROM dbo.EmployeeExpiryNotifications n
				WHERE n.IsActive=1 AND NOT EXISTS (
					SELECT 1 FROM (
						SELECT 'Passport' ItemType,s.SubmissionId ItemId,s.PassportExpiryDate ExpiryDate FROM dbo.EmployeeDetailSubmissions s WHERE s.IsDeleted=0 AND s.PassportExpiryDate IS NOT NULL AND s.PassportExpiryDate<=DATEADD(day,15,CONVERT(date,SYSDATETIME()))
						UNION ALL
						SELECT 'Certification',c.CertificationId,c.ExpiryDate FROM dbo.EmployeeCertifications c JOIN dbo.EmployeeDetailSubmissions s ON s.SubmissionId=c.SubmissionId WHERE s.IsDeleted=0 AND c.ExpiryDate<=DATEADD(day,15,CONVERT(date,SYSDATETIME()))
					) x WHERE x.ItemType=n.ItemType AND x.ItemId=n.ItemId AND x.ExpiryDate=n.ExpiryDate);
				INSERT dbo.EmployeeExpiryNotifications (SubmissionId,ItemType,ItemId,ExpiryDate,IsActive)
				SELECT s.SubmissionId,'Passport',s.SubmissionId,s.PassportExpiryDate,1 FROM dbo.EmployeeDetailSubmissions s
				WHERE s.IsDeleted=0 AND s.PassportExpiryDate IS NOT NULL AND s.PassportExpiryDate<=DATEADD(day,15,CONVERT(date,SYSDATETIME()))
				AND NOT EXISTS (SELECT 1 FROM dbo.EmployeeExpiryNotifications n WITH (UPDLOCK,HOLDLOCK) WHERE n.ItemType='Passport' AND n.ItemId=s.SubmissionId AND n.ExpiryDate=s.PassportExpiryDate)
				UNION ALL
				SELECT s.SubmissionId,'Certification',c.CertificationId,c.ExpiryDate,1 FROM dbo.EmployeeCertifications c JOIN dbo.EmployeeDetailSubmissions s ON s.SubmissionId=c.SubmissionId
				WHERE s.IsDeleted=0 AND c.ExpiryDate<=DATEADD(day,15,CONVERT(date,SYSDATETIME()))
				AND NOT EXISTS (SELECT 1 FROM dbo.EmployeeExpiryNotifications n WITH (UPDLOCK,HOLDLOCK) WHERE n.ItemType='Certification' AND n.ItemId=c.CertificationId AND n.ExpiryDate=c.ExpiryDate);");

			return Ok(new
			{
				referenceDate = await _context.Database.SqlQueryRaw<DateTime>("SELECT CONVERT(date,SYSDATETIME()) AS Value").FirstAsync(),
				passportCount = rows.Where(r => r.ItemType == "Passport").Select(r => r.SubmissionId).Distinct().Count(),
				certificationCount = rows.Count(r => r.ItemType == "Certification"),
				items = rows.Select(r => new
				{
					r.ItemType, r.SubmissionId, r.FirstName, r.LastName, r.PassportNo, r.PassportExpiryDate,
					r.CertificationId, r.CertificationName, r.CertificationLink, r.CertificationExpiryDate, r.DaysRemaining,
					profileLink = $"/onboarding/edit/{r.SubmissionId}"
				}),
				notificationCount = rows.Count
			});
		}

		[HttpGet("Certifications")]
		public async Task<IActionResult> Certifications([FromQuery] string? search, [FromQuery] DateTime? expiryFrom, [FromQuery] DateTime? expiryTo, [FromQuery] string? status, [FromQuery] string? workStatus)
		{
			if (expiryFrom.HasValue && expiryTo.HasValue && expiryTo.Value.Date < expiryFrom.Value.Date)
				return BadRequest(new { message = "Expiry end date cannot be before its start date." });
			var rows = await _context.EmployeeCertifications.FromSqlRaw(@"SELECT c.CertificationId,c.SubmissionId,c.Name,c.Link,c.ExpiryDate,
				DATEDIFF(day,CONVERT(date,SYSDATETIME()),c.ExpiryDate) AS DaysRemaining,
				CASE WHEN c.ExpiryDate<CONVERT(date,SYSDATETIME()) THEN 'Expired' WHEN DATEDIFF(day,CONVERT(date,SYSDATETIME()),c.ExpiryDate)<=15 THEN 'Expiring Soon' ELSE 'Valid' END AS Status
				FROM dbo.EmployeeCertifications c JOIN dbo.EmployeeDetailSubmissions s ON s.SubmissionId=c.SubmissionId WHERE s.IsDeleted=0 ORDER BY c.Name,c.ExpiryDate")
				.AsNoTracking().ToListAsync();
			var filtered = rows.AsEnumerable();
			if (!string.IsNullOrWhiteSpace(search))
				filtered = filtered.Where(r => r.Name.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) || (r.Link?.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase) ?? false));
			if (expiryFrom.HasValue) filtered = filtered.Where(r => r.ExpiryDate.Date >= expiryFrom.Value.Date);
			if (expiryTo.HasValue) filtered = filtered.Where(r => r.ExpiryDate.Date <= expiryTo.Value.Date);
			if (!string.IsNullOrWhiteSpace(status)) filtered = filtered.Where(r => r.Status.Equals(status.Trim(), StringComparison.OrdinalIgnoreCase));
			if (!string.IsNullOrWhiteSpace(workStatus))
			{
				var employees = await _context.WorkStatusRows.FromSqlRaw("EXEC GetWorkStatus").AsNoTracking().ToListAsync();
				var ids = employees.Where(e => e.WorkStatus.Equals(workStatus.Trim(), StringComparison.OrdinalIgnoreCase)).Select(e => e.SubmissionId).ToHashSet();
				filtered = filtered.Where(r => ids.Contains(r.SubmissionId));
			}
			return Ok(filtered.ToList());
		}
	}
}
