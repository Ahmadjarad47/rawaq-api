using System.Buffers.Binary;
using System.Text;
using System.Text.Json.Nodes;
using Rawaq.Domain.Catalog.Media;
using Rawaq.Domain.Common;

namespace Rawaq.Domain.UnitTests.Catalog;

/// <summary>Spec 28 R9: the GLB checks. A broken or hostile file always fails with a reason and never throws.</summary>
public sealed class GlbInspectorTests
{
    private static string Reason(Result<GlbInfo> result)
    {
        Assert.True(result.IsFailure);
        Assert.Equal("Media.ModelInvalid", result.Error.Code);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        return Assert.IsType<string>(result.Error.Extensions!["reason"]);
    }

    private static Result<GlbInfo> Inspect(byte[] glb, string? tint = null) => GlbInspector.Inspect(glb, tint);

    private static Result<GlbInfo> Inspect(JsonObject json, string? tint = null) => Inspect(GlbBuilder.Build(json, GlbBuilder.TriangleBin()), tint);

    /// <summary>The triangle plus one embedded image of <paramref name="mime"/> (8 bytes right after the triangle data).</summary>
    private static (byte[] Glb, int ImageAt) WithImage(string mime, int byteLength = 8)
    {
        var json = GlbBuilder.Triangle();
        json["bufferViews"]!.AsArray().Add(new JsonObject { ["buffer"] = 0, ["byteOffset"] = 44, ["byteLength"] = byteLength });
        json["images"] = new JsonArray(new JsonObject { ["bufferView"] = 2, ["mimeType"] = mime });
        json["buffers"]![0]!["byteLength"] = 52;

        var bin = new byte[52];
        GlbBuilder.TriangleBin().CopyTo(bin, 0);
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(bin, 44);

        var glb = GlbBuilder.Build(json, bin);
        return (glb, GlbBuilder.BinChunkHeaderAt(glb) + 8 + 44);
    }

    [Fact]
    public void Valid_minimal_glb_passes()
    {
        var info = Inspect(GlbBuilder.TriangleGlb()).Value;

        Assert.Equal(1, info.Triangles);
        Assert.Equal(1, info.Nodes);
        Assert.Equal(1, info.Materials);
        Assert.Equal(["leaf"], info.MaterialNames);
        Assert.Empty(info.Images);
    }

    [Fact]
    public void Glb_without_bin_chunk_passes()
    {
        var json = GlbBuilder.Triangle();
        json.Remove("buffers");
        json.Remove("bufferViews");

        Assert.True(Inspect(GlbBuilder.Build(json)).IsSuccess);
    }

    [Fact]
    public void Magic_not_glTF_is_bad_header() =>
        Assert.Equal("bad-header", Reason(Inspect(GlbBuilder.WithUInt32(GlbBuilder.TriangleGlb(), 0, 0x12345678))));

    [Fact]
    public void Version_1_is_bad_header() =>
        Assert.Equal("bad-header", Reason(Inspect(GlbBuilder.WithUInt32(GlbBuilder.TriangleGlb(), 4, 1))));

    [Fact]
    public void Truncated_header_is_bad_header()
    {
        Assert.Equal("bad-header", Reason(Inspect(GlbBuilder.TriangleGlb()[..8])));
        Assert.Equal("bad-header", Reason(Inspect(Array.Empty<byte>())));
    }

    [Fact]
    public void Declared_total_length_differs_from_bytes_is_bad_length()
    {
        var glb = GlbBuilder.TriangleGlb();

        Assert.Equal("bad-length", Reason(Inspect(GlbBuilder.WithUInt32(glb, 8, (uint)glb.Length + 4))));
        Assert.Equal("bad-length", Reason(Inspect(glb[..^4])));
    }

    [Fact]
    public void Chunk_length_past_end_is_bad_chunk()
    {
        var glb = GlbBuilder.TriangleGlb();
        var bin = GlbBuilder.BinChunkHeaderAt(glb);
        var binLength = BinaryPrimitives.ReadUInt32LittleEndian(glb.AsSpan(bin));

        Assert.Equal("bad-chunk", Reason(Inspect(GlbBuilder.WithUInt32(glb, bin, binLength + 4))));
        Assert.Equal("bad-chunk", Reason(Inspect(GlbBuilder.WithUInt32(glb, 12, (uint)glb.Length))));
    }

