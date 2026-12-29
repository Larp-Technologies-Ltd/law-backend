using Law.Application.Library;
using Microsoft.AspNetCore.Mvc;

namespace Law.Api.Controllers;

[ApiController]
[Route("api/documents")]
public sealed class DocumentsController : ControllerBase
{
    private readonly IDocumentService _documentService;

    public DocumentsController(IDocumentService documentService)
    {
        _documentService = documentService ?? throw new ArgumentNullException(nameof(documentService));
    }

    [HttpGet]
    public async Task<ActionResult<PagedResponse<DocumentListItemDto>>> GetDocuments(
        [FromQuery] string? country = null,
        [FromQuery] Guid? topic = null,
        [FromQuery] int page = DocumentService.DefaultPage,
        [FromQuery] int pageSize = DocumentService.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _documentService.GetDocumentsAsync(
                country,
                topic,
                page,
                pageSize,
                cancellationToken);

            return Ok(response);
        }
        catch (ArgumentException exception)
        {
            var key = exception.ParamName switch
            {
                "page" => "page",
                "pageSize" => "pageSize",
                _ => "country"
            };

            ModelState.AddModelError(key, exception.Message);
            return ValidationProblem(ModelState);
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<DocumentDetailsDto>> GetDocumentById(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var document = await _documentService.GetDocumentByIdAsync(id, cancellationToken);

        return document is null ? NotFound() : Ok(document);
    }
}
