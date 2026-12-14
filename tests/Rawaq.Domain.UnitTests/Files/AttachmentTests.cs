using Rawaq.Domain.Files;
using Rawaq.Domain.MasterData;

namespace Rawaq.Domain.UnitTests.Files;

public sealed class AttachmentTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 9, 0, 0, TimeSpan.Zero);

    private static StoredFile File(string type = AttachmentLimits.Jpeg) => new("order/2026/12/x.jpg", type, 1234, new string('a', 64), "order/2026/12/x.thumb.jpg", 800, 600);

    private static AttachmentDraft Draft(AttachmentKind kind = AttachmentKind.Photo, string? name = "IMG_0001.HEIC.jpeg", string? caption = null, Signer? signer = null, string type = AttachmentLimits.Jpeg) =>
        new(Guid.CreateVersion7(), AttachmentOwnerType.ServiceTicket, Guid.NewGuid(), kind, AttachmentSource.Staff, name, caption, File(type), signer);

    [Theory]
    [InlineData("C:\\fakepath\\IMG_0001.png", "jpg", "IMG_0001.jpg")]
    [InlineData("../../etc/passwd", "pdf", "passwd.pdf")]
    [InlineData("  عقد التوريد.PDF ", "pdf", "عقد التوريد.pdf")]
    [InlineData("a\u0000b<c>.jpg", "jpg", "abc.jpg")]
    [InlineData("", "png", "photo.png")]
    [InlineData(null, "jpg", "photo.jpg")]
    [InlineData(".hidden", "jpg", "hidden.jpg")]
    public void R8_the_name_is_the_last_part_without_control_characters_and_with_the_stored_extension(string? name, string extension, string expected) =>
        Assert.Equal(expected, Attachment.CleanName(name, extension, AttachmentKind.Photo));

    [Fact]
    public void R8_a_long_name_is_cut_to_200_characters_keeping_the_extension()
    {
        var name = Attachment.CleanName(new string('x', 400) + ".jpg", "jpg", AttachmentKind.Photo);

        Assert.Equal(Attachment.MaxNameLength, name.Length);
        Assert.EndsWith(".jpg", name, StringComparison.Ordinal);
    }

    [Fact]
    public void A_created_photo_keeps_the_stored_file_and_has_no_signer()
    {
        var a = Attachment.Create(Draft(caption: "  الباب من الداخل ")).Value;

        Assert.Equal(AttachmentOwnerType.ServiceTicket, a.OwnerType);
        Assert.Equal("IMG_0001.HEIC.jpg", a.OriginalName);
        Assert.Equal("الباب من الداخل", a.Caption);
        Assert.Equal(1234, a.Size);
        Assert.Null(a.Signer);
        Assert.False(a.IsDeleted);
    }

    [Fact]
    public void R12_a_signature_needs_a_name_of_2_to_80_and_a_role()
    {
        var bad = Attachment.Create(Draft(AttachmentKind.Signature, signer: new Signer("أ", SignerRole.Customer, Now), type: AttachmentLimits.Png));
        var none = Attachment.Create(Draft(AttachmentKind.Signature, signer: null, type: AttachmentLimits.Png));
        var good = Attachment.Create(Draft(AttachmentKind.Signature, signer: new Signer(" منى الحربي ", SignerRole.Customer, Now), type: AttachmentLimits.Png));

        Assert.Equal("Attachment.Invalid", bad.Error.Code);
        Assert.Equal(["signerName"], (IReadOnlyList<string>)bad.Error.Extensions!["failedRules"]!);
        Assert.Equal(["signerName", "signerRole"], (IReadOnlyList<string>)none.Error.Extensions!["failedRules"]!);
        Assert.Equal(new Signer("منى الحربي", SignerRole.Customer, Now), good.Value.Signer);
    }

    [Fact]
    public void R8_a_caption_above_200_is_refused()
    {
        var result = Attachment.Create(Draft(caption: new string('x', 201)));

        Assert.Equal(["caption"], (IReadOnlyList<string>)result.Error.Extensions!["failedRules"]!);
    }

    [Fact]
    public void R11_a_delete_is_soft_and_happens_once()
    {
        var a = Attachment.Create(Draft()).Value;
        var by = Guid.NewGuid();

        a.Delete(Now, by);
        a.Delete(Now.AddDays(1), Guid.NewGuid());

        Assert.True(a.IsDeleted);
        Assert.Equal(Now, a.DeletedAt);
        Assert.Equal(by, a.DeletedBy);
    }

    [Fact]
    public void The_storage_key_carries_the_kebab_owner_the_month_and_the_id()
    {
        var id = Guid.Parse("0193b6a0-0000-7000-8000-000000000001");

        var key = AttachmentKeys.For(AttachmentOwnerType.SurveyOpening, id, Now, "jpg");

        Assert.Equal("survey-opening/2026/12/0193b6a0000070008000000000000001.jpg", key);
        Assert.Equal("survey-opening/2026/12/0193b6a0000070008000000000000001.thumb.jpg", AttachmentKeys.ThumbnailOf(key));
        Assert.Equal("contract-project", AttachmentKeys.Kebab(AttachmentOwnerType.ContractProject));
    }

    [Fact]
    public void R4_R5_R6_the_limits_of_each_kind()
    {
        Assert.DoesNotContain(AttachmentLimits.Pdf, AttachmentLimits.AcceptedFor(AttachmentKind.Photo));
        Assert.Contains(AttachmentLimits.Pdf, AttachmentLimits.AcceptedFor(AttachmentKind.Document));
        Assert.Equal([AttachmentLimits.Png], AttachmentLimits.AcceptedFor(AttachmentKind.Signature));
        Assert.Equal(10L * 1024 * 1024, AttachmentLimits.MaxBytesFor(AttachmentKind.Photo, AttachmentSource.Public));
        Assert.Equal(15L * 1024 * 1024, AttachmentLimits.MaxBytesFor(AttachmentKind.Photo, AttachmentSource.Staff));
        Assert.Equal(40, AttachmentLimits.MaxCountFor(AttachmentKind.Photo));
        Assert.True(AttachmentLimits.CanBeSigned(AttachmentOwnerType.Job));
        Assert.False(AttachmentLimits.CanBeSigned(AttachmentOwnerType.Customer));
    }

    [Fact]
    public void The_public_photo_limit_is_0_to_10()
    {
        Assert.Empty(AppSettings.FailedFileRules(new FileSettings(true, false, 0)));
        Assert.Empty(AppSettings.FailedFileRules(new FileSettings(false, true, 10)));
        Assert.Equal(["publicPhotoLimit"], AppSettings.FailedFileRules(new FileSettings(false, false, 11)));
        Assert.Equal(["publicPhotoLimit"], AppSettings.FailedFileRules(new FileSettings(false, false, -1)));
    }
}
