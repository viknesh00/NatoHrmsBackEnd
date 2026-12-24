using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NatoHrmsBackend.Data;
using System.Data;

namespace NatoHrmsBackend.Controllers;

[ApiController]
[Route("api/EmployeeRates")]
[Authorize(Roles = "Admin,Manager")]
public class EmployeeRatesController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    public EmployeeRatesController(ApplicationDbContext db) => _db = db;

    public sealed record RateInput(int SubmissionId, decimal OneHour, decimal FourHours, decimal EightHours, decimal ExtraHour, decimal Weekend, string? Notes);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? submissionId)
    {
        var sql = "SELECT RateId,SubmissionId,Currency,OneHour,FourHours,EightHours,ExtraHour,Weekend,Notes,CreatedAt,CreatedBy FROM dbo.EmployeeRates WHERE (@p0 IS NULL OR SubmissionId=@p0) ORDER BY CreatedAt DESC";
        return Ok(await _db.Database.SqlQueryRaw<RateRow>(sql, submissionId).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] RateInput input)
    {
        if (input.SubmissionId <= 0 || new[] { input.OneHour, input.FourHours, input.EightHours, input.ExtraHour, input.Weekend }.Any(x => x < 0))
            return BadRequest(new { message = "Employee and all EUR rate values (including zero) are required." });
        var exists = await _db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM dbo.EmployeeDetailSubmissions WHERE SubmissionId=@p0 AND IsDeleted=0", input.SubmissionId).SingleAsync();
        if (exists == 0) return NotFound(new { message = "Employee was not found." });
        await _db.Database.ExecuteSqlRawAsync(
            "INSERT dbo.EmployeeRates(SubmissionId,Currency,OneHour,FourHours,EightHours,ExtraHour,Weekend,Notes,CreatedBy) VALUES(@SubmissionId,'EUR',@OneHour,@FourHours,@EightHours,@ExtraHour,@Weekend,@Notes,@CreatedBy)",
            new SqlParameter("@SubmissionId", SqlDbType.Int) { Value = input.SubmissionId },
            MoneyParameter("@OneHour", input.OneHour), MoneyParameter("@FourHours", input.FourHours), MoneyParameter("@EightHours", input.EightHours),
            MoneyParameter("@ExtraHour", input.ExtraHour), MoneyParameter("@Weekend", input.Weekend), NotesParameter(input.Notes),
            new SqlParameter("@CreatedBy", SqlDbType.NVarChar, 256) { Value = User.Identity?.Name ?? "unknown" });
        return Ok(new { message = "Internal EUR rates saved." });
    }

    [HttpPut("{rateId:long}")]
    public async Task<IActionResult> Update(long rateId, [FromBody] RateInput input)
    {
        if (input.SubmissionId <= 0 || new[] { input.OneHour, input.FourHours, input.EightHours, input.ExtraHour, input.Weekend }.Any(x => x < 0))
            return BadRequest(new { message = "Employee and all EUR rate values (including zero) are required." });
        var exists = await _db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM dbo.EmployeeDetailSubmissions WHERE SubmissionId=@p0 AND IsDeleted=0", input.SubmissionId).SingleAsync();
        if (exists == 0) return NotFound(new { message = "Employee was not found." });
        var count = await _db.Database.ExecuteSqlRawAsync(
            "UPDATE dbo.EmployeeRates SET SubmissionId=@SubmissionId,Currency='EUR',OneHour=@OneHour,FourHours=@FourHours,EightHours=@EightHours,ExtraHour=@ExtraHour,Weekend=@Weekend,Notes=@Notes WHERE RateId=@RateId",
            new SqlParameter("@SubmissionId", SqlDbType.Int) { Value = input.SubmissionId },
            MoneyParameter("@OneHour", input.OneHour), MoneyParameter("@FourHours", input.FourHours), MoneyParameter("@EightHours", input.EightHours),
            MoneyParameter("@ExtraHour", input.ExtraHour), MoneyParameter("@Weekend", input.Weekend), NotesParameter(input.Notes),
            new SqlParameter("@RateId", SqlDbType.BigInt) { Value = rateId });
        return count == 0 ? NotFound() : Ok(new { message = "Internal EUR rates updated." });
    }

    [HttpDelete("{rateId:long}")]
    public async Task<IActionResult> Delete(long rateId)
    {
        var count = await _db.Database.ExecuteSqlRawAsync("DELETE dbo.EmployeeRates WHERE RateId=@p0", rateId);
        return count == 0 ? NotFound() : NoContent();
    }

    public sealed class RateRow
    {
        public long RateId { get; set; } public int SubmissionId { get; set; } public string Currency { get; set; } = "EUR";
        public decimal OneHour { get; set; } public decimal FourHours { get; set; } public decimal EightHours { get; set; }
        public decimal ExtraHour { get; set; } public decimal Weekend { get; set; } public string? Notes { get; set; }
        public DateTime CreatedAt { get; set; } public string CreatedBy { get; set; } = "";
    }

    private static SqlParameter MoneyParameter(string name, decimal value) => new(name, SqlDbType.Decimal)
    {
        Precision = 12,
        Scale = 2,
        Value = value
    };

    private static SqlParameter NotesParameter(string? value) => new("@Notes", SqlDbType.NVarChar, 500)
    {
        Value = string.IsNullOrWhiteSpace(value) ? DBNull.Value : value.Trim()
    };
}
