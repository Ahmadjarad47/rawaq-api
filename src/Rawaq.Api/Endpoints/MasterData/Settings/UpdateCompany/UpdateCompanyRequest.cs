namespace Rawaq.Api.Endpoints.MasterData.Settings.UpdateCompany;

/// <summary>The company details of the documents: the name in both languages (2 to 120), the addresses (300), the commercial registration (40) and the terms line under the documents (500).</summary>
public sealed record UpdateCompanyRequest(string? NameAr, string? NameEn, string? AddressAr, string? AddressEn, string? CrNo, string? NoteAr, string? NoteEn);
