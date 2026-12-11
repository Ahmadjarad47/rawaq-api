namespace Rawaq.Domain.MasterData;

/// <summary>
/// The company details printed on invoices, receipts and exports (part 13, spec 13 section 2): the name and address in both languages, the commercial
/// registration number and the terms line under the documents. Empty text means "not set" for the optional ones.
/// </summary>
public sealed record CompanyInfo(string NameAr, string NameEn, string AddressAr, string AddressEn, string? CrNo, string? NoteAr, string? NoteEn)
{
    public const int NameMinLength = 2;
    public const int NameMaxLength = 120;
    public const int AddressMaxLength = 300;
    public const int CrNoMaxLength = 40;
    public const int NoteMaxLength = 500;

    /// <summary>What a new database starts with (spec 13 section 7); the owner edits it.</summary>
    public static CompanyInfo Defaults { get; } = new("رواق", "Rawaq", "الكويت", "Kuwait", null, null, null);
}
