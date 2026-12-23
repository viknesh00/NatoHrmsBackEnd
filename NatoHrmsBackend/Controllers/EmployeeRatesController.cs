using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NatoHrmsBackend.Data;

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
        await _db.Database.ExecuteSqlRawAsync("INSERT dbo.EmployeeRates(SubmissionId,Currency,OneHour,FourHours,EightHours,ExtraHour,Weekend,Notes,CreatedBy) VALUES(@p0,'EUR',@p1,@p2,@p3,@p4,@p5,@p6,@p7)", input.SubmissionId, input.OneHour, input.FourHours, input.EightHours, input.ExtraHour, input.Weekend, (object?)input.Notes ?? DBNull.Value, User.Identity?.Name ?? "unknown");
        return Ok(new { message = "Internal EUR rates saved." });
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
}