    [Fact]
    public void Chunk_length_above_int_max_is_bad_chunk()
    {
        var glb = GlbBuilder.TriangleGlb();

        Assert.Equal("bad-chunk", Reason(Inspect(GlbBuilder.WithUInt32(glb, 12, 0x8000_0000))));
        Assert.Equal("bad-chunk", Reason(Inspect(GlbBuilder.WithUInt32(glb, GlbBuilder.BinChunkHeaderAt(glb), uint.MaxValue))));
    }

    [Fact]
    public void First_chunk_not_JSON_is_bad_chunk() =>
        Assert.Equal("bad-chunk", Reason(Inspect(GlbBuilder.WithUInt32(GlbBuilder.TriangleGlb(), 16, GlbBuilder.BinChunk))));

    [Fact]
    public void Second_chunk_not_BIN_is_bad_chunk()
    {
        var glb = GlbBuilder.TriangleGlb();

        Assert.Equal("bad-chunk", Reason(Inspect(GlbBuilder.WithUInt32(glb, GlbBuilder.BinChunkHeaderAt(glb) + 4, GlbBuilder.JsonChunk))));
    }

    [Fact]
    public void Third_chunk_is_bad_chunk()
    {
        var glb = GlbBuilder.TriangleGlb();
        var extra = new byte[glb.Length + 12];
        glb.CopyTo(extra, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(extra.AsSpan(8), (uint)extra.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(extra.AsSpan(glb.Length), 4);
        BinaryPrimitives.WriteUInt32LittleEndian(extra.AsSpan(glb.Length + 4), GlbBuilder.BinChunk);

        Assert.Equal("bad-chunk", Reason(Inspect(extra)));
    }

    [Fact]
    public void Json_not_utf8_is_bad_json()
    {
        byte[] json = [.. "{\"asset\":{\"version\":\"2.0\"},\"extras\":{\"x\":\""u8, 0xFF, 0xFE, .. "\"}}"u8];

        Assert.Equal("bad-json", Reason(Inspect(GlbBuilder.BuildRaw(json))));
    }

    [Fact]
    public void Json_nested_1000_levels_is_bad_json()
    {
        var json = "{\"asset\":{\"version\":\"2.0\"},\"extras\":" + new string('[', 1000) + new string(']', 1000) + "}";

        Assert.Equal("bad-json", Reason(Inspect(GlbBuilder.BuildRaw(Encoding.UTF8.GetBytes(json)))));
    }

    [Fact]
    public void Json_not_an_object_is_bad_json() =>
        Assert.Equal("bad-json", Reason(Inspect(GlbBuilder.BuildRaw("[1,2,3]"u8.ToArray()))));

    [Fact]
    public void Json_with_a_duplicate_property_is_bad_json()
    {
        var json = "{\"asset\":{\"version\":\"2.0\"},\"extensionsUsed\":[\"KHR_texture_basisu\"],\"extensionsUsed\":[]}";

        Assert.Equal("bad-json", Reason(Inspect(GlbBuilder.BuildRaw(Encoding.UTF8.GetBytes(json)))));
    }

    [Fact]
    public void Wrong_json_shape_is_bad_json()
    {
        var notArray = GlbBuilder.Triangle();
        notArray["meshes"] = "x";
        var notObject = GlbBuilder.Triangle();
        notObject["meshes"]![0]!["primitives"]![0] = 7;
        var fractionalCount = GlbBuilder.Triangle();
        fractionalCount["accessors"]![1]!["count"] = 1.5;
        var negativeCount = GlbBuilder.Triangle();
        negativeCount["accessors"]![1]!["count"] = -3;

        Assert.Equal("bad-json", Reason(Inspect(notArray)));
        Assert.Equal("bad-json", Reason(Inspect(notObject)));
        Assert.Equal("bad-json", Reason(Inspect(fractionalCount)));
        Assert.Equal("bad-json", Reason(Inspect(negativeCount)));
    }

    [Fact]
    public void Buffer_with_https_uri_is_external_uri()
    {
        var json = GlbBuilder.Triangle();
        json["buffers"]![0]!["uri"] = "https://evil.example/door.bin";

        Assert.Equal("external-uri", Reason(Inspect(json)));
    }

    [Fact]
    public void Buffer_with_data_uri_is_external_uri()
    {
        var json = GlbBuilder.Triangle();
        json["buffers"]![0]!["uri"] = "data:application/octet-stream;base64,AAAA";

        Assert.Equal("external-uri", Reason(Inspect(json)));
    }

    [Fact]
    public void Image_with_uri_is_external_uri()
    {
        var json = GlbBuilder.Triangle();
        json["images"] = new JsonArray(new JsonObject { ["uri"] = "door.png" });

        Assert.Equal("external-uri", Reason(Inspect(json)));
    }

    [Fact]
    public void Image_mime_gif_is_texture_type() =>
        Assert.Equal("texture-type", Reason(Inspect(WithImage("image/gif").Glb)));

    [Fact]
    public void Embedded_png_image_points_inside_the_whole_glb()
    {
        var (glb, imageAt) = WithImage("image/png");

        var image = Assert.Single(Inspect(glb).Value.Images);

        Assert.Equal(new GlbImage("image/png", imageAt, 8), image);
        Assert.Equal(0x89, glb[image.Offset]);
        Assert.Equal((byte)'P', glb[image.Offset + 1]);
    }

    [Fact]
    public void Image_past_the_bin_chunk_is_bad_json() =>
        Assert.Equal("bad-json", Reason(Inspect(WithImage("image/png", byteLength: 1000).Glb)));

    [Fact]
    public void ExtensionsRequired_KHR_texture_basisu_is_extension_not_allowed()
    {
        var json = GlbBuilder.Triangle();
        json["extensionsRequired"] = new JsonArray("KHR_texture_basisu");

        Assert.Equal("extension-not-allowed", Reason(Inspect(json)));
    }

    [Fact]
    public void ExtensionsUsed_KHR_draco_passes()
    {
        var json = GlbBuilder.Triangle();
        json["extensionsUsed"] = new JsonArray("KHR_draco_mesh_compression");

        Assert.True(Inspect(json).IsSuccess);
    }

    [Fact]
    public void ExtensionsUsed_not_on_the_list_is_extension_not_allowed()
    {
        var json = GlbBuilder.Triangle();
        json["extensionsUsed"] = new JsonArray("KHR_draco_mesh_compression", "MSFT_lod");

        Assert.Equal("extension-not-allowed", Reason(Inspect(json)));
    }

    [Fact]
    public void Triangles_500001_is_too_many_triangles()
    {
        var json = GlbBuilder.Triangle();
        json["accessors"]![1]!["count"] = 1_500_003;

        Assert.Equal("too-many-triangles", Reason(Inspect(json)));
    }

    [Fact]
    public void Triangles_500000_passes()
    {
        var json = GlbBuilder.Triangle();
        json["accessors"]![1]!["count"] = 1_500_000;

        Assert.Equal(ProductMediaLimits.MaxTriangles, Inspect(json).Value.Triangles);
    }

    [Fact]
    public void Triangle_count_near_long_max_is_too_many_triangles()
    {
        var json = GlbBuilder.Triangle();
        json["accessors"]![1]!["count"] = long.MaxValue;
        json["meshes"]![0]!["primitives"]!.AsArray().Add(new JsonObject { ["attributes"] = new JsonObject { ["POSITION"] = 0 }, ["indices"] = 1 });

        Assert.Equal("too-many-triangles", Reason(Inspect(json)));
    }

    [Fact]
    public void Triangle_strip_counts_count_minus_two()
    {
        var json = GlbBuilder.Triangle();
        var primitive = json["meshes"]![0]!["primitives"]![0]!.AsObject();
        primitive.Remove("indices");
        primitive["mode"] = 5;
        json["accessors"]![0]!["count"] = 10;

        Assert.Equal(8, Inspect(json).Value.Triangles);
    }

    [Fact]
    public void Lines_and_points_count_no_triangles()
    {
        var json = GlbBuilder.Triangle();
        json["meshes"]![0]!["primitives"]![0]!["mode"] = 1;

        Assert.Equal(0, Inspect(json).Value.Triangles);
    }

    /// <summary>Review fix: every primitive points at the last accessor; the time must stay linear in the file size.</summary>
    [Fact]
    public void Many_primitives_on_the_last_accessor_finish_quickly()
    {
        const int n = 50_000;
        var json = new StringBuilder("{\"asset\":{\"version\":\"2.0\"},\"accessors\":[");
        json.AppendJoin(',', Enumerable.Repeat("{\"count\":2}", n));
        json.Append("],\"meshes\":[{\"primitives\":[");
        json.AppendJoin(',', Enumerable.Repeat($"{{\"indices\":{n - 1}}}", n));
        json.Append("]}]}");
        var glb = GlbBuilder.BuildRaw(Encoding.UTF8.GetBytes(json.ToString()));

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var result = Inspect(glb);
        watch.Stop();

        Assert.Equal(0, result.Value.Triangles);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), $"took {watch.Elapsed}");
    }

