using System.Buffers.Binary;
using System.Text;
using System.Text.Json.Nodes;

namespace Rawaq.Domain.UnitTests.Catalog;

/// <summary>
/// Builds GLB bytes in memory from a glTF JSON object and an optional BIN payload, so the tests never need
/// binary fixtures. Self-contained on purpose: the integration tests link this same file.
/// </summary>
internal static class GlbBuilder
{
    /// <summary>"glTF".</summary>
    public const uint Magic = 0x46546C67;

    /// <summary>"JSON".</summary>
    public const uint JsonChunk = 0x4E4F534A;

    /// <summary>"BIN\0".</summary>
    public const uint BinChunk = 0x004E4942;

    /// <summary>Header (12) + JSON chunk header (8): where the JSON text starts.</summary>
    public const int JsonStart = 20;

    /// <summary>A GLB from a JSON object (serialised as UTF-8, padded with spaces) and an optional BIN payload.</summary>
    public static byte[] Build(JsonNode json, byte[]? bin = null) => BuildRaw(Encoding.UTF8.GetBytes(json.ToJsonString()), bin);

    /// <summary>A GLB from raw JSON chunk bytes (padded with spaces) and an optional BIN payload (padded with zeros).</summary>
    public static byte[] BuildRaw(byte[] jsonBytes, byte[]? bin = null)
    {
        var json = Pad(jsonBytes, (byte)' ');
        var binPadded = bin is null ? null : Pad(bin, 0);
        var total = 12 + 8 + json.Length + (binPadded is null ? 0 : 8 + binPadded.Length);

        var glb = new byte[total];
        BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(0), Magic);
        BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(4), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(8), (uint)total);
        BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(12), (uint)json.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(16), JsonChunk);
        json.CopyTo(glb, JsonStart);

        if (binPadded is not null)
        {
            var at = JsonStart + json.Length;
            BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(at), (uint)binPadded.Length);
            BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(at + 4), BinChunk);
            binPadded.CopyTo(glb, at + 8);
        }

        return glb;
    }

    /// <summary>Where the BIN chunk header starts in a GLB built here (right after the JSON chunk).</summary>
    public static int BinChunkHeaderAt(byte[] glb) => JsonStart + (int)BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(12));

    /// <summary>Overwrites one little-endian uint32 of the GLB (to break a header or a chunk on purpose).</summary>
    public static byte[] WithUInt32(byte[] glb, int offset, uint value)
    {
        var copy = (byte[])glb.Clone();
        BinaryPrimitives.WriteUInt32LittleEndian(copy.AsSpan(offset), value);
        return copy;
    }

    /// <summary>The BIN payload of <see cref="Triangle"/>: 3 float positions (36 bytes) then 3 ushort indices (6 bytes).</summary>
    public static byte[] TriangleBin()
    {
        var bin = new byte[42];
        float[] positions = [0, 0, 0, 1, 0, 0, 0, 1, 0];
        for (var i = 0; i < positions.Length; i++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bin.AsSpan(i * 4), positions[i]);
        }

        for (var i = 0; i < 3; i++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(bin.AsSpan(36 + (i * 2)), (ushort)i);
        }

        return bin;
    }

    /// <summary>
    /// A valid minimal glTF: one scene, one node, one mesh with one indexed triangle (indices accessor count 3),
    /// one material named <paramref name="material"/>. Pair it with <see cref="TriangleBin"/>.
    /// </summary>
    public static JsonObject Triangle(string material = "leaf") => new()
    {
        ["asset"] = new JsonObject { ["version"] = "2.0" },
        ["scene"] = 0,
        ["scenes"] = new JsonArray(new JsonObject { ["nodes"] = new JsonArray(0) }),
        ["nodes"] = new JsonArray(new JsonObject { ["mesh"] = 0 }),
        ["meshes"] = new JsonArray(new JsonObject
        {
            ["primitives"] = new JsonArray(new JsonObject
            {
                ["attributes"] = new JsonObject { ["POSITION"] = 0 },
                ["indices"] = 1,
                ["material"] = 0,
            }),
        }),
        ["materials"] = new JsonArray(new JsonObject { ["name"] = material }),
        ["accessors"] = new JsonArray(
            new JsonObject
            {
                ["bufferView"] = 0, ["componentType"] = 5126, ["count"] = 3, ["type"] = "VEC3",
                ["min"] = new JsonArray(0, 0, 0), ["max"] = new JsonArray(1, 1, 0),
            },
            new JsonObject { ["bufferView"] = 1, ["componentType"] = 5123, ["count"] = 3, ["type"] = "SCALAR" }),
        ["bufferViews"] = new JsonArray(
            new JsonObject { ["buffer"] = 0, ["byteOffset"] = 0, ["byteLength"] = 36 },
            new JsonObject { ["buffer"] = 0, ["byteOffset"] = 36, ["byteLength"] = 6 }),
        ["buffers"] = new JsonArray(new JsonObject { ["byteLength"] = 44 }),
    };

    /// <summary>A GLB of <see cref="Triangle"/> with its BIN payload.</summary>
    public static byte[] TriangleGlb(string material = "leaf") => Build(Triangle(material), TriangleBin());

    private static byte[] Pad(byte[] bytes, byte with)
    {
        var padded = new byte[(bytes.Length + 3) & ~3];
        bytes.CopyTo(padded, 0);
        padded.AsSpan(bytes.Length).Fill(with);
        return padded;
    }
}
