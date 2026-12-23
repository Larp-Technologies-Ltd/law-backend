namespace Law.Domain.Entities;

public sealed class Country : BaseEntity
{
    public string Name { get; private set; }

    public string Code { get; private set; }

    public Country(string name, string code)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(code);

        Name = name.Trim();
        Code = code.Trim().ToUpperInvariant();
    }
}