    /// <summary>Review fix: refusing duplicate names must not cost O(n²) on an object with very many properties.</summary>
    [Fact]
    public void Object_with_many_properties_finishes_quickly()
    {
        var json = new StringBuilder("{\"asset\":{\"version\":\"2.0\"},\"extras\":{");
        json.AppendJoin(',', Enumerable.Range(0, 200_000).Select(i => $"\"p{i}\":0"));
        json.Append("}}");
        var glb = GlbBuilder.BuildRaw(Encoding.UTF8.GetBytes(json.ToString()));

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var result = Inspect(glb);
        watch.Stop();

        Assert.True(result.IsSuccess);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), $"took {watch.Elapsed}");
    }

    /// <summary>Review fix: every image points at the last buffer view; the time must stay linear in the file size.</summary>
    [Fact]
    public void Many_images_on_the_last_buffer_view_finish_quickly()
    {
        const int n = 50_000;
        var json = new StringBuilder("{\"asset\":{\"version\":\"2.0\"},\"buffers\":[{\"byteLength\":4}],\"bufferViews\":[");
        json.AppendJoin(',', Enumerable.Repeat("{\"buffer\":0,\"byteLength\":4}", n));
        json.Append("],\"images\":[");
        json.AppendJoin(',', Enumerable.Repeat($"{{\"bufferView\":{n - 1},\"mimeType\":\"image/png\"}}", n));
        json.Append("]}");
        var glb = GlbBuilder.BuildRaw(Encoding.UTF8.GetBytes(json.ToString()), new byte[4]);

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var result = Inspect(glb);
        watch.Stop();

        Assert.Equal(n, result.Value.Images.Count);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), $"took {watch.Elapsed}");
    }

    [Fact]
    public void Accessor_index_out_of_range_is_bad_json()
    {
        var json = GlbBuilder.Triangle();
        json["meshes"]![0]!["primitives"]![0]!["indices"] = 99;

        Assert.Equal("bad-json", Reason(Inspect(json)));
    }

    [Fact]
    public void Nodes_5001_is_too_many_nodes()
    {
        var json = GlbBuilder.Triangle();
        var nodes = json["nodes"]!.AsArray();
        for (var i = 0; i < ProductMediaLimits.MaxNodes; i++)
        {
            nodes.Add(new JsonObject());
        }

        Assert.Equal("too-many-nodes", Reason(Inspect(json)));
    }

    [Fact]
    public void Materials_65_is_too_many_materials()
    {
        var json = GlbBuilder.Triangle();
        var materials = json["materials"]!.AsArray();
        for (var i = 0; i < ProductMediaLimits.MaxMaterials; i++)
        {
            materials.Add(new JsonObject { ["name"] = $"m{i}" });
        }

        Assert.Equal("too-many-materials", Reason(Inspect(json)));
    }

    [Fact]
    public void Tint_material_missing_is_tint_material_missing() =>
        Assert.Equal("tint-material-missing", Reason(Inspect(GlbBuilder.TriangleGlb(), "Panel")));

    [Fact]
    public void Tint_material_present_passes()
    {
        Assert.True(Inspect(GlbBuilder.TriangleGlb(), "leaf").IsSuccess);
        Assert.True(Inspect(GlbBuilder.TriangleGlb(), "  ").IsSuccess);
    }
}
