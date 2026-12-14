# Part 28: Product media (door photos per colour + optional 3D model on MinIO) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Staff upload real photos (optionally tied to a colour) and one optional GLB model per door model in the dashboard; the public site and the dashboard show them; every file lives in a private MinIO bucket, and the real Part 15 files move there safely.

**Architecture:** A new `catalog.product_media` table and its own commands/queries in the Catalog feature area. It reuses Part 15's `IFileStore` (extended with streaming and listing) and `IImageProcessor` (extended with catalogue variants and a size probe). Public bytes go through the API on content-hashed URLs (immutable cache plus nginx `proxy_cache`). A pure `GlbInspector` gates 3D uploads. The frontend adds a media editor to the product dialog, a GLB path in the existing three.js viewer, and a per-colour gallery on the door page.

**Tech Stack:** .NET 10, EF Core 10 + PostgreSQL, Mediator, SkiaSharp 4.156, AWSSDK.S3 4.0.104.4, xUnit + Testcontainers; MinIO (`cgr.dev/chainguard/minio`), `mc` (`cgr.dev/chainguard/minio-client`); Angular 22 (zoneless, signals, Material in admin), three 0.187 (`GLTFLoader`, `DRACOLoader`, meshopt), Vitest.

**Spec:** `rawaq-api/docs/modules/28-product-media.md` (approved 2026-12-14). Read it first; every R#/S28.# below refers to it.

## Global Constraints

- Repos: backend `D:\FreeLance\RawakKuwait\rawaq-api`, frontend `D:\FreeLance\RawakKuwait\rawaq-web`. Work on branch `part/28-product-media` in **each** repo (both are on `main` now).
- **Commits carry only the user's name: no `Co-Authored-By`, no Claude attribution, in commits and PRs** (owner's standing rule).
- Backend house rules (`clean-backend-dotnet`): one type per file, one folder per operation (`Commands/<Op>/<Op>Command.cs` + `Handler.cs`, `Endpoints/<Area>/<Op>/<Op>Endpoint.cs`), `Result`/`Error` → Arabic problem+json, warnings are errors, `tests/Rawaq.ArchitectureTests` stays green.
- Frontend house rules (`rawaq-web/ARCHITECTURE.md`): OnPush, signals, no hard-coded hex (CSS tokens only), logical CSS properties (RTL), every string through I18n, Material only in admin, the public site never imports Material.
- Limits (spec decision 4, constants in code): 12 live photos/product; 1 live model/product; photo ≤ 15 MB, longest side ≥ 800 px, ≤ 60 MP; model ≤ 25 MB, ≤ 500,000 triangles, ≤ 5,000 nodes, ≤ 64 materials, textures ≤ 4096 px; request size 26 MB (API) / 27m (nginx, media upload path only).
- Variants: `480.webp`, `960.webp`, `1600.webp` (WebP quality 82), `1600.jpg` (JPEG 85 on white); model `model.glb` stored byte-for-byte.
- Storage keys: `catalog/{productId:N}/{mediaId:N}/{variant}`; same key regex as Part 15 (`^[a-z0-9][a-z0-9/._-]*$`, no `..`).
- Public URL: `/api/v1/public/media/{id}/{hash8}/{variant}`, where `hash8` = first 8 hex chars of `hash`. Headers: `Cache-Control: public, max-age=31536000, immutable`, `ETag`, `X-Content-Type-Options: nosniff`, `Content-Security-Policy: default-src 'none'; sandbox`, `Cross-Origin-Resource-Policy: same-origin`. Content type comes from the variant name.
- Stable share cover: `/api/v1/public/products/{slug}/cover.jpg`, `Cache-Control: public, max-age=3600`, ETag/304.
- Permissions: read = any signed-in user; write = `catalog.edit` (`Permissions.CatalogEdit`); public = anonymous + `RateLimitPolicies.PublicRead`.
- **A media change never changes the product's `version`** (spec §2.1); it only drops the caches `products`, `products:{productId}` and `public-catalog`, and publishes the topic `products` with id = productId.
- GLB extension allow-list (spec §8): `KHR_draco_mesh_compression`, `EXT_meshopt_compression`, `KHR_mesh_quantization`, `KHR_texture_transform`, `KHR_materials_emissive_strength`, `KHR_materials_clearcoat`, `KHR_materials_ior`, `KHR_materials_specular`, `KHR_materials_sheen`, `KHR_materials_transmission`, `KHR_materials_volume`, `EXT_texture_webp`, `KHR_lights_punctual`.
- MinIO: image `cgr.dev/chainguard/minio` and `cgr.dev/chainguard/minio-client`, **pinned by `@sha256:` digest** (resolve once in Task 4 with `docker pull` + `docker inspect --format '{{index .RepoDigests 0}}'`, then reuse the same digests in tests and compose). The bucket is `rawaq-files`, private, with versioning on and noncurrent versions expiring after 30 days. Users: `rawaq-api` gets Get/Put/Delete/ListBucket on that bucket only (no `DeleteObjectVersion`); `rawaq-backup` gets read only. No published port 9000; the console stays on `127.0.0.1:9001`.
- Error codes (Arabic messages, same style as `ProductErrors`):
  - 400: `Media.TypeNotAllowed` (+`allowed`), `Media.TooLarge` (+`maxBytes`), `Media.Empty`, `Media.Unreadable`, `Media.TooSmall` (+`minSide`), `Media.Invalid` (+`failedRules`), `Media.OrderMismatch`, `Media.ModelInvalid` (+`reason`).
  - 422: `Media.ColorNotOnProduct`.
  - 409: `Media.LimitReached` (+`limit`), `Media.CoverConflict` (Task 7).
  - 404: `Media.NotFound`.

## Review Focus

1. **A broken or hostile GLB must give 400, never 500.** Examples: a truncated file, a chunk length past the end or above `int.MaxValue`, JSON nested 1,000 levels deep, invalid UTF-8, or an accessor index out of range. The tests go in Task 2.
2. **Uploading to a product that was just deleted gives 404 `Product.NotFound`.** It must not give 500, and it must not leave files behind. The test goes in Task 6.
3. **Two parallel "make cover" requests on different photos never leave two covers and never give 500.** One request gets 200, and the other gets 200 or 409. The test goes in Task 7.
4. **A public GLB download is streamed from S3, not buffered.** `S3FileStore.OpenReadAsync` must not return a `MemoryStream`. The test goes in Task 4.
5. **A photo tagged with a colour that is still on the product but whose lookup was later turned inactive is still accepted and still shown.** R6 checks membership in the product, not whether the colour is active. The test goes in Task 6.

---

## Backend (rawaq-api)

### Task 1: Domain: `ProductMedia` entity, limits, keys, errors

**Files:**
- Create: `src/Rawaq.Domain/Catalog/Media/ProductMedia.cs`, `MediaKind.cs`, `MediaVariant.cs`, `ProductMediaDraft.cs`, `ProductMediaLimits.cs`, `ProductMediaKeys.cs`, `ProductMediaErrors.cs`
- Test: `tests/Rawaq.Domain.UnitTests/Catalog/ProductMediaTests.cs`

