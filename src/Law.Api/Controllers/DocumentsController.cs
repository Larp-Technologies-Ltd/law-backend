using Law.Application.Library;
using Law.Api.Contracts;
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
        [FromQuery] string? language = null,
        CancellationToken cancellationToken = default)
    {
        if (Request.SelectLanguage(language, out var code) is { } invalidLanguage)
            return BadRequest(invalidLanguage.ToApiError(code));
        if (Pagination.TryCreate(page, pageSize, out var pagination) is { } invalidPage)
            return BadRequest(invalidPage.ToApiError(code));
        if (DocumentFilter.TryCreate(country, topic, out var filter) is { } error)
            return BadRequest(error.ToApiError(code));
        var result = await documents.GetDocumentsAsync(filter!, pagination!, cancellationToken);
        return Ok(result with { Items = result.Items.Select(d => d with
            { Country = d.Country.Localize(code), Topic = d.Topic.Localize(code),
                DisplayTitle = DocumentDescriptions.DisplayTitle(d.Title, code),
                Description = DocumentDescriptions.Localize(d.Description, code) }).ToArray() });
    }

    [HttpGet("{id:guid}", Name = "GetLegalDocumentRevision")]
    public async Task<ActionResult<DocumentDetailsDto>> GetDocumentById(
        Guid id,
        [FromQuery] string? language = null,
        CancellationToken cancellationToken = default)
    {
        if (Request.SelectLanguage(language, out var code) is { } error)
            return BadRequest(error.ToApiError(code));
        var document = await documents.GetDocumentByIdAsync(id, cancellationToken);
        return document is null ? NotFound() : Ok(document with
            { Country = document.Country.Localize(code), Topic = document.Topic.Localize(code),
                DisplayTitle = DocumentDescriptions.DisplayTitle(document.Title, code),
                Description = DocumentDescriptions.Localize(document.Description, code) });
    }
}
