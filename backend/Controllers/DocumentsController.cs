using System.Net;
using System.Security.Cryptography;
using IrajeInsight.Api.Services.Documents;
using Microsoft.AspNetCore.Mvc;

namespace IrajeInsight.Api.Controllers;

[ApiController]
[Route("api/documents")]
public sealed class DocumentsController(DocumentSearch documents) : ControllerBase
{
    private bool Local() { var ip=HttpContext.Connection.RemoteIpAddress; return ip is not null && IPAddress.IsLoopback(ip.IsIPv4MappedToIPv6?ip.MapToIPv4():ip); }
    [HttpGet]
    public IActionResult List()
    {
        if (!Local()) return NotFound();
        try { var index=documents.Load(); return Ok(new { count=index.Documents.Length, documents=index.Documents.Select(DocumentSearch.PublicDocument) }); }
        catch (Exception ex) when(ex is IOException or System.Text.Json.JsonException or InvalidOperationException) { return StatusCode(503,new { message="Document index unavailable. Run the indexing script." }); }
    }
    [HttpGet("{id:int}/preview")]
    public IActionResult Preview(int id)
    {
        if (!Local()) return NotFound();
        try
        {
            var index=documents.Load();
            var doc=index.Documents.SingleOrDefault(d=>d.Id==id);
            if (doc is null) return NotFound();
            var chunks=index.Chunks.Where(c=>c.DocumentId==id).Take(13).ToArray();
            return Ok(new { document=DocumentSearch.PublicDocument(doc), indexedPreview=true,
                truncated=chunks.Length>12 || chunks.Take(12).Any(c=>c.Text.Length>6000),
                evidence=chunks.Take(12).Select(c=>new { c.Key,c.Locator,text=c.Text[..Math.Min(c.Text.Length,6000)] }) });
        }
        catch (Exception ex) when(ex is IOException or System.Text.Json.JsonException or InvalidOperationException)
        { return StatusCode(503,new { message="Indexed document preview unavailable." }); }
    }
    [HttpGet("{id:int}/download")]
    public IActionResult Download(int id)
    {
        if(!Local()) return NotFound();
        try
        {
            var doc=documents.Load().Documents.SingleOrDefault(d=>d.Id==id);
            if(doc is null) return NotFound();
            var path=documents.SafePath(doc);
            // Serve the exact indexed version, not silently changed content.
            var bytes=System.IO.File.ReadAllBytes(path);
            if(!Convert.ToHexString(SHA256.HashData(bytes)).Equals(doc.Sha256,StringComparison.OrdinalIgnoreCase)) return Conflict(new { message="Document changed. Rebuild the index." });
            string type=doc.Kind switch { "pdf"=>"application/pdf", "docx"=>"application/vnd.openxmlformats-officedocument.wordprocessingml.document", "xlsx"=>"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", _=>"text/plain" };
            return File(bytes,type,Path.GetFileName(path));
        }
        catch (Exception ex) when(ex is IOException or System.Text.Json.JsonException or InvalidOperationException) { return StatusCode(503,new { message="Document unavailable." }); }
    }
}