**Interfaces:**
- Produces:
  - `enum MediaKind { Photo, Model }` (kebab: `photo`, `model`).
  - `enum MediaVariant { W480, W960, W1600, Jpg1600, Model }` with `static class MediaVariants { string FileName(MediaVariant); MediaVariant? Parse(string fileName); string ContentType(MediaVariant); IReadOnlyList<MediaVariant> For(MediaKind) }`. File names: `480.webp`, `960.webp`, `1600.webp`, `1600.jpg`, `model.glb`. Types: `image/webp`, `image/jpeg`, `model/gltf-binary`.
  - `record ProductMediaDraft(Guid Id, Guid ProductId, MediaKind Kind, string? Color, bool IsCover, short SortOrder, string? AltAr, string? AltEn, string? TintMaterial, string Hash, string OriginalName, long Size, int? Width, int? Height, int? Triangles, int? TextureCount)`.
  - `class ProductMedia : AuditableEntity` with properties matching the spec §2.1 columns, plus:
    - `static Result<ProductMedia> Create(ProductMediaDraft d)`
    - `Result Edit(string? color, string? altAr, string? altEn, string? tintMaterial, DateTimeOffset at, Guid? by)`
    - `void SetCover(bool on, DateTimeOffset at, Guid? by)`
    - `void MoveTo(short sortOrder, DateTimeOffset at, Guid? by)`
    - `void Delete(DateTimeOffset at, Guid? by)` (sets `DeletedAt`/`DeletedBy`, clears `IsCover`)
    - `bool IsLive => DeletedAt == null`
    - `string Hash8 => Hash[..8]`
  - `ProductMediaLimits`: the constants in Global Constraints, plus `PurgeAfterDays = 30`, `OrphanAfterHours = 24`, `MaxPerSweep = 500`, `AltMax = 150`, `TintMax = 64`, `MaxRequestBytes = 26 * 1024 * 1024`.
  - `ProductMediaKeys`: `string Prefix(Guid productId, Guid mediaId)` → `catalog/{productId:N}/{mediaId:N}`; `string For(Guid productId, Guid mediaId, MediaVariant v)`; `const string Root = "catalog/"`.
  - `ProductMediaErrors`: the codes listed in Global Constraints, each with a `/// <summary>R#.</summary>`.

- [ ] **Step 1: Write the failing tests** in `ProductMediaTests`:
  - `Create_photo_with_colour_is_valid`
  - `Create_model_with_colour_fails_Media_Invalid` (`failedRules` contains `color`)
  - `Create_model_as_cover_fails_Media_Invalid`
  - `Alt_longer_than_150_fails`
  - `Tint_on_photo_fails` and `Tint_longer_than_64_fails`
  - `Delete_clears_cover_and_sets_DeletedAt`
  - `Keys_are_lower_case_without_dashes_in_guids`, asserting `ProductMediaKeys.For(p, m, MediaVariant.W960) == $"catalog/{p:N}/{m:N}/960.webp"`
  - `Variant_parse_round_trips`: every variant parses back, `"x.png"` → null
- [ ] **Step 2: Run** `dotnet test tests/Rawaq.Domain.UnitTests --filter "FullyQualifiedName~ProductMediaTests"`. Expected: build FAIL (types missing).
- [ ] **Step 3: Implement the types above.** Validation goes in a `static Result Validate(ProductMediaDraft)` that returns `ProductMediaErrors.Invalid(failedRules)`, the same pattern as `Product.Validate`.
- [ ] **Step 4: Run the same command.** Expected: PASS.
- [ ] **Step 5: Commit** `git commit -m "Part 28 domain: product media entity, limits, keys and errors"`

### Task 2: `GlbInspector` (pure, R9)

**Files:**
- Create: `src/Rawaq.Domain/Catalog/Media/GlbInspector.cs`, `GlbInfo.cs`, `GlbImage.cs`
- Test: `tests/Rawaq.Domain.UnitTests/Catalog/GlbInspectorTests.cs`, plus a helper `tests/Rawaq.Domain.UnitTests/Catalog/GlbBuilder.cs` that builds GLB bytes from a JSON object and an optional BIN payload (the tests never use binary fixtures).

**Interfaces:**
- Produces:
  - `static class GlbInspector { Result<GlbInfo> Inspect(ReadOnlySpan<byte> glb, string? tintMaterial) }`
  - `record GlbInfo(int Triangles, int Nodes, int Materials, IReadOnlyList<string> MaterialNames, IReadOnlyList<GlbImage> Images)`
  - `record GlbImage(string MimeType, int Offset, int Length)`, with the offset and length inside the whole GLB byte array.
  - On failure: `ProductMediaErrors.ModelInvalid(reason)` with `reason` one of `bad-header`, `bad-length`, `bad-chunk`, `bad-json`, `external-uri`, `too-many-triangles`, `too-many-nodes`, `too-many-materials`, `texture-type`, `extension-not-allowed`, `tint-material-missing`. Texture *dimensions* are checked by the handler (Task 6) through `IImageProcessor.Probe`.

- [ ] **Step 1: Write the failing tests:**
  - `Valid_minimal_glb_passes`: a single triangle (indices accessor count 3), 1 node, 1 material named `leaf`. Asserts `Triangles == 1`, `MaterialNames == ["leaf"]`.
  - `Magic_not_glTF_is_bad_header`; `Version_1_is_bad_header`
  - `Declared_total_length_differs_from_bytes_is_bad_length`
  - `Chunk_length_past_end_is_bad_chunk`; `Chunk_length_above_int_max_is_bad_chunk`; `Second_chunk_not_BIN_is_bad_chunk`
  - `Json_not_utf8_is_bad_json`; `Json_nested_1000_levels_is_bad_json` (Review Focus 1)
  - `Buffer_with_https_uri_is_external_uri`; `Buffer_with_data_uri_is_external_uri`; `Image_with_uri_is_external_uri`
  - `Image_mime_gif_is_texture_type`
  - `ExtensionsRequired_KHR_texture_basisu_is_extension_not_allowed`; `ExtensionsUsed_KHR_draco_passes`
  - `Triangles_500001_is_too_many_triangles`: one primitive, mode 4, indices accessor `count` 1,500,003
  - `Triangle_strip_counts_count_minus_two`: mode 5 with a position count of 10 gives 8
  - `Accessor_index_out_of_range_is_bad_json` (Review Focus 1)
  - `Tint_material_missing_is_tint_material_missing`; `Tint_material_present_passes`
- [ ] **Step 2: Run** `dotnet test tests/Rawaq.Domain.UnitTests --filter "FullyQualifiedName~GlbInspectorTests"`. Expected: FAIL.
- [ ] **Step 3: Implement `Inspect`.**
  - Header: 12 bytes, `magic == 0x46546C67`, `version == 2`, `length == glb.Length`.
  - Chunk 0: type `JSON` (`0x4E4F534A`). An optional chunk 1 must be type `BIN\0` (`0x004E4942`). There are no further chunks, and every length is checked against the remaining bytes before slicing.
  - Parse JSON with `JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 64 })`. Catch `JsonException` and `DecoderFallbackException` and return `bad-json`.
  - Reject any `uri` property on `buffers[*]` or `images[*]`.
  - Triangles: for each `meshes[*].primitives[*]`, take `count` = the indices accessor count, or the `POSITION` accessor count when there are no indices. Mode 4 (default) adds `count / 3`; modes 5 and 6 add `max(0, count - 2)`; other modes add 0.
  - Images come from `bufferView` → `byteOffset` (inside BIN) + 20 + JSON chunk length + 8.
  - Extensions come from both `extensionsUsed` and `extensionsRequired`, against the allow-list in Global Constraints.
