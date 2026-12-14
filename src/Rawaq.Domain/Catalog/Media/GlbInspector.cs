using System.Buffers.Binary;
using System.Collections.Frozen;
using System.Text;
using System.Text.Json;
using System.Text.Unicode;
using Rawaq.Domain.Common;

namespace Rawaq.Domain.Catalog.Media;

/// <summary>
/// R9: checks an uploaded GLB without running, decoding or decompressing anything. It reads the binary header and chunks, then
/// the glTF JSON, and gives <see cref="ProductMediaErrors.ModelInvalid"/> with a <c>reason</c> for anything broken or over the
/// limits. It never throws on hostile input. Texture sizes are checked by the caller on <see cref="GlbInfo.Images"/>.
/// </summary>
public static class GlbInspector
{
    /// <summary>Spec section 8: the only glTF extensions a model may use or require.</summary>
    public static readonly IReadOnlySet<string> AllowedExtensions = new[]
    {
        "KHR_draco_mesh_compression",
        "EXT_meshopt_compression",
        "KHR_mesh_quantization",
        "KHR_texture_transform",
        "KHR_materials_emissive_strength",
        "KHR_materials_clearcoat",
        "KHR_materials_ior",
        "KHR_materials_specular",
        "KHR_materials_sheen",
        "KHR_materials_transmission",
        "KHR_materials_volume",
        "EXT_texture_webp",
        "KHR_lights_punctual",
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>R9: the image types a texture inside the GLB may have.</summary>
    public static readonly IReadOnlySet<string> AllowedTextureTypes =
        new[] { "image/png", "image/jpeg", "image/webp" }.ToFrozenSet(StringComparer.Ordinal);

    private const uint Magic = 0x46546C67;      // "glTF"
    private const uint Version = 2;
    private const uint JsonChunk = 0x4E4F534A;  // "JSON"
    private const uint BinChunk = 0x004E4942;   // "BIN\0"
    private const int HeaderSize = 12;
    private const int ChunkHeaderSize = 8;

    private const int TrianglesMode = 4;
    private const int TriangleStripMode = 5;
    private const int TriangleFanMode = 6;

    private const string BadHeader = "bad-header";
    private const string BadLength = "bad-length";
    private const string BadChunk = "bad-chunk";
    private const string BadJson = "bad-json";
    private const string ExternalUri = "external-uri";
    private const string TooManyTriangles = "too-many-triangles";
    private const string TooManyNodes = "too-many-nodes";
    private const string TooManyMaterials = "too-many-materials";
    private const string TextureType = "texture-type";
    private const string ExtensionNotAllowed = "extension-not-allowed";
    private const string TintMaterialMissing = "tint-material-missing";

    // Duplicate names are refused so the checks and the browser (which keeps the last one) can never read different values.
    private static readonly JsonDocumentOptions JsonOptions = new() { MaxDepth = 64, AllowDuplicateProperties = false };

    /// <summary>Stands in for a missing array property, so the readers below always walk a real array.</summary>
    private static readonly JsonElement EmptyArray = CreateEmptyArray();

    /// <summary>
    /// Checks <paramref name="glb"/> (the whole file). When <paramref name="tintMaterial"/> is given it must be the name of a
    /// material in the file.
    /// </summary>
    public static Result<GlbInfo> Inspect(ReadOnlySpan<byte> glb, string? tintMaterial)
    {
        if (glb.Length < HeaderSize || ReadUInt32(glb, 0) != Magic || ReadUInt32(glb, 4) != Version)
        {
            return Fail(BadHeader);
        }

        if (ReadUInt32(glb, 8) != (uint)glb.Length)
        {
            return Fail(BadLength);
        }

        // Chunk 0 is JSON; an optional chunk 1 is BIN; nothing may follow.
        var rest = glb[HeaderSize..];
        if (!TryReadChunk(ref rest, out var jsonType, out var json) || jsonType != JsonChunk)
        {
            return Fail(BadChunk);
        }

        var binStart = -1;
        var binLength = 0;
        if (!rest.IsEmpty)
        {
            binStart = glb.Length - rest.Length + ChunkHeaderSize;
            if (!TryReadChunk(ref rest, out var binType, out var bin) || binType != BinChunk || !rest.IsEmpty)
            {
                return Fail(BadChunk);
            }

            binLength = bin.Length;
        }

        if (!Utf8.IsValid(json))
        {
            return Fail(BadJson);
        }

        try
        {
            using var document = JsonDocument.Parse(json.ToArray(), JsonOptions);
            return Read(document.RootElement, binStart, binLength, tintMaterial);
        }
        catch (JsonException)
        {
            return Fail(BadJson);
        }
        catch (DecoderFallbackException)
        {
            return Fail(BadJson);
        }
    }

    private static Result<GlbInfo> Read(JsonElement root, int binStart, int binLength, string? tintMaterial)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return Fail(BadJson);
        }

        if ((CheckUris(root, out var images) ?? CheckExtensions(root)) is { } invalid)
        {
            return Fail(invalid);
        }

