using Law.Application.Library;
using Microsoft.AspNetCore.Mvc;

namespace Law.Api.Controllers;

[ApiController]
[Route("api/documents")]
public sealed class DocumentsController(DocumentService documents) : ControllerBase
{
    [HttpGet(Name = "ListLegalDocuments")]
    public async Task<ActionResult<PagedResponse<DocumentListItemDto>>> GetDocuments(
        [FromQuery] string? country = null,
        [FromQuery] Guid? topic = null,
        [FromQuery] int page = Pagination.DefaultPage,
        [FromQuery] int pageSize = Pagination.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        return Ok(await documents.GetDocumentsAsync(country, topic, page, pageSize, cancellationToken));
    }

    [HttpGet("{id:guid}", Name = "GetLegalDocumentRevision")]
    public async Task<ActionResult<DocumentDetailsDto>> GetDocumentById(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var document = await documents.GetDocumentByIdAsync(id, cancellationToken);
        return document is null ? NotFound() : Ok(document);
    }
}
