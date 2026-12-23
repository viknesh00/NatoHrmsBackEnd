using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NatoHrmsBackend.Data;
using NatoHrmsBackend.Models;
using NatoHrmsBackend.Services;
using System.Data;
using System.Text.RegularExpressions;

namespace NatoHrmsBackend.Controllers
{
	// Work status of the employees (SAL code, project manager, period, Active / Deactive)
	[Authorize]
	[ApiController]
	[Route("api/[controller]")]
	public class WorkStatusController : ControllerBase
	{
		private static readonly Regex SalRegex = new(@"^[A-Za-z0-9\-_/ ]{1,50}$", RegexOptions.Compiled);

		private readonly ApplicationDbContext _context;

		public WorkStatusController(ApplicationDbContext context)
		{
			_context = context;
		}

		// GET: api/WorkStatus/GetAll?submissionId=5
		[HttpGet("GetAll")]
		public async Task<IActionResult> GetAll([FromQuery] int? submissionId)
		{
			var rows = submissionId.HasValue
				? await _context.WorkStatusRows
					.FromSqlRaw("EXEC GetWorkStatus @SubmissionId = @p0", submissionId.Value)
					.AsNoTracking()
					.ToListAsync()
				: await _context.WorkStatusRows
					.FromSqlRaw("EXEC GetWorkStatus")
					.AsNoTracking()
					.ToListAsync();
			foreach (var row in rows)
				row.PassportNo = User.IsInRole("Admin") || User.IsInRole("Manager") ? MaskPassport(row.PassportNo) : null;

			return Ok(rows);
		}

		// GET: api/WorkStatus/Report?from=2026-01-01&to=2026-03-31   (Admin / Manager / Team Lead)
		// A record belongs to the period when it overlaps it: started on / before "to" and not ended before "from".
		// One date only = that single day.
		[HttpGet("Report")]
		[Authorize(Roles = "Admin,Manager,TeamLead")]   // everybody except Employee
		public async Task<IActionResult> Report([FromQuery] DateTime? from, [FromQuery] DateTime? to)
		{
			if (from.HasValue && to.HasValue && to.Value.Date < from.Value.Date)
				return BadRequest(new { message = "The end of the period cannot be before its start." });

			// a single date means that exact day
			if (from.HasValue && !to.HasValue) to = from;
			if (to.HasValue && !from.HasValue) from = to;

			var rows = await _context.WorkStatusRows
				.FromSqlRaw("EXEC GetWorkStatus @FromDate = @FromDate, @ToDate = @ToDate",
					new SqlParameter("@FromDate", SqlDbType.Date) { Value = (object?)from?.Date ?? DBNull.Value },
					new SqlParameter("@ToDate", SqlDbType.Date) { Value = (object?)to?.Date ?? DBNull.Value })
				.AsNoTracking()
				.ToListAsync();
			foreach (var row in rows) row.PassportNo = MaskPassport(row.PassportNo);

			return Ok(rows);
		}

		private static string? MaskPassport(string? value) => string.IsNullOrWhiteSpace(value)
			? null
			: "••••" + (value.Length > 4 ? value[^4..] : "");

		// GET: api/WorkStatus/PmList   - people who can be selected as PM (Admin / Manager / Team Lead users)
		[HttpGet("PmList")]
		public async Task<IActionResult> PmList()
		{
			var users = await _context.UserLists
				.FromSqlRaw("EXEC Get_All_Users @p0", HttpContext.User.Identity?.Name ?? "")
				.AsNoTracking()
				.ToListAsync();

			var pms = users
				.Where(u => u.AccessRole == "Admin" || u.AccessRole == "Manager" || u.AccessRole == "TeamLead")
				.Select(u => new { name = $"{u.FirstName} {u.LastName}".Trim(), email = u.Email })
				.Where(u => !string.IsNullOrWhiteSpace(u.name))
				.OrderBy(u => u.name)
				.ToList();

			return Ok(pms);
		}

