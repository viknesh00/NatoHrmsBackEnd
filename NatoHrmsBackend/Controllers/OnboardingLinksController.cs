using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NatoHrmsBackend.Data;
using System.Text;

namespace NatoHrmsBackend.Controllers;

[ApiController]
[Route("api/OnboardingLinks")]
[Authorize(Roles = "Admin,Manager")]
public class OnboardingLinksController : ControllerBase
{
    private static readonly HashSet<string> AllowedFormOrigins = new(StringComparer.OrdinalIgnoreCase)
    {
        "https://natoboticshrms.netlify.app",
        "http://localhost:3000",
        "https://natoboticshrms.vercel.app"
    };
    private readonly ApplicationDbContext _db;
    private readonly IConfiguration _config;
    public OnboardingLinksController(ApplicationDbContext db, IConfiguration config) { _db = db; _config = config; }

    public sealed record GenerateRequest(int Count = 1, int ValidHours = 24);

    [HttpPost("Generate")]
    public async Task<IActionResult> Generate([FromBody] GenerateRequest request)
    {
        if (request.Count is < 1 or > 500) return BadRequest(new { message = "Count must be between 1 and 500." });
        if (request.ValidHours is < 1 or > 720) return BadRequest(new { message = "Validity must be between 1 and 720 hours." });
        await _db.Database.ExecuteSqlRawAsync("DELETE FROM dbo.EmployeeOnboardingLinks WHERE ExpiresAt <= SYSUTCDATETIME() AND UsedAt IS NULL");
        var baseUrl = ResolvePublicFormUrl();
        var links = new List<object>();
        var expires = DateTime.UtcNow.AddHours(request.ValidHours);
        for (var i = 0; i < request.Count; i++)
        {
            var token = Guid.NewGuid();
            await _db.Database.ExecuteSqlRawAsync("INSERT dbo.EmployeeOnboardingLinks(Token, CreatedAt, ExpiresAt, CreatedBy) VALUES (@p0, SYSUTCDATETIME(), @p1, @p2)", token, expires, User.Identity?.Name ?? "unknown");
            links.Add(new { token, url = $"{baseUrl.TrimEnd('/')}?token={token:D}", expiresAt = expires, status = "Active" });
        }
        return Ok(links);
    }

    [HttpGet]
    public async Task<IActionResult> List()
    {
        var rows = await _db.Database.SqlQueryRaw<LinkRow>(@"SELECT Token, CreatedAt, ExpiresAt, UsedAt,
            CASE WHEN UsedAt IS NOT NULL THEN 'Used' WHEN ExpiresAt <= SYSUTCDATETIME() THEN 'Expired' ELSE 'Active' END AS Status
            FROM dbo.EmployeeOnboardingLinks ORDER BY CreatedAt DESC").ToListAsync();
        var baseUrl = ResolvePublicFormUrl();
        return Ok(rows.Select(x => new { x.Token, url = $"{baseUrl}?token={x.Token:D}", x.CreatedAt, x.ExpiresAt, x.UsedAt, x.Status }));
    }

    [HttpGet("Download")]
    public async Task<IActionResult> Download()
    {
        var rows = await _db.Database.SqlQueryRaw<LinkRow>(@"SELECT Token, CreatedAt, ExpiresAt, UsedAt,
            CASE WHEN UsedAt IS NOT NULL THEN 'Used' WHEN ExpiresAt <= SYSUTCDATETIME() THEN 'Expired' ELSE 'Active' END AS Status
            FROM dbo.EmployeeOnboardingLinks ORDER BY CreatedAt DESC").ToListAsync();
        var baseUrl = ResolvePublicFormUrl();
        var csv = new StringBuilder("Token,URL,CreatedAt,ExpiresAt,UsedAt,Status\r\n");
        foreach (var x in rows) csv.AppendLine($"{x.Token},\"{baseUrl}?token={x.Token:D}\",{x.CreatedAt:O},{x.ExpiresAt:O},{x.UsedAt:O},{x.Status}");
        return File(Encoding.UTF8.GetBytes(csv.ToString()), "text/csv", "employee-onboarding-links.csv");
    }

    public sealed class LinkRow { public Guid Token { get; set; } public DateTime CreatedAt { get; set; } public DateTime ExpiresAt { get; set; } public DateTime? UsedAt { get; set; } public string Status { get; set; } = ""; }

    private string ResolvePublicFormUrl()
    {
        var configured = _config["EmployeeDetailsForm:PublicFormUrl"]?.Trim();
        if (!string.IsNullOrWhiteSpace(configured)) return configured.TrimEnd('/');

        // The UI can run on more than one approved host. Use its origin only
        // when it is one of the same origins allowed by the API CORS policy.
        var requestOrigin = Request.Headers.Origin.FirstOrDefault()?.TrimEnd('/');
        if (requestOrigin != null && AllowedFormOrigins.Contains(requestOrigin))
            return $"{requestOrigin}/employee-details";

        // Production-safe fallback for non-browser callers, such as link downloads.
        return "https://natoboticshrms.netlify.app/employee-details";
    }
}
