using Law.Application.Library;
using Microsoft.AspNetCore.Mvc;

namespace Law.Api.Controllers;

[ApiController]
[Route("api/trusted-sources/UA")]
public sealed class TrustedSourcesController : ControllerBase
{
    [HttpGet(Name = "ListUkrainianOfficialReferences")]
    public IReadOnlyList<OfficialReference> List() => UkrainianSources.All;
}