- [ ] **Step 4: Run the tests.** Expected: PASS.
- [ ] **Step 5: Commit** `git commit -m "Part 28 domain: GLB inspector (R9)"`

### Task 3: Image processor: catalogue variants and size probe

**Files:**
- Modify: `src/Rawaq.Application/Abstractions/Files/IImageProcessor.cs`, `src/Rawaq.Infrastructure/Files/SkiaImageProcessor.cs`
- Create: `src/Rawaq.Application/Abstractions/Files/CatalogPhoto.cs`, `CatalogVariant.cs`, `ImageSize.cs`
- Test: `tests/Rawaq.IntegrationTests/Catalog/Media/SkiaCatalogPhotoTests.cs`

**Interfaces:**
- Produces:
  - `CatalogPhoto? ProcessCatalogPhoto(byte[] content)`, which returns `record CatalogPhoto(int Width, int Height, IReadOnlyList<CatalogVariant> Variants)`. Here `record CatalogVariant(MediaVariant Variant, byte[] Content)`; the four photo variants come in `MediaVariants.For(Photo)` order, and Width/Height are the 1600 variant's.
  - `ImageSize? Probe(ReadOnlySpan<byte> content)`, which returns `record ImageSize(int Width, int Height)` from the codec header without decoding pixels.
  - The existing `Process` is unchanged.

- [ ] **Step 1: Write the failing tests.** Reuse `FilesApi.Jpeg(w, h, orientation)` from `tests/Rawaq.IntegrationTests/Files/FilesApi.cs` for test bytes.
  - `Jpeg_4000x3000_orientation6_gives_four_variants_upright`: the 1600 variant is 1200×1600, the 480 variant's longest side is 480, and the WebP bytes start with `RIFF....WEBP`.
  - `Variants_carry_no_exif`: the JPEG variant has no `Exif\0\0` APP1 segment.
  - `Small_image_is_not_upscaled`: a 900×700 input gives a 1600 variant of 900×700.
  - `Transparent_png_is_flattened_on_white`: a corner pixel of the 1600 jpg is white.
  - `Garbage_returns_null`
  - `Probe_reads_png_and_jpeg_size_without_decoding`
- [ ] **Step 2: Run** `dotnet test tests/Rawaq.IntegrationTests --filter "FullyQualifiedName~SkiaCatalogPhotoTests"`. Expected: FAIL.
- [ ] **Step 3: Implement both methods in `SkiaImageProcessor`.**
  - Decode with the existing `Decode` (the max side is `int.MaxValue`, so the full image is decoded) and `Orient`, keeping the `AttachmentLimits.MaxPixels` check.
  - Make each variant with `Fit(upright, side)` then `OnWhite`. WebP uses `SKEncodedImageFormat.Webp` at quality 82; JPEG uses quality 85.
  - `Probe` uses `SKCodec.Create(SKData.CreateCopy(...))` and `codec.Info`.
- [ ] **Step 4: Run the tests.** Expected: PASS.
- [ ] **Step 5: Commit** `git commit -m "Part 28: catalogue photo variants (WebP 480/960/1600 + JPEG) and image size probe"`

### Task 4: File store streaming and listing, tested on real MinIO

**Files:**
- Modify: `src/Rawaq.Application/Abstractions/Files/IFileStore.cs`, `src/Rawaq.Infrastructure/Files/S3FileStore.cs`, `src/Rawaq.Infrastructure/Files/LocalFileStore.cs`, `Directory.Packages.props` (no new package: use the generic `ContainerBuilder` from the existing `Testcontainers` dependency)
- Create: `src/Rawaq.Application/Abstractions/Files/StoredObject.cs`, `src/Rawaq.Infrastructure/Files/S3ResponseStream.cs`, `ops/minio/init.sh`, `ops/minio/api-policy.json`, `ops/minio/backup-policy.json`, `ops/minio/lifecycle.json`, `tests/Rawaq.IntegrationTests/Infrastructure/MinioFixture.cs`, `tests/Rawaq.IntegrationTests/Infrastructure/MinioImages.cs`
- Test: `tests/Rawaq.IntegrationTests/Files/S3FileStoreTests.cs`

**Interfaces:**
- Produces:
  - `IFileStore.ListAsync(string prefix, CancellationToken ct) → Task<IReadOnlyList<StoredObject>>`, with `record StoredObject(string Key, long Size, DateTimeOffset LastModified)`.
  - `OpenReadAsync` keeps its signature. S3 returns `S3ResponseStream` (it wraps `GetObjectResponse`, disposes it with the stream, and its `Length` = `ContentLength`).
  - `MinioFixture`: an xUnit collection fixture that starts MinIO (generic `ContainerBuilder`: image `MinioImages.Server`, env `MINIO_ROOT_USER`/`MINIO_ROOT_PASSWORD`, command `server /data --address :9000`, wait for HTTP 200 on `/minio/health/live`). It then runs `ops/minio/init.sh` in a `MinioImages.Client` container on the same network. It exposes `Endpoint`, `ApiAccessKey`/`ApiSecretKey`, `BackupAccessKey`/`BackupSecretKey`, `RootAccessKey`/`RootSecretKey` and `Bucket = "rawaq-files"`.
  - `ops/minio/init.sh` (idempotent; it reads `MINIO_ROOT_USER`, `MINIO_ROOT_PASSWORD`, `MINIO_API_KEY`, `MINIO_API_SECRET`, `MINIO_BACKUP_KEY`, `MINIO_BACKUP_SECRET` and `MINIO_URL`) runs:

```sh
mc alias set rawaq "$MINIO_URL" "$MINIO_ROOT_USER" "$MINIO_ROOT_PASSWORD"
mc mb --ignore-existing rawaq/rawaq-files
mc anonymous set none rawaq/rawaq-files
mc version enable rawaq/rawaq-files
mc ilm import rawaq/rawaq-files < /ops/lifecycle.json      # NoncurrentVersionExpiration 30 days + ExpiredObjectDeleteMarker
mc admin policy create rawaq rawaq-api /ops/api-policy.json # s3:GetObject, s3:PutObject, s3:DeleteObject on rawaq-files/*; s3:ListBucket on rawaq-files
mc admin policy create rawaq rawaq-backup /ops/backup-policy.json  # s3:GetObject + s3:ListBucket only
mc admin user add rawaq "$MINIO_API_KEY" "$MINIO_API_SECRET" && mc admin policy attach rawaq rawaq-api --user "$MINIO_API_KEY"
mc admin user add rawaq "$MINIO_BACKUP_KEY" "$MINIO_BACKUP_SECRET" && mc admin policy attach rawaq rawaq-backup --user "$MINIO_BACKUP_KEY"
```