		// GET: api/WorkStatus/Activities   - values of the Activity master for the dropdown
		[HttpGet("Activities")]
		public async Task<IActionResult> Activities()
		{
			var rows = await _context.ActivityRows
				.FromSqlRaw("EXEC GetActivities")
				.AsNoTracking()
				.ToListAsync();
			return Ok(rows);
		}

		// POST: api/WorkStatus/Activity   body: { "name": "Onboarding" }   - adds a new value to the master (or returns the existing one)
		// Admin / Manager only: a Team Lead can only select values that already exist
		[HttpPost("Activity")]
		[Authorize(Roles = "Admin,Manager")]
		public async Task<IActionResult> AddActivity([FromBody] ActivityRequest model)
		{
			var name = CleanActivity(model?.Name);
			if (name == null)
				return BadRequest(new { message = "Activity is required (maximum 100 characters)." });

			var rows = await _context.ActivityRows
				.FromSqlRaw("EXEC SaveActivity @p0, @p1", name, (object?)User.Identity?.Name ?? DBNull.Value)
				.AsNoTracking()
				.ToListAsync();

			return Ok(rows.FirstOrDefault());
		}

		// POST: api/WorkStatus/Activity/Delete   body: { "name": "Onboarding" }   - takes the value out of the dropdown (soft delete).
		// Work status records that already use it keep the text. Admin / Manager only.
		[HttpPost("Activity/Delete")]
		[Authorize(Roles = "Admin,Manager")]
		public async Task<IActionResult> DeleteActivity([FromBody] ActivityRequest model)
		{
			var name = CleanActivity(model?.Name);
			if (name == null)
				return BadRequest(new { message = "Activity is required." });

			await _context.Database.ExecuteSqlRawAsync("EXEC DeleteActivity @p0", name);
			return Ok(new { message = "Activity removed from the list." });
		}

		// GET: api/WorkStatus/Assets   - values of the Asset master for the dropdown
		[HttpGet("Assets")]
		public async Task<IActionResult> Assets()
		{
			var rows = await _context.AssetRows
				.FromSqlRaw("EXEC GetAssets")
				.AsNoTracking()
				.ToListAsync();
			return Ok(rows);
		}

		// POST: api/WorkStatus/Asset   body: { "name": "Laptop" }   - adds a new value to the master (or returns the existing one). Admin / Manager only.
		[HttpPost("Asset")]
		[Authorize(Roles = "Admin,Manager")]
		public async Task<IActionResult> AddAsset([FromBody] ActivityRequest model)
		{
			var name = CleanActivity(model?.Name);
			if (name == null)
				return BadRequest(new { message = "Asset is required (maximum 100 characters, no ';')." });

			var rows = await _context.AssetRows
				.FromSqlRaw("EXEC SaveAsset @p0, @p1", name, (object?)User.Identity?.Name ?? DBNull.Value)
				.AsNoTracking()
				.ToListAsync();

			return Ok(rows.FirstOrDefault());
		}

		// POST: api/WorkStatus/Asset/Delete   body: { "name": "Laptop" }   - takes the value out of the dropdown (soft delete).
		// Work status records that already use it keep the text. Admin / Manager only.
		[HttpPost("Asset/Delete")]
		[Authorize(Roles = "Admin,Manager")]
		public async Task<IActionResult> DeleteAsset([FromBody] ActivityRequest model)
		{
			var name = CleanActivity(model?.Name);
			if (name == null)
				return BadRequest(new { message = "Asset is required." });

			await _context.Database.ExecuteSqlRawAsync("EXEC DeleteAsset @p0", name);
			return Ok(new { message = "Asset removed from the list." });
		}

		// cleans a multi-select list: trims, drops empty and case-insensitive duplicates; null when a value is invalid
		private static List<string>? CleanList(IEnumerable<string>? values)
		{
			var result = new List<string>();
			foreach (var raw in values ?? Enumerable.Empty<string>())
			{
				if (string.IsNullOrWhiteSpace(raw)) continue;
				var clean = CleanActivity(raw);
				if (clean == null) return null;
				if (!result.Any(n => string.Equals(n, clean, StringComparison.OrdinalIgnoreCase))) result.Add(clean);
			}
			return result;
		}

