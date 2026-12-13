namespace Rawaq.Application.Abstractions.Files;

/// <summary>How an image is stored (spec 15 R7, R12): a photo (or a scanned document) is turned upright, scaled down to 2560 px and saved as JPEG (a PNG stays PNG); a signature stays a PNG of its own size.</summary>
public enum ImageProfile
{
    Photo,
    Signature,
}