- [ ] **Step 1: Resolve the image digests.** Run `docker pull cgr.dev/chainguard/minio:latest`, `docker pull cgr.dev/chainguard/minio-client:latest`, then `docker inspect --format '{{index .RepoDigests 0}}' <image>` for each. Write both `…@sha256:…` strings into `MinioImages.Server` and `MinioImages.Client`.
- [ ] **Step 2: Write the failing tests** (using the `rawaq-api` user's credentials):
  - `S28_18_save_open_delete_roundtrip`
  - `S28_18_open_missing_returns_null`
  - `S28_18_list_pages_past_1000_keys`: write 1,005 small keys under `t/list/` and assert `ListAsync("t/list/").Count == 1005`
  - `S28_18_open_is_streamed_not_buffered` (Review Focus 4): write 1 MB; the returned stream `is not MemoryStream` and `Length == 1_048_576`
  - `S28_19_api_user_cannot_create_bucket_or_write_elsewhere`: `PutBucket` → `AccessDenied`; `PutObject` into a bucket made by root → `AccessDenied`
  - `S28_19_api_user_cannot_delete_object_versions`: `DeleteObject` with an explicit `VersionId` → `AccessDenied`
  - `S28_19_backup_user_is_read_only`: get works, put → `AccessDenied`
  - `S28_19_bucket_is_not_anonymous`: an anonymous HTTP GET of an object → 403
  - `Local_list_returns_keys_under_prefix`
- [ ] **Step 3: Run** `dotnet test tests/Rawaq.IntegrationTests --filter "FullyQualifiedName~S3FileStoreTests"`. Expected: FAIL.
- [ ] **Step 4: Implement** the policies, lifecycle, init script, fixture, `ListAsync` (S3: `ListObjectsV2` looping on `IsTruncated`/`ContinuationToken`; local: `Directory.EnumerateFiles` under `PathOf(prefix)` that tolerates a missing folder), and the streamed `OpenReadAsync`.
- [ ] **Step 5: Run the tests.** Expected: PASS. Also run `dotnet test tests/Rawaq.IntegrationTests --filter "FullyQualifiedName~Files"` and expect it still green (Part 15 on local).
- [ ] **Step 6: Commit** `git commit -m "Part 28: S3 store streams and lists, MinIO init (private bucket, versioning, 30-day noncurrent expiry, least-privilege users), tested on MinIO"`

### Task 5: Storage: table, migration, usage counter

**Files:**
- Create: `src/Rawaq.Infrastructure/Persistence/Configurations/Catalog/ProductMediaConfiguration.cs`, `src/Rawaq.Application/Features/Catalog/Media/Common/ProductMediaUsageCounter.cs`, migration `src/Rawaq.Infrastructure/Persistence/Migrations/<timestamp>_Part28ProductMedia.cs`
- Modify: `src/Rawaq.Application/Abstractions/Data/IApplicationDbContext.cs` and `ApplicationDbContext.cs` (`DbSet<ProductMedia> ProductMedia`), `src/Rawaq.Infrastructure/Catalog/CatalogChangeMap.cs`
- Test: `tests/Rawaq.IntegrationTests/Catalog/Media/ProductMediaSchemaTests.cs`

**Interfaces:**
- Consumes: `ProductMedia` (Task 1).
- Produces:
  - Table `catalog.product_media`, exactly as spec §2.1. It has a composite FK `(color_kind, color)` to the lookups using the same `PinnedLookupExtensions` helper the `product_colors` configuration uses, the CHECKs, the two unique partial indexes and the two partial indexes.
  - `CatalogChangeMap` adds `Map<ProductMedia>("products", m => m.ProductId, _ => ["public-catalog"])`.
  - `ProductMediaUsageCounter`, the same shape as `ProductUsageCounter`: source `product-media`, counting live photos per `door-color` code. It is registered where `ProductUsageCounter` is.

- [ ] **Step 1: Write the failing tests:**
  - `Second_live_cover_on_same_product_violates_unique_index`: insert directly through the `DbContext` and assert `DbUpdateException`
  - `Second_live_model_violates_unique_index`
  - `Soft_deleted_cover_does_not_count`
  - `Deleting_product_cascades_media_rows`
  - `S28_15_deleting_a_door_color_used_by_a_live_photo_is_409_with_usage`: `DELETE /lookups/...` → 409 with `usage` containing `{source:"product-media", n:1}`; follow the existing door-color usage test in `tests/Rawaq.IntegrationTests/MasterData`
- [ ] **Step 2: Add the migration.** Run `dotnet ef migrations add Part28ProductMedia -p src/Rawaq.Infrastructure -s src/Rawaq.Api`. Expected: a migration with one `CreateTable` plus the indexes.
- [ ] **Step 3: Run** `dotnet test tests/Rawaq.IntegrationTests --filter "FullyQualifiedName~ProductMediaSchemaTests"`. Expected: PASS once the configuration matches. The fixture applies migrations to an empty database, which is this stage's exit criterion.
- [ ] **Step 4: Commit** `git commit -m "Part 28 storage: catalog.product_media, indexes, change map and colour usage"`

### Task 6: Upload command (photo + model) and endpoint (R1–R7, R9, R10)

**Files:**
- Create:
  - `src/Rawaq.Application/Features/Catalog/Media/Commands/UploadProductMedia/UploadProductMediaCommand.cs` and `UploadProductMediaCommandHandler.cs`
  - `src/Rawaq.Application/Features/Catalog/Media/Common/ProductMediaService.cs`, `MediaResponse.cs`, `ProductMediaMapping.cs`, `MediaSniffer.cs`
  - `src/Rawaq.Api/Endpoints/Catalog/Media/UploadProductMedia/UploadProductMediaEndpoint.cs`, `src/Rawaq.Api/Endpoints/Catalog/Media/MediaTags.cs`
- Test: `tests/Rawaq.IntegrationTests/Catalog/Media/MediaApi.cs` (helpers: `UploadAsync(client, productId, bytes, kind, color?, tint?, isCover?)`, `ListAsync`, `PatchAsync`, `ReorderAsync`, `DeleteAsync`, `Glb(...)` reusing the `GlbBuilder` logic copied into the test project), `tests/Rawaq.IntegrationTests/Catalog/Media/UploadMediaTests.cs`

**Interfaces:**
- Consumes: Tasks 1–5; `IFileStore.SaveAsync/DeleteAsync`, `IImageProcessor.ProcessCatalogPhoto/Probe`, `GlbInspector.Inspect`, `FileSniffer.Detect`. `MediaSniffer` = `FileSniffer` + GLB magic; `FileSniffer` is `internal` in `Features.Files.Common`, so call it from the same assembly.
- Produces:
  - `UploadProductMediaCommand(Guid ProductId, MediaKind? Kind, string? Color, string? AltAr, string? AltEn, string? TintMaterial, bool? IsCover, string? FileName, Stream? Content, long? Length) : ICommand<MediaResponse>`, with `catalog.edit` checked through the same permission attribute or guard `UpdateProductCommand` uses.
  - `MediaResponse` = the spec §5 shape (`colorOnProduct` computed against `product.ColorCodes`).
  - `ProductMediaService.UploadAsync(...)` does, in order: product exists (R1), live count (R4), size (R3), read bytes (the `ReadAsync` pattern from `AttachmentService`), sniff (R2), then process or inspect (R5/R9, with `Probe` on every `GlbImage` ≤ 4096), colour ∈ `product.ColorCodes` (R6), cover rule (R7), then the files, then the row in one `SaveChangesAsync`, deleting the keys on failure (R10). A new model soft-deletes the previous live model in the same save.
  - Endpoint `POST /api/v1/products/{id:guid}/media` (multipart, `DisableAntiforgery`, `RequestSizeLimit(ProductMediaLimits.MaxRequestBytes)`) → `ToCreatedETagResult(response, m => m.Version, m => $"/api/v1/products/{id}/media/{m.Id}")`.

- [ ] **Step 1: Write the failing tests** (S# names, the same style as `AttachmentTests`):
  - `S28_1_jpeg_with_exif_gives_four_variants_and_first_becomes_cover`: assert `isCover`, `width == 1200`, `height == 1600`, and the four keys exist in the store
  - `S28_2_text_as_jpg_svg_small_and_oversize_are_refused`: codes `Media.TypeNotAllowed` ×2, `Media.TooSmall`, `Media.TooLarge`
  - `S28_3_thirteenth_photo_is_409_then_accepted_after_delete`
  - `S28_4_colour_not_on_product_is_422_and_on_product_is_201`
  - `S28_5_valid_glb_201_external_uri_400_text_gltf_400_unlisted_extension_400`
  - `S28_6_second_model_soft_deletes_first_and_missing_tint_material_is_400`
  - `S28_13_without_catalog_edit_upload_is_403_and_anonymous_is_401`
  - `S28_17_db_failure_after_files_leaves_no_row_and_no_files`: register a test `IUnitOfWork` decorator through `factory.CreateHost(configure: …)` that throws on save; assert that `ListAsync("catalog/{p:N}/")` is empty and there is no row
  - `S28_22_upload_does_not_change_product_version`: `GET /products/{id}` ETag, then upload, then `PUT /products/{id}` with that ETag → 200
  - `Upload_to_deleted_product_is_404_and_leaves_no_files` (Review Focus 2)
  - `Photo_tagged_with_inactive_colour_still_on_product_is_201` (Review Focus 5): deactivate the lookup through the API first
- [ ] **Step 2: Run** `dotnet test tests/Rawaq.IntegrationTests --filter "FullyQualifiedName~UploadMediaTests"`. Expected: FAIL.
- [ ] **Step 3: Implement the command, the service and the endpoint** as specified above. The endpoint summary and description are in Arabic, listing the codes like `UploadAttachmentEndpoint`.
- [ ] **Step 4: Run the tests.** Expected: PASS.
- [ ] **Step 5: Commit** `git commit -m "Part 28: upload product photos (per colour) and a GLB model"`

### Task 7: Edit, reorder, delete (R7, R8, R11)

**Files:**
- Create: `Commands/UpdateProductMedia/{UpdateProductMediaCommand,UpdateProductMediaCommandHandler}.cs`, `Commands/ReorderProductMedia/{…Command,…Handler}.cs`, `Commands/DeleteProductMedia/{…Command,…Handler}.cs` under `src/Rawaq.Application/Features/Catalog/Media/`; the matching endpoint folders under `src/Rawaq.Api/Endpoints/Catalog/Media/`; `src/Rawaq.Api/Endpoints/Catalog/Media/Common/{UpdateProductMediaRequest,ReorderProductMediaRequest}.cs`
- Test: `tests/Rawaq.IntegrationTests/Catalog/Media/EditMediaTests.cs`

**Interfaces:**
- Produces:
  - `UpdateProductMediaCommand(Guid ProductId, Guid MediaId, uint Version, Optional<string?> Color, Optional<string?> AltAr, Optional<string?> AltEn, Optional<bool> IsCover, Optional<string?> TintMaterial)`. "Absent = unchanged, null = clear": use whatever optional/patch type the project already has. Search `Optional<` and `JsonElement` PATCH handling in `src/Rawaq.Api/Endpoints`, and if none exists, read the body as `JsonElement` in the endpoint and map it.
  - `PATCH /api/v1/products/{id}/media/{mediaId}` (If-Match on the media version) → `MediaResponse` + ETag.
  - `PUT /api/v1/products/{id}/media/order` body `{ ids: Guid[] }` with no If-Match → `{ items: MediaResponse[] }`.
  - `DELETE /api/v1/products/{id}/media/{mediaId}` (If-Match) → 204. Deleting the cover promotes the lowest `sort_order` live photo.
  - Setting `isCover: true` clears the previous cover in the **same** `SaveChangesAsync`. A unique-index violation (`DbUpdateException` with Postgres `23505` on the cover index) maps to `Error.Conflict("Media.CoverConflict", …)` → 409.

- [ ] **Step 1: Write the failing tests:**
  - `S28_7_set_cover_moves_star_and_delete_cover_promotes_first`
  - `S28_8_order_missing_extra_or_duplicate_id_is_400_and_full_set_is_200`
  - `S28_14_patch_without_if_match_is_428_and_stale_is_412`
  - `S28_13_without_catalog_edit_patch_reorder_delete_are_403_and_list_is_200`
  - `Patch_colour_to_one_not_on_product_is_422`
  - `Patch_absent_field_keeps_value_and_null_clears_it`
  - `Parallel_set_cover_never_leaves_two_covers` (Review Focus 3): two `Task.WhenAll` PATCHes on two photos. Each status is 200 or 409, and exactly one live cover remains in the database.
- [ ] **Step 2: Run** `dotnet test tests/Rawaq.IntegrationTests --filter "FullyQualifiedName~EditMediaTests"`. Expected: FAIL.
- [ ] **Step 3: Implement the commands and endpoints.**
- [ ] **Step 4: Run the tests.** Expected: PASS.
- [ ] **Step 5: Commit** `git commit -m "Part 28: edit, reorder and delete product media"`

### Task 8: Reads and serving: lists, admin bytes, public bytes, share cover, media on product responses (R12–R14, R17)

**Files:**
- Create:
  - `src/Rawaq.Application/Features/Catalog/Media/Queries/GetProductMedia/{…Query,…Handler}.cs`, `Queries/GetMediaContent/{GetMediaContentQuery,GetMediaContentQueryHandler,MediaContent}.cs`, `Queries/GetPublicMediaContent/{…}.cs`, `Queries/GetPublicCover/{…}.cs`
  - `Common/ProductMediaReader.cs`, `Common/PublicPhoto.cs`, `Common/PublicModel.cs`, `Common/ProductMediaSet.cs`, `Common/ProductMediaUrls.cs`
  - `src/Rawaq.Api/Infrastructure/MediaResults.cs`; endpoint folders `GetProductMedia`, `GetMediaContent`, `GetPublicMediaContent`, `GetPublicCover`
- Modify: `PublicProduct.cs`, `PublicProductMapping.cs`, `GetPublicProductsQueryHandler.cs`, `GetPublicProductQueryHandler.cs`, `ProductResponse.cs`, `ProductListItem.cs`, `ProductMapping.cs`, `GetProductsQueryHandler.cs`, `GetProductByIdQueryHandler.cs`
- Test: `tests/Rawaq.IntegrationTests/Catalog/Media/ServeMediaTests.cs`

**Interfaces:**
- Produces:
  - `ProductMediaUrls.Public(Guid id, string hash8, MediaVariant v)` → `/api/v1/public/media/{id}/{hash8}/{file}`; `ProductMediaUrls.Cover(string slug)` → `/api/v1/public/products/{slug}/cover.jpg`
  - `PublicPhoto(Guid Id, string? Color, LocalizedAlt Alt, int Width, int Height, PublicPhotoSrc Src)`, where `Src` serialises as `{ "480", "960", "1600", "jpg" }` (`[JsonPropertyName]`) and `Alt` = `{ ar, en }` falling back to the product name
  - `PublicModel(string Src, long Size, string? TintMaterial)`
  - `ProductMediaSet` = list shape `{ cover, hasModel, photoCount }` / detail shape `{ photos, model }`: two records, `MediaSummary` and `MediaDetail`
  - `ProductMediaReader.SummariesAsync(IReadOnlyCollection<Guid> productIds, bool publicOnly, ct)` and `DetailAsync(Guid productId, bool publicOnly, ct)`: one query each; `publicOnly` applies R14 (colour NULL or in the product's current colours)
  - `MediaResults.ToPublicMediaResult(...)` / `ToAdminMediaResult(...)` set the headers from Global Constraints (admin: `private, max-age=3600`), handle 304 on `If-None-Match`, and stream with `Results.Stream`
  - Routes: `GET /products/{id}/media`, `GET /products/{id}/media/{mediaId}/{variant}`, `GET /public/media/{id:guid}/{hash8}/{variant}`, `GET /public/products/{slug}/cover.jpg` (anonymous + `PublicRead`)

- [ ] **Step 1: Write the failing tests:**
  - `S28_9_public_bytes_have_immutable_cache_and_security_headers_wrong_hash_404_and_304`
  - `S28_10_inactive_product_public_404_admin_200_deleted_media_404_both`
  - `S28_11_public_detail_lists_photos_cover_first_and_hides_colours_removed_from_product`: admin list still has it with `colorOnProduct:false`
  - `S28_12_media_change_refreshes_public_read_and_publishes_products_event`: use `SseClient` + `DrainOutboxAsync` like `S03.3`
  - `S28_20_public_read_limit_gives_429`: `CreateHost(configure: b => b.UseSetting("RateLimiting:PublicRead:PermitLimit","3"))`; the 4th call is 429
  - `S28_21_share_cover_follows_current_cover_and_404_without_one`
  - `Model_is_served_as_gltf_binary_inline`
  - `Admin_list_items_carry_media_summary_with_public_urls`
- [ ] **Step 2: Run** `dotnet test tests/Rawaq.IntegrationTests --filter "FullyQualifiedName~ServeMediaTests|FullyQualifiedName~PublicCatalogTests|FullyQualifiedName~ProductTests"`. Expected: the new tests FAIL and the old ones PASS.
- [ ] **Step 3: Implement the readers, queries and endpoints, and extend the product responses** with `Media`.
- [ ] **Step 4: Run the same command.** Expected: all PASS (existing catalog tests included: the response shape only gains a field).
- [ ] **Step 5: Commit** `git commit -m "Part 28: serve product media (public hashed URLs, admin, share cover) and add media to product responses"`

### Task 9: Sweeper (R16)

**Files:**
- Create: `src/Rawaq.Infrastructure/Catalog/CatalogMediaSweeper.cs` (a `BackgroundService`, the same shape as `SessionCleanupService`: daily at 00:30 UTC, advisory `LockKey = 7_301_028`, `ProcessorEnabled` gate)
- Modify: `src/Rawaq.Infrastructure/DependencyInjection.cs` (`AddHostedService` + `AddSingleton` so tests can call it)
- Test: `tests/Rawaq.IntegrationTests/Catalog/Media/MediaSweepTests.cs`

**Interfaces:**
- Produces: `public Task<SweepResult> RunOnceAsync(CancellationToken ct)` with `record SweepResult(int Purged, int Orphans)`.
  - (1) Load up to 500 rows with `DeletedAt < now - 30d`, **delete the rows and `SaveChanges` first**, then delete each row's keys (`MediaVariants.For(kind)`), ignoring failures.
  - (2) `ListAsync("catalog/")`: keys whose `{mediaId}` segment has no row (live or soft-deleted) and whose `LastModified < now - 24h` are deleted, up to 500.
  - It uses its own `IServiceScopeFactory` scope (DbContext + `IFileStore`) and `IClock` (tests use the fake clock from `TestDoubles`).

- [ ] **Step 1: Write the failing tests:**
  - `S28_16_deleted_product_files_are_swept_after_24h_not_before`
  - `S28_16_soft_deleted_31_days_purged_10_days_kept`
  - `Sweep_never_leaves_a_row_without_files`: a store fake that throws on delete; the row is gone and the keys remain to be swept next time
  - `Second_instance_holding_the_lock_returns_zero`
- [ ] **Step 2: Run** `dotnet test tests/Rawaq.IntegrationTests --filter "FullyQualifiedName~MediaSweepTests"`. Expected: FAIL.
- [ ] **Step 3: Implement `CatalogMediaSweeper`.**
- [ ] **Step 4: Run the tests.** Expected: PASS.
- [ ] **Step 5: Commit** `git commit -m "Part 28: daily catalogue media sweeper (purge after 30 days, orphan keys after 24h)"`

### Task 10: Part 15 files migration tool (spec §2.6)

**Files:**
- Create: `src/Rawaq.Infrastructure/Files/Migration/FilesMigrator.cs`, `FilesMigrationOptions.cs`, `FilesMigrationReport.cs`, `src/Rawaq.Api/Cli/FilesCommand.cs`
- Modify: `src/Rawaq.Api/Program.cs`: before `app.Run()`, if `args` starts with `files migrate`, run `FilesCommand.RunAsync(app.Services, args)` and `return` its exit code; no web host is started
- Test: `tests/Rawaq.IntegrationTests/Files/FilesMigrationTests.cs` (local temp dir + `MinioFixture`)

**Interfaces:**
- Produces:
  - `FilesMigrator(IApplicationDbContext db, ILogger log)`
  - `Task<FilesMigrationReport> RunAsync(IFileStore source, IFileStore target, bool verifyOnly, CancellationToken ct)`, where `record FilesMigrationReport(int Copied, int Skipped, int Missing, int Mismatched, int Orphans, IReadOnlyList<string> Problems)` and `bool Ok => Missing == 0 && Mismatched == 0`
  - Both stores are built from `Files:Local` and `Files:S3` regardless of `Files:Provider`; `--reverse` swaps them
  - Per `files.attachments` row (live and soft-deleted):
    - the main key: copy unless the target has the same size + sha256; read it back from the target and compare sha256 with the row's `sha256`
    - the thumbnail key: compare with the source bytes' sha256
  - Then every source key not covered by a row is copied as an orphan
  - The source is never written or deleted
  - Exit code: `0` when `Ok`, else `2`; the report goes to stdout as one line per problem plus a summary

- [ ] **Step 1: Write the failing test** `S28_23_migrate_copies_verifies_is_rerunnable_reports_damage_and_reverses`, asserting every point of spec S28.23 in order.
- [ ] **Step 2: Run** `dotnet test tests/Rawaq.IntegrationTests --filter "FullyQualifiedName~FilesMigrationTests"`. Expected: FAIL.
- [ ] **Step 3: Implement the migrator and the CLI entry.**
- [ ] **Step 4: Run the test.** Expected: PASS. Also run the CLI by hand: `dotnet run --project src/Rawaq.Api -- files migrate --verify-only` against the dev compose. Expected: a summary line and exit 0.
- [ ] **Step 5: Commit** `git commit -m "Part 28: verified, rerunnable and reversible migration of part 15 files to S3"`

### Task 11: Ops, docs and delivery files

**Files:**
- Modify:
  - `docker-compose.yml` and `docker-compose.full.yml`:
    - service `minio`: image by digest, `command: server /data --console-address :9001`, a volume `miniodata`, **no `ports:` for 9000**, `127.0.0.1:9001:9001` only in the dev file, healthcheck `/minio/health/live`
    - one-shot service `minio-init`: client image, mounts `ops/minio:/ops:ro`, runs `init.sh`, `depends_on: minio: condition: service_healthy`
    - API env `Files__Provider: s3`, `Files__S3__ServiceUrl: http://minio:9000`, `Files__S3__Bucket: rawaq-files`, keys from `${MINIO_API_KEY}`/`${MINIO_API_SECRET}`; `depends_on: minio-init: condition: service_completed_successfully`
    - in the full file, `apifiles` stays mounted **read-only** on the API (`apifiles:/app/data/files:ro`) for the 30-day rollback window
  - `.env.example`: `MINIO_ROOT_USER`, `MINIO_ROOT_PASSWORD`, `MINIO_API_KEY`, `MINIO_API_SECRET`, `MINIO_BACKUP_KEY`, `MINIO_BACKUP_SECRET`, with a comment that each must be a long random value
  - `ops/backup/backup.sh` + the backup service env: after the DB dump, run `rclone sync` from an S3 remote (`RCLONE_CONFIG_MINIO_*` with the `rawaq-backup` keys) to `$BACKUP_OFFSITE_REMOTE:$BACKUP_OFFSITE_PATH/files/`, or to `/backups/files/` when there is no off-site remote
  - `docs/RUNBOOK.md`: a section "نقل ملفات الجزء 15 إلى MinIO" with the six steps of spec §2.6 as exact commands
  - `rawaq-web/nginx.conf`:
    - `proxy_cache_path /var/cache/nginx/media levels=1:2 keys_zone=media:10m max_size=2g inactive=7d use_temp_path=off;`
    - `location /api/v1/public/media/ { proxy_cache media; proxy_cache_valid 200 1d; proxy_cache_valid 404 1m; proxy_ignore_headers Set-Cookie; proxy_hide_header Set-Cookie; … same proxy headers as /api/ … }`
    - `location ~ ^/api/v1/products/[0-9a-f-]+/media$ { client_max_body_size 27m; … }`
- Create: `docs/http/28-product-media.http` (log in, store the token, one example per endpoint including the multipart uploads)

- [ ] **Step 1: Bring the stack up.** Run `docker compose up -d --build` in `rawaq-api`. Expected: `minio-init` exits 0, the API is healthy, and `docker compose ps` shows no published 9000.
- [ ] **Step 2: Smoke test.** Run the `.http` file top to bottom (upload a photo, a model, list, patch, reorder, public bytes, cover, delete). Expected: the statuses the spec lists.
- [ ] **Step 3: Check that MinIO is unreachable from the host.** Run `curl -s -o /dev/null -w "%{http_code}" http://localhost:9000/minio/health/live`. Expected: `000` (connection refused).
- [ ] **Step 4: Run** `docker compose -f docker-compose.yml -f docker-compose.full.yml exec backup backup.sh`. Expected: `files/` appears in the backup target.
- [ ] **Step 5: Commit** (in rawaq-api) `git commit -m "Part 28 ops: MinIO in compose (internal, init, least-privilege users), backup of the bucket, runbook and .http examples"`, and (in rawaq-web) `git commit -m "Part 28: nginx media cache and upload size for product media"`

## Frontend (rawaq-web)

### Task 12: Domain types, mapper, media API

**Files:**
- Create: `src/app/domain/catalog/media.ts`, `src/app/domain/catalog/media.spec.ts`, `src/app/data/http/product-media.api.ts`, `src/app/data/http/product-media.api.spec.ts`, `src/app/data/http/product-media.errors.ts`
- Modify: `src/app/domain/catalog/product.ts` (`media?: ProductMediaSet` on `Product`), `src/app/data/http/catalog.mapper.ts` (+ spec)

**Interfaces:**
- Produces:
  - `media.ts`:
    - `interface PublicPhoto { id: string; color: string | null; alt: { ar: string; en: string }; width: number; height: number; src: { '480': string; '960': string; '1600': string; jpg: string } }`
    - `interface PublicModel { src: string; size: number; tintMaterial: string | null }`
    - `interface ProductMediaSet { cover: PublicPhoto | null; photos: PublicPhoto[]; model: PublicModel | null; hasModel: boolean; photoCount: number }`
    - `interface MediaItem { id; kind: 'photo' | 'model'; color; isCover; sortOrder; altAr; altEn; tintMaterial; originalName; size; width; height; triangles; textureCount; colorOnProduct; version: string }`
    - pure helpers: `photosForColor(set: ProductMediaSet | undefined, color: string): PublicPhoto[]` (the photos of that colour first, then colourless ones; **when the colour has none of its own, only the colourless ones**) and `hasOwnPhotos(set, color): boolean`
  - `ProductMediaApi`: `list(productId)`, `upload(productId, file: Blob, name, opts: { kind; color?; altAr?; altEn?; tintMaterial?; isCover? }, onProgress?)`, `patch(item, changes)`, `reorder(productId, ids)`, `remove(item)`, `objectUrl(productId, mediaId, variant)` (blob cache, the same pattern as `FilesApi.objectUrl`). Error texts are in `product-media.errors.ts` for every `Media.*` code (Arabic + English).

- [ ] **Step 1: Write the failing specs:**
  - `photosForColor`:
    - walnut photos + colourless → walnut first
    - only colourless → those
    - none → `[]`
    - `hasOwnPhotos` false when only colourless
  - mapper: a DTO without `media` → `media` undefined; a DTO with summary → `cover` mapped
  - API: upload posts multipart to `/products/p1/media` with the fields; patch sends `If-Match`; reorder `PUT`s `{ ids }`
- [ ] **Step 2: Run** `npx ng test --watch=false --include "src/app/domain/catalog/media.spec.ts" --include "src/app/data/http/product-media.api.spec.ts" --include "src/app/data/http/catalog.mapper.spec.ts"`. Expected: FAIL.
- [ ] **Step 3: Implement the types, helpers, mapper and API.**
- [ ] **Step 4: Run the same command.** Expected: PASS.
- [ ] **Step 5: Commit** `git commit -m "Part 28 web: product media types, colour selection rule, API client"`

### Task 13: 3D viewer: uploaded GLB with tint

**Files:**
- Modify: `src/app/shared/three/door-engine.ts`, `door-viewer.ts`, `door-viewer.html`, `angular.json` (assets glob: `node_modules/three/examples/jsm/libs/draco/gltf/` → `three/draco/`)
- Create: `src/app/shared/three/glb-model.ts`, `src/app/shared/three/glb-model.spec.ts`

**Interfaces:**
- Produces:
  - `glb-model.ts`:
    - `loadGlb(url: string): Promise<THREE.Group>`, using `GLTFLoader` + `DRACOLoader.setDecoderPath('/three/draco/')` + `MeshoptDecoder`, with no request to any other origin
    - `materialNames(root: THREE.Object3D): string[]`
    - `applyTint(root: THREE.Object3D, materialName: string, hex: string): boolean`, which sets `color` on every material with that name and keeps its `map`
    - `fitToDoor(root, widthCm, heightCm)`, which scales the bounding box height to `heightCm / 100` and stands the model on the floor
  - `DoorEngine.setModel(url: string | null, tintMaterial: string | null): Promise<boolean>`: `false` on any load error, keeping the procedural door. `setSpec` re-applies the tint from `spec.colorId` when a model is shown.
  - `DoorViewer` inputs: `modelUrl = input<string | null>(null)`, `tintMaterial = input<string | null>(null)`. On failure it falls back silently to the procedural door, and the existing WebGL fallback (`<app-door-art>`) stays.

- [ ] **Step 1: Write the failing spec** `glb-model.spec.ts` on hand-built `THREE.Group`s:
  - `applyTint` changes only the named material and returns false when the material is absent
  - `materialNames` is deduplicated
  - `fitToDoor` gives a bounding-box height of 2.1 for 210 cm
- [ ] **Step 2: Run** `npx ng test --watch=false --include "src/app/shared/three/glb-model.spec.ts"`. Expected: FAIL.
- [ ] **Step 3: Implement** `glb-model.ts`, `setModel`, the viewer inputs and the asset copy.
- [ ] **Step 4: Run the spec.** Expected: PASS. Then run `npx ng build`. Expected: no errors, and `dist/rawaq-web/browser/three/draco/draco_decoder.wasm` exists.
- [ ] **Step 5: Commit** `git commit -m "Part 28 web: door viewer shows an uploaded GLB, tinted by the chosen colour, self-hosted Draco"`

### Task 14: Admin: media editor in the product dialog, cover in the catalogue table

**Files:**
- Create: `src/app/features/admin/catalog/product-media-editor.ts`, `.html`, `.scss`, `product-media-editor.spec.ts`
- Modify: `src/app/features/admin/catalog/product-form.ts` (embed the editor; on create, upload queued files after the product save succeeds), `catalog.page.html` (cover thumbnail, else `door-thumb`), `catalog.i18n.ts` (new keys under `catalog.media.*`)

**Interfaces:**
- Consumes: `ProductMediaApi`, `MediaItem` (Task 12); `shrinkImage` from `src/app/shared/util/image-shrink.ts`; `DoorViewer` `modelUrl`/`tintMaterial` and `materialNames` (Task 13).
- Produces: `<app-product-media-editor [productId]="id | null" [savedColors]="string[]" [canEdit]="boolean" (queued)="File[]">`.
  - **No product id yet:** it only queues files. The form calls `editor.flush(productId)` after a successful create, which uploads them one by one with per-file progress. A failed file stays queued with "إعادة المحاولة".
  - **With an id:** it uploads immediately.
  - Grid: cover star, colour select (the saved colours + «كل الألوان»; colours that are added but not saved are disabled with the hint `catalog.media.saveFirst`), alt AR/EN, `cdkDropList` reorder → `reorder`, delete with `Confirm.ask()`, the badge `catalog.media.colorGone` when `!colorOnProduct`.
  - Model slot: an `.glb` picker, a preview via `DoorViewer` with a local `blob:` URL before upload, and a tint-material select filled from `materialNames` of the locally loaded file.
  - No `catalog.edit` → `<app-alert kind="info">` instead of the drop zone.

- [ ] **Step 1: Write the failing spec**, with a fake `ProductMediaApi`:
  - with no id, files queue; `flush('p1')` calls `upload` per file in order and reports progress
  - a failed upload stays queued
  - a colour not in `savedColors` is disabled
  - dropping one item reorders and calls `reorder` with every id
  - without `canEdit` there is no drop zone
- [ ] **Step 2: Run** `npx ng test --watch=false --include "src/app/features/admin/catalog/product-media-editor.spec.ts"`. Expected: FAIL.
- [ ] **Step 3: Implement the editor, the form wiring and the table cover.**
- [ ] **Step 4: Run the spec.** Expected: PASS. Then verify in the browser preview against the dev API: create a product with 2 photos and a GLB, set a colour and a cover, reorder, reload, and everything persists. Take a screenshot.
- [ ] **Step 5: Commit** `git commit -m "Part 28 web: photos and 3D model in the product dialog"`

### Task 15: Public site: list cover, per-colour gallery, 3D button, share image

**Files:**
- Create: `src/app/features/site/doors/door-gallery.ts`, `.html`, `.scss`, `door-gallery.spec.ts`
- Modify: `src/app/features/site/doors/doors.page.html` (+ `.ts`), `door-detail.page.html`, `door-detail.page.ts`, `src/app/features/site/site.i18n.ts`

**Interfaces:**
- Consumes: `photosForColor`, `hasOwnPhotos` (Task 12); `DoorViewer` `modelUrl`/`tintMaterial` (Task 13).
- Produces:
  - `<app-door-gallery [photos]="PublicPhoto[]" [lang]>`: a large `<picture>` (`<source type="image/webp" srcset="… 480w, … 960w, … 1600w" sizes>` + `<img src=jpg width height alt loading>`) and a thumbnail strip of `<button>`s with arrow-key navigation.
  - Door page rule:
    - if `hasOwnPhotos(color)` or there are colourless photos → gallery, plus a «عرض 3D» toggle when `media.model`
    - else → the viewer straight away, with `modelUrl` = `media.model?.src` (uploaded) or null (procedural), tinted by the chosen colour
  - List card: `<picture>` of `media.cover` (`srcset` 480/960, `loading="lazy"`, width/height), else `<app-door-art>` as today.
  - SEO: `image` = the absolute share cover `seo.abs('/api/v1/public/products/' + slug + '/cover.jpg')` when `media.cover`, else the current family render (`door-detail.page.ts` already builds `image` through `this.seo.abs`).

- [ ] **Step 1: Write the failing spec:**
  - the gallery renders `srcset` with three widths, and the `img` has `width`/`height`/`alt`
  - arrow keys move the selection
  - the door page picks the viewer when the colour has no photos and there are no colourless ones (test the decision as a pure `doorStage(set, color): 'gallery' | 'viewer'` helper exported from `door-gallery.ts`)
- [ ] **Step 2: Run** `npx ng test --watch=false --include "src/app/features/site/doors/door-gallery.spec.ts"`. Expected: FAIL.
- [ ] **Step 3: Implement the gallery, the list cover, the door page and the SEO image.**
- [ ] **Step 4: Run the spec.** Expected: PASS. Then verify in the browser preview:
  - `/doors` shows the uploaded cover
  - on `/doors/{slug}`, switching to the colour with photos shows them, and switching to one without shows the tinted model
  - the page `<meta property="og:image">` ends with `/cover.jpg`
  - no console errors and no request to another origin (`read_network_requests`)
  - take screenshots in light + dark, AR + EN
- [ ] **Step 5: Commit** `git commit -m "Part 28 web: door photos per colour, uploaded 3D model and share image on the public site"`

### Task 16: Delivery

**Files:**
- Modify: `rawaq-api/docs/modules/28-product-media.md` (status **مُسلَّم** + a "انحرافات أثناء التنفيذ" section listing any deviation), `rawaq-api/docs/modules/README.md` (row 28 → مُسلَّم)

- [ ] **Step 1: Run** `dotnet build -warnaserror` and `dotnet test` in `rawaq-api`. Expected: everything green, including `Rawaq.ArchitectureTests`.
- [ ] **Step 2: Run** `npx ng test --watch=false` and `npx ng build` in `rawaq-web`. Expected: green.
- [ ] **Step 3: Check every S28.1–S28.23** maps to a passing test name (grep `S28_`). Expected: 23 scenarios found.
- [ ] **Step 4: Update the spec status and deviations, and the README row.** The deviations must list the optional dev-only demo seed of spec §7 (not built by this plan) and any digest or extension change.
- [ ] **Step 5: Commit** `git commit -m "Part 28 delivery: spec status and deviations, README row"` in both repos, and ask the owner before pushing or opening PRs.