        if (CountNodes(root, out var nodes) is { } nodesInvalid)
        {
            return Fail(nodesInvalid);
        }

        if (ReadMaterials(root, out var materials, out var materialNames) is { } materialsInvalid)
        {
            return Fail(materialsInvalid);
        }

        if (CountTriangles(root, out var triangles) is { } trianglesInvalid)
        {
            return Fail(trianglesInvalid);
        }

        if (ReadImages(root, images, binStart, binLength, out var glbImages) is { } imagesInvalid)
        {
            return Fail(imagesInvalid);
        }

        if (!string.IsNullOrWhiteSpace(tintMaterial) && !materialNames.Contains(tintMaterial, StringComparer.Ordinal))
        {
            return Fail(TintMaterialMissing);
        }

        return new GlbInfo(triangles, nodes, materials, materialNames, glbImages);
    }

    /// <summary>Every buffer and image must live inside the GLB: no <c>uri</c> at all (not even <c>data:</c>).</summary>
    private static string? CheckUris(JsonElement root, out JsonElement images)
    {
        if (!TryArray(root, "buffers", out var buffers) || !TryArray(root, "images", out images))
        {
            images = EmptyArray;
            return BadJson;
        }

        foreach (var item in buffers.EnumerateArray().Concat(images.EnumerateArray()))
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                return BadJson;
            }

            if (item.TryGetProperty("uri", out _))
            {
                return ExternalUri;
            }
        }

        return null;
    }

    private static string? CheckExtensions(JsonElement root)
    {
        foreach (var list in (ReadOnlySpan<string>)["extensionsUsed", "extensionsRequired"])
        {
            if (!TryArray(root, list, out var names))
            {
                return BadJson;
            }

            foreach (var name in names.EnumerateArray())
            {
                if (name.ValueKind != JsonValueKind.String)
                {
                    return BadJson;
                }

                if (!AllowedExtensions.Contains(name.GetString()!))
                {
                    return ExtensionNotAllowed;
                }
            }
        }

        return null;
    }

    private static string? CountNodes(JsonElement root, out int nodes)
    {
        nodes = 0;
        if (!TryArray(root, "nodes", out var array))
        {
            return BadJson;
        }

        nodes = array.GetArrayLength();
        return nodes > ProductMediaLimits.MaxNodes ? TooManyNodes : null;
    }

    private static string? ReadMaterials(JsonElement root, out int materials, out List<string> names)
    {
        materials = 0;
        names = [];
        if (!TryArray(root, "materials", out var array))
        {
            return BadJson;
        }

        materials = array.GetArrayLength();
        if (materials > ProductMediaLimits.MaxMaterials)
        {
            return TooManyMaterials;
        }

        foreach (var material in array.EnumerateArray())
        {
            if (material.ValueKind != JsonValueKind.Object)
            {
                return BadJson;
            }

            if (material.TryGetProperty("name", out var name))
            {
                if (name.ValueKind != JsonValueKind.String)
                {
                    return BadJson;
                }

                names.Add(name.GetString()!);
            }
        }

        return null;
    }

    /// <summary>
    /// The declared triangle count: per primitive, the indices accessor count (or the POSITION count without indices);
    /// triangles add count / 3, strips and fans add count - 2, lines and points add nothing.
    /// </summary>
    private static string? CountTriangles(JsonElement root, out int triangles)
    {
        triangles = 0;
        if (!TryArray(root, "meshes", out var meshes) || !TryArray(root, "accessors", out var accessors))
        {
            return BadJson;
        }

        var counts = ReadAccessorCounts(accessors);
        long total = 0;
        foreach (var mesh in meshes.EnumerateArray())
        {
            if (mesh.ValueKind != JsonValueKind.Object || !TryArray(mesh, "primitives", out var primitives))
            {
                return BadJson;
            }

            foreach (var primitive in primitives.EnumerateArray())
            {
                if (primitive.ValueKind != JsonValueKind.Object
                    || !TryInteger(primitive, "mode", out var mode)
                    || !TryIndex(primitive, "indices", counts.Length, out var accessor))
                {
                    return BadJson;
                }

                if (accessor is null && primitive.TryGetProperty("attributes", out var attributes)
                    && (attributes.ValueKind != JsonValueKind.Object || !TryIndex(attributes, "POSITION", counts.Length, out accessor)))
                {
                    return BadJson;
                }

                var count = accessor is int index ? counts[index] : 0;
                if (count < 0)
                {
                    return BadJson;
                }

                var added = (mode ?? TrianglesMode) switch
                {
                    TrianglesMode => count / 3,
                    TriangleStripMode or TriangleFanMode => Math.Max(0, count - 2),
                    _ => 0,
                };

                // Compared before adding, so a huge declared count can never overflow the sum.
                if (added > ProductMediaLimits.MaxTriangles - total)
                {
                    return TooManyTriangles;
                }

                total += added;
            }
        }

        triangles = (int)total;
        return null;
    }

    /// <summary>Each image is a type from the list, in a buffer view of buffer 0 that lies inside the BIN chunk.</summary>
    private static string? ReadImages(JsonElement root, JsonElement images, int binStart, int binLength, out List<GlbImage> found)
    {
        found = [];
        if (!TryArray(root, "bufferViews", out var views) || !TryArray(root, "buffers", out var buffers))
        {
            return BadJson;
        }

        var ranges = ReadViewRanges(views, buffers.GetArrayLength(), binStart, binLength);
        foreach (var image in images.EnumerateArray())
        {
            if (!image.TryGetProperty("mimeType", out var mime) || mime.ValueKind != JsonValueKind.String
                || !AllowedTextureTypes.Contains(mime.GetString()!))
            {
                return TextureType;
            }

            if (!TryIndex(image, "bufferView", ranges.Length, out var viewIndex) || viewIndex is not int v || ranges[v] is not { } range)
            {
                return BadJson;
            }

            found.Add(new GlbImage(mime.GetString()!, range.Offset, range.Length));
        }

        return null;
    }

    // JsonElement's array indexer walks the array from its start, so a hostile file pointing thousands of primitives or images
    // at the last entry would cost O(n²). The two readers below walk each array once; the callers then index plain arrays.

    /// <summary>Each accessor's declared <c>count</c>, or -1 when the accessor is malformed (an error only once it is used).</summary>
    private static long[] ReadAccessorCounts(JsonElement accessors)
    {
        var counts = new long[accessors.GetArrayLength()];
        var i = 0;
        foreach (var accessor in accessors.EnumerateArray())
        {
            counts[i++] = accessor.ValueKind == JsonValueKind.Object && TryInteger(accessor, "count", out var count) && count is { } value
                ? value
                : -1;
        }

        return counts;
    }

    /// <summary>
    /// Each buffer view as a range of the whole GLB, or null when it is malformed, not on buffer 0 or not inside the BIN chunk
    /// (an error only once an image uses it).
    /// </summary>
    private static (int Offset, int Length)?[] ReadViewRanges(JsonElement views, int bufferCount, int binStart, int binLength)
    {
        var ranges = new (int Offset, int Length)?[views.GetArrayLength()];
        var i = 0;
        foreach (var view in views.EnumerateArray())
        {
            ranges[i++] = view.ValueKind == JsonValueKind.Object
                && TryIndex(view, "buffer", bufferCount, out var buffer) && buffer == 0
                && TryInteger(view, "byteOffset", out var offset)
                && TryInteger(view, "byteLength", out var length) && length is { } size
                && binStart >= 0
                && (offset ?? 0) <= binLength && size <= binLength - (offset ?? 0)
                ? (binStart + (int)(offset ?? 0), (int)size)
                : null;
        }

        return ranges;
    }

    private static uint ReadUInt32(ReadOnlySpan<byte> bytes, int at) => BinaryPrimitives.ReadUInt32LittleEndian(bytes[at..]);

    /// <summary>Reads one chunk off the front of <paramref name="rest"/>; false when its length runs past the end.</summary>
    private static bool TryReadChunk(ref ReadOnlySpan<byte> rest, out uint type, out ReadOnlySpan<byte> data)
    {
        type = 0;
        data = default;
        if (rest.Length < ChunkHeaderSize)
        {
            return false;
        }

        // Compared as unsigned: a length above int.MaxValue can never fit in what is left.
        var length = ReadUInt32(rest, 0);
        if (length > (uint)(rest.Length - ChunkHeaderSize))
        {
            return false;
        }

        type = ReadUInt32(rest, 4);
        data = rest.Slice(ChunkHeaderSize, (int)length);
        rest = rest[(ChunkHeaderSize + (int)length)..];
        return true;
    }

    /// <summary>A missing property counts as an empty array; a present one must be an array.</summary>
    private static bool TryArray(JsonElement owner, string name, out JsonElement array)
    {
        array = EmptyArray;
        if (!owner.TryGetProperty(name, out var value))
        {
            return true;
        }

        array = value;
        return value.ValueKind == JsonValueKind.Array;
    }

    private static JsonElement CreateEmptyArray()
    {
        using var document = JsonDocument.Parse("[]");
        return document.RootElement.Clone();
    }

    /// <summary>A missing property gives null; a present one must be a whole number of at least 0.</summary>
    private static bool TryInteger(JsonElement owner, string name, out long? value)
    {
        value = null;
        if (!owner.TryGetProperty(name, out var element))
        {
            return true;
        }

        if (element.ValueKind != JsonValueKind.Number || !element.TryGetInt64(out var number) || number < 0)
        {
            return false;
        }

        value = number;
        return true;
    }

    /// <summary>A missing property gives null; a present one must be an index below <paramref name="count"/>.</summary>
    private static bool TryIndex(JsonElement owner, string name, int count, out int? index)
    {
        index = null;
        if (!TryInteger(owner, name, out var value))
        {
            return false;
        }

        if (value is null)
        {
            return true;
        }

        if (value.Value >= count)
        {
            return false;
        }

        index = (int)value.Value;
        return true;
    }

    private static Error Fail(string reason) => ProductMediaErrors.ModelInvalid(reason);
}
