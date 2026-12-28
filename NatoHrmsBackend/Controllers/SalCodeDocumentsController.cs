using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using NatoHrmsBackend.Data;
using System.Data;

namespace NatoHrmsBackend.Controllers;

[ApiController]
[Route("api/SalCodeDocuments")]
[Authorize(Roles = "Admin,Manager,TeamLead")]
public class SalCodeDocumentsController : ControllerBase
{
    private const long MaxDocumentBytes = 20 * 1024 * 1024;
    private readonly ApplicationDbContext _db;
    public SalCodeDocumentsController(ApplicationDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? search)
    {
        var rows = await _db.Database.SqlQueryRaw<SalCodeRow>("SELECT SalCodeId,Code,IsActive,CreatedAt,CreatedBy FROM dbo.SalCodes WHERE (@p0 IS NULL OR Code LIKE '%' + @p0 + '%') ORDER BY Code", search).ToListAsync();
        return Ok(rows);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        var code = await _db.Database.SqlQueryRaw<SalCodeRow>("SELECT SalCodeId,Code,IsActive,CreatedAt,CreatedBy FROM dbo.SalCodes WHERE SalCodeId=@p0", id).SingleOrDefaultAsync();
        if (code == null) return NotFound();
        var notes = await _db.Database.SqlQueryRaw<NoteRow>("SELECT NoteId,Note AS Text,CreatedAt,CreatedBy FROM dbo.SalCodeNotes WHERE SalCodeId=@p0 ORDER BY CreatedAt DESC", id).ToListAsync();
        var comments = await _db.Database.SqlQueryRaw<NoteRow>("SELECT CommentId AS NoteId,Comment AS Text,CreatedAt,CreatedBy FROM dbo.SalCodeComments WHERE SalCodeId=@p0 ORDER BY CreatedAt DESC", id).ToListAsync();
        var docs = await _db.Database.SqlQueryRaw<DocumentRow>("SELECT DocumentId,Title,FileName,ContentType,IsCritical,CreatedAt,CreatedBy FROM dbo.SalCodeDocuments WHERE SalCodeId=@p0 ORDER BY IsCritical DESC,Title", id).ToListAsync();
        var requirements = await _db.Database.SqlQueryRaw<RequirementRow>("SELECT RequirementId,Title,Details,IsCritical FROM dbo.SalCodeRequirements WHERE SalCodeId=@p0 ORDER BY IsCritical DESC,Title", id).ToListAsync();
        return Ok(new { code, notes, comments, documents = docs, requirements });
    }

    [HttpPost]
    [Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> Create([FromBody] CodeInput input)
    {
        var code = input.Code?.Trim();
        if (string.IsNullOrWhiteSpace(code) || code.Length > 50) return BadRequest(new { message = "SAL code is required (maximum 50 characters)." });
        try { await _db.Database.ExecuteSqlRawAsync("INSERT dbo.SalCodes(Code,CreatedBy) VALUES(@p0,@p1)", code, User.Identity?.Name ?? "unknown"); }
        catch (SqlException ex) when (ex.Number is 2601 or 2627) { return Conflict(new { message = "SAL code already exists." }); }
        return Ok(new { message = "SAL code created." });
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> Update(int id, [FromBody] CodeInput input)
    {
        var code = input.Code?.Trim();
        if (string.IsNullOrWhiteSpace(code) || code.Length > 50) return BadRequest(new { message = "SAL code is required." });
        var count = await _db.Database.ExecuteSqlRawAsync("UPDATE dbo.SalCodes SET Code=@p0,IsActive=@p1 WHERE SalCodeId=@p2", code, input.IsActive, id);
        return count == 0 ? NotFound() : Ok(new { message = "SAL code updated." });
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> Delete(int id)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync();
        await _db.Database.ExecuteSqlRawAsync("DELETE dbo.SalCodeDocuments WHERE SalCodeId=@p0", id);
        await _db.Database.ExecuteSqlRawAsync("DELETE dbo.SalCodeRequirements WHERE SalCodeId=@p0", id);
        await _db.Database.ExecuteSqlRawAsync("DELETE dbo.SalCodeComments WHERE SalCodeId=@p0", id);
        await _db.Database.ExecuteSqlRawAsync("DELETE dbo.SalCodeNotes WHERE SalCodeId=@p0", id);
        var count = await _db.Database.ExecuteSqlRawAsync("DELETE dbo.SalCodes WHERE SalCodeId=@p0", id);
        if (count == 0) return NotFound();
        await transaction.CommitAsync();
        return NoContent();
    }

    [HttpPost("{id:int}/Notes")]
    [Authorize(Roles = "Admin,Manager")]
    public Task<IActionResult> AddNote(int id, [FromBody] TextInput input) => AddText(id, "SalCodeNotes", "Note", input.Text);

    [HttpPost("{id:int}/Comments")]
    [Authorize(Roles = "Admin,Manager")]
    public Task<IActionResult> AddComment(int id, [FromBody] TextInput input) => AddText(id, "SalCodeComments", "Comment", input.Text);

    private async Task<IActionResult> AddText(int id, string table, string column, string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 2000) return BadRequest(new { message = "Text is required (maximum 2000 characters)." });
        var count = await _db.Database.ExecuteSqlRawAsync($"INSERT dbo.{table}(SalCodeId,{column},CreatedBy) SELECT SalCodeId,@p0,@p1 FROM dbo.SalCodes WHERE SalCodeId=@p2", text.Trim(), User.Identity?.Name ?? "unknown", id);
        return count == 0 ? NotFound() : Ok(new { message = "Saved." });
    }

    [HttpPost("{id:int}/Requirements")]
    [Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> AddRequirement(int id, [FromBody] RequirementInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Title) || input.Title.Length > 200) return BadRequest(new { message = "Requirement title is required." });
        var count = await _db.Database.ExecuteSqlRawAsync("INSERT dbo.SalCodeRequirements(SalCodeId,Title,Details,IsCritical,CreatedBy) SELECT SalCodeId,@p0,@p1,@p2,@p3 FROM dbo.SalCodes WHERE SalCodeId=@p4", input.Title.Trim(), (object?)input.Details ?? DBNull.Value, input.IsCritical, User.Identity?.Name ?? "unknown", id);
        return count == 0 ? NotFound() : Ok(new { message = "Requirement saved." });
    }