		// trims, collapses inner spaces, rejects empty / too long / control characters
		private static string? CleanActivity(string? value)
		{
			var v = Regex.Replace(value ?? "", @"\s+", " ").Trim();
			if (v.Length == 0 || v.Length > 100 || v.Any(char.IsControl) || v.Contains(';')) return null;
			return v;
		}

		// POST: api/WorkStatus/Save   - Write permission creates, Edit permission modifies
		[HttpPost("Save")]
		public async Task<IActionResult> Save([FromBody] WorkStatusRequest model)
		{
			if (model == null) return BadRequest(new { message = "Invalid request." });

			// Employee: view only. Team Lead: can add and modify. Admin / Manager: can also delete.
			var role = User.Claims.FirstOrDefault(c => c.Type == System.Security.Claims.ClaimTypes.Role)?.Value;
			bool isEdit = model.WorkStatusId.HasValue && model.WorkStatusId.Value > 0;
			bool isAdminOrManager = role == "Admin" || role == "Manager";
			if (!(isAdminOrManager || role == "TeamLead"))
				return StatusCode(403, new { message = "You are not allowed to add or modify work status records." });

			// ---------- validation ----------
			var errors = new Dictionary<string, string>();

			if (model.SubmissionId <= 0 || !await _context.EmployeeDetailSubmissions.AnyAsync(s => s.SubmissionId == model.SubmissionId && !s.IsDeleted))
				errors["submissionId"] = "Please select a valid employee.";

			var sal = EmployeeDetailsController.NormalizeSal(model.SALCode);      // several codes separated by commas
			if (string.IsNullOrEmpty(sal)) errors["salCode"] = "SAL Code is required.";
			else if (EmployeeDetailsController.SalError(sal) is string salErr) errors["salCode"] = salErr;

			var pm = model.PMName?.Trim();
			if (string.IsNullOrEmpty(pm)) errors["pmName"] = "PM Name is required.";
			else if (pm.Length > 150 || pm.Any(char.IsControl)) errors["pmName"] = "PM Name is invalid.";

			if (!model.StartDate.HasValue) errors["startDate"] = "Start Date is required.";
			if (model.StartDate.HasValue && model.EndDate.HasValue && model.EndDate.Value.Date < model.StartDate.Value.Date)
				errors["endDate"] = "End Date cannot be before Start Date.";

			var status = model.WorkStatus?.Trim();
			if (status != "Active" && status != "Deactive") errors["workStatus"] = "Work Status must be Active or Deactive.";

			var comments = model.Comments?.Trim();
			if (!string.IsNullOrEmpty(comments) && comments.Length > 1000) errors["comments"] = "Comments can have up to 1000 characters.";

			// several assets / activities are stored in one column each, separated by "; "
			string? asset = null, activity = null;
			var assetList = CleanList(model.Assets);
			if (assetList == null) errors["asset"] = "Each asset can have up to 100 characters and cannot contain ';'.";
			else if (assetList.Count > 0)
			{
				asset = string.Join("; ", assetList);
				if (asset.Length > 500) errors["asset"] = "Too many assets selected (maximum 500 characters in total).";
			}

			var activityList = CleanList(model.Activities);
			if (activityList == null) errors["activity"] = "Each activity can have up to 100 characters and cannot contain ';'.";
			else if (activityList.Count > 0)
			{
				activity = string.Join("; ", activityList);
				if (activity.Length > 500) errors["activity"] = "Too many activities selected (maximum 500 characters in total).";
			}

			// only Admin / Manager can create new Asset / Activity values; a Team Lead picks from the existing list
			if (errors.Count == 0 && !isAdminOrManager)
			{
				if (assetList!.Count > 0)
				{
					var known = (await _context.AssetRows.FromSqlRaw("EXEC GetAssets").AsNoTracking().ToListAsync()).Select(a => a.AssetName);
					if (assetList.Any(a => !known.Contains(a, StringComparer.OrdinalIgnoreCase)))
						errors["asset"] = "You can only select assets that are already in the list.";
				}
				if (activityList!.Count > 0)
				{
					var known = (await _context.ActivityRows.FromSqlRaw("EXEC GetActivities").AsNoTracking().ToListAsync()).Select(a => a.ActivityName);
					if (activityList.Any(a => !known.Contains(a, StringComparer.OrdinalIgnoreCase)))
						errors["activity"] = "You can only select activities that are already in the list.";
				}
			}

			if (errors.Count > 0)
				return BadRequest(new { message = errors.First().Value, errors });

			// Work periods are inclusive. An unknown end date remains open-ended, so
			// it blocks any later overlapping assignment until management sets an end date.
			var existingAssignments = await _context.WorkStatusRows.FromSqlRaw("EXEC GetWorkStatus")
				.AsNoTracking().ToListAsync();
			var requestedStart = model.StartDate!.Value.Date;
			var requestedEnd = model.EndDate?.Date ?? DateTime.MaxValue.Date;
			var conflict = existingAssignments.Any(a => a.SubmissionId == model.SubmissionId
				&& a.WorkStatus.Equals("Active", StringComparison.OrdinalIgnoreCase)
				&& a.WorkStatusId != model.WorkStatusId
				&& a.StartDate.Date <= requestedEnd
				&& (a.EndDate?.Date ?? DateTime.MaxValue.Date) >= requestedStart);
			if (conflict)
				return Conflict(new { message = "This employee already has an active assignment during the requested dates. Choose dates outside that period or update the existing assignment end date." });

			if (isEdit)
			{
				var current = await _context.WorkStatusRows
					.FromSqlRaw("EXEC GetWorkStatus @WorkStatusId = @p0", model.WorkStatusId!.Value)
					.AsNoTracking()
					.ToListAsync();
				if (current.Count == 0)
					return NotFound(new { message = "Work status record not found." });
			}

			await _context.Database.ExecuteSqlRawAsync(
				"EXEC SaveWorkStatus @WorkStatusId, @SubmissionId, @SALCode, @PMName, @PMEmail, @StartDate, @EndDate, @WorkStatus, @Asset, @Comments, @Activity, @User",
				new SqlParameter("@WorkStatusId", SqlDbType.Int) { Value = isEdit ? (object)model.WorkStatusId!.Value : DBNull.Value },
				new SqlParameter("@SubmissionId", model.SubmissionId),
				new SqlParameter("@SALCode", sal),
				new SqlParameter("@PMName", pm),
				new SqlParameter("@PMEmail", EmployeeDetailsController.DbOrNull(model.PMEmail)),
				new SqlParameter("@StartDate", SqlDbType.Date) { Value = model.StartDate!.Value.Date },
				new SqlParameter("@EndDate", SqlDbType.Date) { Value = (object?)model.EndDate?.Date ?? DBNull.Value },
				new SqlParameter("@WorkStatus", status),
				new SqlParameter("@Asset", EmployeeDetailsController.DbOrNull(asset)),
				new SqlParameter("@Comments", EmployeeDetailsController.DbOrNull(comments)),
				new SqlParameter("@Activity", EmployeeDetailsController.DbOrNull(activity)),
				new SqlParameter("@User", (object?)User.Identity?.Name ?? DBNull.Value));

			return Ok(new { message = isEdit ? "Work status updated." : "Work status added." });
		}

		// POST: api/WorkStatus/Delete   body: [1,2]   (soft delete - needs Edit permission)
		[HttpPost("Delete")]
		[Authorize(Roles = "Admin,Manager")]
		public async Task<IActionResult> Delete([FromBody] int[] ids)
		{
			if (ids == null || ids.Length == 0)
				return BadRequest(new { message = "No records selected." });

			await _context.Database.ExecuteSqlRawAsync(
				"EXEC DeleteWorkStatus @p0, @p1",
				string.Join(",", ids.Distinct()),
				(object?)User.Identity?.Name ?? DBNull.Value);

			return Ok(new { message = "Deleted successfully." });
		}
	}
}
