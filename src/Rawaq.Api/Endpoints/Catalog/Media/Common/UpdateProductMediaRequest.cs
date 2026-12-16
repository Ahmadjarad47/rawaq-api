namespace Rawaq.Api.Endpoints.Catalog.Media.Common;

/// <summary>
/// A partial edit (spec 28 section 5): a field that is absent from the JSON stays as it is, a field sent as <c>null</c> is cleared. The setters tell the endpoint which fields came,
/// because the JSON binder calls a setter only for a property that is in the body (null included). <c>isCover: null</c> is the same as leaving it out.
/// </summary>
public sealed class UpdateProductMediaRequest
{
    private string? _color;
    private string? _altAr;
    private string? _altEn;
    private string? _tintMaterial;

    public bool ColorSet { get; private set; }

    public bool AltArSet { get; private set; }

    public bool AltEnSet { get; private set; }

    public bool TintMaterialSet { get; private set; }

    public string? Color
    {
        get => _color;
        set
        {
            _color = value;
            ColorSet = true;
        }
    }

    public string? AltAr
    {
        get => _altAr;
        set
        {
            _altAr = value;
            AltArSet = true;
        }
    }

    public string? AltEn
    {
        get => _altEn;
        set
        {
            _altEn = value;
            AltEnSet = true;
        }
    }

    public bool? IsCover { get; set; }

    public string? TintMaterial
    {
        get => _tintMaterial;
        set
        {
            _tintMaterial = value;
            TintMaterialSet = true;
        }
    }
}
