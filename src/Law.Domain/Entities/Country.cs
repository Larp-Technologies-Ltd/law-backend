namespace Law.Domain.Entities;

/// <summary>
/// Страна (юрисдикция), к которой относится юридический документ.
/// </summary>
public sealed class Country : BaseEntity
{
    /// <summary>Название страны, например «Казахстан».</summary>
    public string Name { get; private set; }

    /// <summary>Код ISO 3166-1 alpha-2 в верхнем регистре, например «KZ».</summary>
    public string Code { get; private set; }

    public Country(string name, string code)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(code);

        Name = name.Trim();
        Code = code.Trim().ToUpperInvariant();
    }
}
