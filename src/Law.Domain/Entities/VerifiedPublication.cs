using System.Security.Cryptography;
using System.Text;

namespace Law.Domain.Entities;

public static class VerifiedPublication
{
    public const string Url = "https://ccu.gov.ua/sites/default/files/konstytuciya_ukrayiny_0.pdf";
    public const string Sha256 = "a3d5677cfb8b762d4141c16da2f02eb4174ec06b7ff8c0e4c9ca52966499c48c";
    public const string InformationLawUrl = "https://minjust.gov.ua/files/general/2025/12/05/20251205233622-86.docx";
    public const string InformationLawSha256 = "f2d3cdd478ddfc14c08298d7a5efcf8ce4f131e4ed42f258151ee920971ffe74";
    public const string AppealsLawUrl = "https://data.rada.gov.ua/laws/show/393/96-%D0%B2%D1%80.txt";
    public const string AppealsLawSha256 = "b7501276f3af871629a7586b2ed83606476de2991fcffec08aaad9918dd1ebca";
    public const string PersonalDataLawUrl = "https://data.rada.gov.ua/laws/show/2297-17.txt";
    public const string PersonalDataLawSha256 = "eaf851659c6bfa39dcd9d3d4c2e967f3c695fe3f0b619a88be4106b7fee6c876";

    public static bool Matches(LegalDocument document) =>
        document.Content is { } content &&
        (document.PublicationUrl, document.ContentSha256) is (Url, Sha256) or (InformationLawUrl, InformationLawSha256) or
            (AppealsLawUrl, AppealsLawSha256) or (PersonalDataLawUrl, PersonalDataLawSha256) &&
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content))) == document.ContentSha256;
}