    [HttpPost("{id:int}/Documents")]
    [Authorize(Roles = "Admin,Manager")]
    [RequestSizeLimit(MaxDocumentBytes + 1024 * 1024)]
    public async Task<IActionResult> Upload(int id, [FromForm] string title, [FromForm] bool isCritical, [FromForm] IFormFile file)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Length > 200 || file == null || file.Length == 0 || file.Length > MaxDocumentBytes) return BadRequest(new { message = "Provide a title and a document up to 20 MB." });
        await using var stream = new MemoryStream(); await file.CopyToAsync(stream);
        var count = await _db.Database.ExecuteSqlRawAsync("INSERT dbo.SalCodeDocuments(SalCodeId,Title,FileName,ContentType,FileData,IsCritical,CreatedBy) SELECT SalCodeId,@p0,@p1,@p2,@p3,@p4,@p5 FROM dbo.SalCodes WHERE SalCodeId=@p6",
            title.Trim(), Path.GetFileName(file.FileName), file.ContentType ?? "application/octet-stream", new SqlParameter("@p3", SqlDbType.VarBinary, -1) { Value = stream.ToArray() }, isCritical, User.Identity?.Name ?? "unknown", id);
        return count == 0 ? NotFound() : Ok(new { message = "Document uploaded." });
    }

    [HttpGet("Documents/{documentId:long}/Download")]
    public async Task<IActionResult> Download(long documentId)
    {
        var rows = await _db.Database.SqlQueryRaw<FileRow>("SELECT FileName,ContentType,FileData FROM dbo.SalCodeDocuments WHERE DocumentId=@p0", documentId).SingleOrDefaultAsync();
        return rows == null ? NotFound() : File(rows.FileData, rows.ContentType, rows.FileName);
    }

    [HttpDelete("Documents/{documentId:long}")]
    [Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> DeleteDocument(long documentId)
    {
        var count = await _db.Database.ExecuteSqlRawAsync("DELETE dbo.SalCodeDocuments WHERE DocumentId=@p0", documentId);
        return count == 0 ? NotFound() : NoContent();
    }

    [HttpDelete("Notes/{noteId:long}")]
    [Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> DeleteNote(long noteId)
    {
        var count = await _db.Database.ExecuteSqlRawAsync("DELETE dbo.SalCodeNotes WHERE NoteId=@p0", noteId);
        return count == 0 ? NotFound() : NoContent();
    }

    [HttpDelete("Comments/{commentId:long}")]
    [Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> DeleteComment(long commentId)
    {
        var count = await _db.Database.ExecuteSqlRawAsync("DELETE dbo.SalCodeComments WHERE CommentId=@p0", commentId);
        return count == 0 ? NotFound() : NoContent();
    }

    [HttpDelete("Requirements/{requirementId:long}")]
    [Authorize(Roles = "Admin,Manager")]
    public async Task<IActionResult> DeleteRequirement(long requirementId)
    {
        var count = await _db.Database.ExecuteSqlRawAsync("DELETE dbo.SalCodeRequirements WHERE RequirementId=@p0", requirementId);
        return count == 0 ? NotFound() : NoContent();
    }

    public sealed record CodeInput(string? Code, bool IsActive = true);
    public sealed record TextInput(string? Text);
    public sealed record RequirementInput(string? Title, string? Details, bool IsCritical = false);
    public sealed class SalCodeRow { public int SalCodeId { get; set; } public string Code { get; set; } = ""; public bool IsActive { get; set; } public DateTime CreatedAt { get; set; } public string CreatedBy { get; set; } = ""; }
    public sealed class NoteRow { public long NoteId { get; set; } public string Text { get; set; } = ""; public DateTime CreatedAt { get; set; } public string CreatedBy { get; set; } = ""; }
    public sealed class DocumentRow { public long DocumentId { get; set; } public string Title { get; set; } = ""; public string FileName { get; set; } = ""; public string ContentType { get; set; } = ""; public bool IsCritical { get; set; } public DateTime CreatedAt { get; set; } public string CreatedBy { get; set; } = ""; }
    public sealed class RequirementRow { public long RequirementId { get; set; } public string Title { get; set; } = ""; public string? Details { get; set; } public bool IsCritical { get; set; } }
    public sealed class FileRow { public string FileName { get; set; } = ""; public string ContentType { get; set; } = ""; public byte[] FileData { get; set; } = Array.Empty<byte>(); }
}
