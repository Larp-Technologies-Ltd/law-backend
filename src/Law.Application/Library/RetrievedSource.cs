using Law.Domain.Entities;

namespace Law.Application.Library;

/// <summary>A document and the actual excerpt selected for a particular question.</summary>
public sealed record RetrievedSource(LegalDocument Document, string Excerpt);
