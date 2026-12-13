# الجزء 15: رفع الملفات والصور والتوقيعات — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **مُسلَّم** (2026-12-13؛ المالك طلب البناء للآخر بدون وقفة موافقة، والقرارات بـ §9 قابلة للتصحيح).
> المرجع من الواجهة (للفهم فقط): `features/admin/orders/order-detail.*`، `features/admin/delivery/job-modal.ts`، `features/admin/aftersales/ticket-modal.ts` و`review-modal.ts`،
> `features/admin/surveys/survey-editor.page.*`، `features/site/door` و`features/site/review`. الجزء 17 (تطبيق الفني PWA) بيعتمد على هالجزء.

## 1. الهدف
لحد هلق النظام ما فيه ولا صورة: الفني بيصوّر العطل على تلفونه وبيبعته واتساب، وتوقيع الزبون على الاستلام ورق بيضيع. هالجزء بيعطي النظام **مرفقات** موحّدة:
- **صور** (عطل، قياس، تركيب منتهي…) و**مستندات** (PDF: عقد، مخطط، فاتورة مورّد) و**توقيعات** (PNG من لوحة رسم) على أي سجل من سجلات النظام.
- **تخزين خاص**: الملفات ما بتنخدم إلا من الـ API وبصلاحية **صاحب** المرفق (صور الطلب بـ `orders.view`…)، بدون أي bucket عام.
- **تنظيف الصور**: بيانات EXIF (الموقع والجهاز) بتنشال، الاتجاه بيتصحّح، الصورة الكبيرة بتصغر، وفي **صورة مصغّرة** لكل صورة.
- **توقيع الزبون** على إنجاز مهمة التوصيل/التركيب أو زيارة الصيانة، مع اسم الموقّع وصفته والوقت؛ وإعداد بيخلّي إنجاز المهمة **يطلب** توقيع الزبون.
- **رفع عام محدود**: الزبون بيقدر يرفق لحد N صور مع طلب الصيانة من صفحة الباب (19) ومع تقييمه (25)، بنفس الرموز العامة الموجودة.

بيعتمد على: 00 (`IClock`، الـ outbox، التدقيق، `IUsageCounter`)، 01 (الصلاحيات)، 02 (الإعدادات)، 04/05/06/08/19/20/21/25 (السجلات اللي بتملك المرفقات)، 18 (`IDailyTask`).
بيستعمله: **17** (صور الفني وتوقيع الزبون من التطبيق)، 08 (شرط التوقيع على إنجاز المهمة عبر `IJobCompletionCheck`).

## 2. الجداول — schema جديد `files`

### 2.1 `files.attachments`
| العمود | النوع | قيود |
|---|---|---|
| `id` | uuid PK | v7 |
| `owner_type` | text NOT NULL | CHECK `IN ('order','job','service-ticket','door-unit','survey','survey-opening','review','customer','quote','contract-project')` |
| `owner_id` | uuid NOT NULL | **بدون FK** (المالك من جداول مختلفة)؛ وجوده بينفحص وقت الرفع (R3) |
| `kind` | text NOT NULL | CHECK `IN ('photo','document','signature')` |
| `source` | text NOT NULL | CHECK `IN ('staff','public')` |
| `original_name` | text NOT NULL | 1..200 بعد التنظيف (بدون مسار ولا أحرف تحكّم) |
| `content_type` | text NOT NULL | CHECK `IN ('image/jpeg','image/png','application/pdf')` — **النوع المخزّن** بعد المعالجة، مش اللي قاله المتصفح |
| `size` | bigint NOT NULL | CHECK `> 0` (حجم الملف المخزّن) |
| `sha256` | text NOT NULL | CHECK `~ '^[0-9a-f]{64}$'` (للملف المخزّن؛ أساس الـ ETag) |
| `storage_key` | text NOT NULL | UNIQUE؛ `{owner_type}/{yyyy}/{MM}/{id}.{ext}` |
| `thumbnail_key` | text NULL | `….thumb.jpg` للصور والتوقيعات، NULL للـ PDF |
| `width`، `height` | integer NULL | أبعاد الصورة المخزّنة |
| `caption` | text NULL | ≤ 200 |
| `signer_name` | text NULL | 2..80 |
| `signer_role` | text NULL | CHECK `IN ('customer','technician','storekeeper')` |
| `signed_at` | timestamptz NULL | وقت السيرفر |
| `deleted_at` | timestamptz NULL | حذف ناعم |
| `deleted_by` | uuid NULL | |
| `created_*`، `updated_*`، `version` | | كالعادة (`AuditableEntity`)؛ `created_by` = اللي رفع (NULL للرفع العام) |

- CHECK التوقيع: `(kind = 'signature') = (signer_name IS NOT NULL AND signer_role IS NOT NULL AND signed_at IS NOT NULL)`.
- CHECK: `kind <> 'signature' OR content_type = 'image/png'`؛ `source = 'staff' OR kind = 'photo'`.
- فهرس جزئي `(owner_type, owner_id, created_at) WHERE deleted_at IS NULL` (القائمة والعدّ وعدّادات الاستعمال)؛ فهرس جزئي `(deleted_at) WHERE deleted_at IS NOT NULL` (التنظيف).

### 2.2 تعديلات على أجزاء تانية
| الجدول | التغيير |
|---|---|
| `masterdata.settings` | قسم **المرفقات**: `require_delivery_signature boolean NOT NULL DEFAULT false`، `require_installation_signature boolean NOT NULL DEFAULT false`، `public_photo_limit smallint NOT NULL DEFAULT 5` (CHECK 0..10، 0 = الرفع العام مطفي) |

### 2.3 التخزين (`IFileStore`)
- **قرص محلي افتراضياً** (`Files:Provider = local`): المجلد `Files:Local:Root` (الافتراضي `data/files` نسبة لمجلد التطبيق)، وبـ docker-compose على volume اسمه `apifiles` (`/app/data/files`).
  الكتابة لملف مؤقت وبعدين نقل (ما في ملف نصّه مكتوب)؛ المفتاح من السيرفر بس وبينفحص بـ `^[a-z0-9][a-z0-9/._-]*$` بدون `..`.
- **S3-compatible** (`Files:Provider = s3`، مطفي افتراضياً): `Files:S3:ServiceUrl`، `Bucket`، `Region`، `AccessKey`، `SecretKey`، `ForcePathStyle`. الـ bucket **خاص**؛ ما في روابط موقّعة للمتصفح — كل شي بيمرق من الـ API.
- مكتبة الصور **SkiaSharp** (MIT). **مش ImageSharp** (رخصة Six Labors المقسومة).

### 2.4 العقود اللي بيعرضها الجزء
- **`IAttachments`** (Application/Abstractions/Files):
  - `ListAsync(AttachmentOwner owner, ct)` ← `AttachmentInfo[]` (الحيّة، الأقدم أولاً).
  - `CountAsync(AttachmentOwner owner, AttachmentKind? kind, ct)` ← عدد الحيّة.
  - `HasSignatureAsync(AttachmentOwner owner, SignerRole role, ct)`.
  - `AttachAsync(AttachmentUpload upload, ct)` ← `Result<AttachmentInfo>`: نفس قواعد الرفع (النوع، الحجم، العدد، المعالجة، التخزين) **بدون فحص الصلاحية** (المستدعي بيفحص)، وبيعمل `SaveChanges` لحاله (لأنه بيكتب ملف).
  - `AttachmentOwner(AttachmentOwnerType Type, Guid Id)`.
- **`IJobCompletionCheck`** (Application/Abstractions/Operations، تسجيلات متعددة): `Task<Result> CheckAsync(Job job, CancellationToken)` — `ChangeJobStatus` (08) بينادي كل المسجّلين قبل ما المهمة تصير `done`، وأول فشل بيوقفها. هالجزء بيسجّل فحص التوقيع (R14).
- **عدّادات استعمال** بمصدر `attachments`: `IUsageCounter<Order>`، `IUsageCounter<Customer>`، `IUsageCounter<ContractProject>` (المرفقات الحيّة فقط).

### 2.5 الكاش والأحداث
- `ChangeMap`: `Attachment` ← topic جديد **`files`** بـ **id = `owner_id`** (الحدث بيقول «مرفقات هالسجل تغيّرت»)، tags `files`، `files:{ownerId}`.
- بث الـ topic `files` لأي مسجّل (`TopicPermissions = null`): الحمولة ما فيها غير معرّف السجل المالك.
- قائمة المرفقات **ما بتنكاش** بالسيرفر (استعلام مفهرس صغير)؛ المحتوى بيتخزّن بكاش المتصفح الخاص (R10).

## 3. الصلاحيات
**ما في موديول جديد** (ميزانية البتات). صلاحية المرفق = صلاحية **صاحبه**:

| `owner_type` | القراءة والتنزيل | الرفع والتوقيع والحذف | حذف **توقيع** |
|---|---|---|---|
| `order`، `contract-project` | `orders.view` | `orders.edit` | `orders.delete` |
| `job` | `delivery.view` | `delivery.edit` | `delivery.delete` |
| `service-ticket`، `door-unit`، `review` | `aftersales.view` | `aftersales.edit` | `aftersales.delete` |
| `survey`، `survey-opening`، `quote` | `quotes.view` | `quotes.edit` | `quotes.delete` |
| `customer` | `customers.view` | `customers.edit` | `customers.delete` |
| إعدادات المرفقات | — | `setup.edit` | — |
| الرفع العام (صفحة الباب والتقييم) | — | مجهول (`public-write`) | — |

الروابط نفسها بتطلب مستخدم مسجّل بس؛ **الهاندلر** بيحدّد الصلاحية من نوع المالك (`IPermissionResolver`) وبيرجّع 403 `Attachment.Forbidden`.

## 4. قواعد العمل
| # | القاعدة | الخطأ |
|---|---|---|
| R1 | `ownerType` من القائمة (§2.1)، و`kind` = `photo` أو `document` (التوقيع إله رابط خاص) | `Attachment.Invalid` (400، `failedRules`) |
| R2 | صلاحية الصاحب حسب §3 (قراءة للقائمة والتنزيل، تعديل للرفع والحذف، حذف للتوقيع) | `Attachment.Forbidden` (403) |
| R3 | الصاحب لازم يكون موجود (الطلب، المهمة، الفتحة…) | `Attachment.OwnerNotFound` (404) |
| R4 | **الأنواع من أول بايتات الملف** (مش من الاسم ولا من المتصفح): `photo` = JPEG/PNG/WebP؛ `document` = PDF أو JPEG/PNG/WebP؛ `signature` = PNG. HEIC والباقي مرفوض | `Attachment.TypeNotAllowed` (400، `allowed`) |
| R5 | **الحجم** (قبل المعالجة): صورة ≤ 15 MB، مستند ≤ 20 MB، توقيع ≤ 1 MB، صورة عامة ≤ 10 MB؛ الملف الفاضي مرفوض | `Attachment.TooLarge` (400، `maxBytes`) / `Attachment.Empty` (400) |
| R6 | **العدد الحيّ لكل صاحب**: 40 صورة، 20 مستند، 5 توقيعات | `Attachment.LimitReached` (409، `limit`) |
| R7 | **معالجة الصور**: لازم تنفك (وإلا مرفوضة)، حد 60 ميغابكسل؛ الاتجاه من EXIF بيتطبّق؛ الضلع الأطول ≤ 2560 px (الصور والمستندات الصور)؛ إعادة ترميز JPEG جودة 85 (PNG بيضل PNG) **وبهيك كل EXIF/GPS بيروح**؛ مصغّرة JPEG ≤ 320 px على خلفية بيضا. الـ PDF بيتخزّن متل ما هو (لازم يبلش بـ `%PDF-`) وبدون مصغّرة | `Attachment.Unreadable` (400) |
| R8 | `original_name`: آخر جزء من الاسم، بدون أحرف تحكّم، ≤ 200 (بينقص)، والامتداد بيتصحّح حسب النوع المخزّن؛ `caption` ≤ 200 | `Attachment.Invalid` (400) |
| R9 | **ترتيب الحفظ**: الملف (والمصغّرة) بينكتبوا بالتخزين أولاً وبعدين السطر بالقاعدة؛ إذا فشل الحفظ بالقاعدة الملفات بتنمسح (best effort). `sha256` للملف المخزّن | — |
| R10 | **الخدمة**: `GET /files/{id}/content` و`/thumbnail` بصلاحية القراءة؛ `ETag` = أول 32 حرف من `sha256`، `304` مع `If-None-Match`، `Cache-Control: private, max-age=3600`، `X-Content-Type-Options: nosniff`، `Content-Security-Policy: default-src 'none'; sandbox`، `Content-Disposition` (`inline`، أو `attachment` مع `?download=true`). المرفق المحذوف = غير موجود | `Attachment.NotFound` (404) / `Attachment.NoThumbnail` (404) |
| R11 | **الحذف ناعم** (`deleted_at`) بـ `If-Match`؛ الملف بيضل بالتخزين لحد التنظيف (R17). حذف التوقيع بيطلب صلاحية الحذف للصاحب (§3) | `Attachment.Forbidden` (403) |
| R12 | **التوقيع**: `signerName` 2..80، `signerRole` ∈ `customer|technician|storekeeper`، الصاحب ∈ `job|service-ticket|order|survey`، الصورة PNG (data URL أو base64) ≤ 1 MB وأبعادها ≤ 2000×1200 و**مش فاضية** (≥ 0.2% من البكسلات حبر)؛ `signed_at` = وقت السيرفر | `Attachment.Invalid` (400) / `Attachment.SignatureEmpty` (400) |
| R13 | **عدّاد الاستعمال**: طلب أو عميل أو مشروع إله مرفقات حيّة ما بينحذف (`<X>.InUse` + `usage:[{source:"attachments", n}]`). المرفقات اللي صاحبها انحذف بطريق تاني (مهمة، تذكرة، قياس، فتحة، عرض) بتنظّفها المهمة اليومية (R17) | `Order.InUse` / `Customer.InUse` / `Project.InUse` (409) |
| R14 | **شرط التوقيع**: إذا الإعداد `require_delivery_signature` (لمهمة توصيل) أو `require_installation_signature` (لمهمة تركيب) شغّال، المهمة ما بتصير `done` إلا إذا عليها **توقيع زبون** حيّ (`signer_role = customer`) | `Job.SignatureRequired` (409) |
| R15 | **رفع عام مع طلب الصيانة**: `POST /public/doors/{token}/photos` بيرفق صورة (`photo`، `source = public`) على **الطلب الحيّ** للباب (`open`/`scheduled`)؛ رمز غلط ← 404 متل صفحة الباب؛ ما في طلب حيّ ← 409؛ العدد العام على التذكرة ≥ `public_photo_limit` ← 409؛ `public_photo_limit = 0` ← 409 | `DoorUnit.NotFound` (404) / `Attachment.NoOpenRequest` (409) / `Attachment.LimitReached` (409) / `Attachment.PublicUploadsOff` (409) |
| R16 | **رفع عام مع التقييم**: `POST /public/reviews/{token}/photos` بيرفق على التقييم إذا حالته `submitted` (لسا ما انراجع) وانبعت من **أقل من 24 ساعة**؛ غير هيك ← 409. نفس حد العدد والحجم | `Review.NotFound` (404) / `Attachment.ReviewClosed` (409) |
| R17 | **التنظيف اليومي** (`IDailyTask` `files-cleanup`): (1) المرفقات الحيّة اللي صاحبها (`job`، `service-ticket`، `survey`، `survey-opening`، `quote`) ما عاد موجود بتنحذف ناعم؛ (2) المحذوف ناعماً من **أكتر من 30 يوم** بينمسح ملفه ومصغّرته وسطره نهائياً (سجل التدقيق بيحتفظ بالتاريخ). حد 500 بالتشغيلة | — |
| R18 | الرابط العام ما بيرجّع معرّف ولا رابط الملف: بس `{ count, limit }` | — |

## 5. الروابط
| الرابط | الصلاحية | الطلب | الرد |
|---|---|---|---|
| `GET /api/v1/files` | مسجّل + قراءة الصاحب | `ownerType`، `ownerId`، `kind?` | `{ items: AttachmentResponse[] }`؛ لـ `ownerType=survey` بتنضاف مرفقات فتحاته (كل عنصر فيه `ownerType`/`ownerId`) |
| `GET /api/v1/files/{id}` | قراءة الصاحب | — | `AttachmentResponse` + `ETag` |
| `GET /api/v1/files/{id}/content` | قراءة الصاحب | `download?` | الملف (R10) |
| `GET /api/v1/files/{id}/thumbnail` | قراءة الصاحب | — | `image/jpeg` (R10) |
| `POST /api/v1/files` | تعديل الصاحب | `multipart/form-data`: `ownerType`، `ownerId`، `kind`، `caption?`، `file` | 201 + `Location` + `ETag` + `AttachmentResponse` |
| `POST /api/v1/files/signatures` | تعديل الصاحب | `{ ownerType, ownerId, signerName, signerRole, image }` (`data:image/png;base64,…`) | 201 + `Location` + `ETag` |
| `DELETE /api/v1/files/{id}` | تعديل الصاحب (حذف للتوقيع) + `If-Match` | — | 204 (R11) |
| `PUT /api/v1/settings/files` | `setup.edit` + `If-Match` | `{ requireDeliverySignature, requireInstallationSignature, publicPhotoLimit }` | `SettingsResponse` + `files:{…}` |
| `GET /api/v1/public/files/limits` | مجهول، `public-read` | — | `{ photoLimit, maxPhotoBytes, accept:["image/jpeg","image/png","image/webp"] }` (كاش عام) |
| `POST /api/v1/public/doors/{token}/photos` | مجهول، `public-write`، ≤ 10 MB | `multipart`: `file`، `website` (فخ) | 201 `{ count, limit }`؛ 204 للفخ (R15) |
| `POST /api/v1/public/reviews/{token}/photos` | مجهول، `public-write`، ≤ 10 MB | `multipart`: `file`، `website` (فخ) | 201 `{ count, limit }`؛ 204 للفخ (R16) |
| `POST /api/v1/jobs/{id}/status` (08) | `delivery.edit` | — | يضاف `409 Job.SignatureRequired` (R14) |

`AttachmentResponse` = `{ id, ownerType, ownerId, kind, source, originalName, contentType, size, width?, height?, caption?, hasThumbnail, signer?:{ name, role, signedAt }, createdAt, uploadedBy?, uploadedByName?, version }`.

## 6. البيانات الأولية
- دايماً: الإعدادات بقيمها الافتراضية (من الـ migration): التوقيع مش مطلوب، 5 صور عامة.
- ما في مرفقات تطوير (الملفات بدها بايتات حقيقية بالتخزين).

## 7. سيناريوهات القبول
1. **S15.1** رفع JPEG فيه EXIF (اتجاه 6 + GPS) على طلب ← 201؛ الملف المخزّن JPEG **بدون** EXIF/GPS، أبعاده مقلوبة حسب الاتجاه، وفي مصغّرة ≤ 320 px (R7).
2. **S15.2** صورة 4000×3000 ← المخزّنة 2560×1920 (R7).
3. **S15.3** PDF كمستند ← 201 بنفس البايتات و`sha256` صحيح وبدون مصغّرة؛ `/thumbnail` ← 404 (R7، R10).
4. **S15.4** ملف نصّي اسمه `x.jpg` بنوع `image/jpeg` ← 400 `Attachment.TypeNotAllowed`؛ HEIC ← نفس الشي؛ PDF كـ `photo` ← نفس الشي (R4).
5. **S15.5** صورة أكبر من 15 MB ← 400 `Attachment.TooLarge`؛ ملف فاضي ← 400 `Attachment.Empty` (R5).
6. **S15.6** بعد 40 صورة على نفس الصاحب ← الـ 41 بترجع 409 `Attachment.LimitReached`؛ بعد حذف وحدة بتنقبل (R6، R11).
7. **S15.7** مستخدم بـ `delivery.edit` بس: رفع على مهمة ← 201؛ على طلب ← 403؛ قراءة محتوى مرفق الطلب ← 403 (R2).
8. **S15.8** صاحب مش موجود ← 404 `Attachment.OwnerNotFound`؛ `ownerType=x` ← 400 (R1، R3).
9. **S15.9** `GET /files/{id}/content` ← نفس الـ `sha256`، `ETag`، `private`، `nosniff`؛ مع `If-None-Match` ← 304؛ `?download=true` ← `attachment` (R10).
10. **S15.10** حذف بدون `If-Match` ← 428؛ بالصحيح ← 204، والقائمة ما عادت تعرضه، والمحتوى ← 404 (R11).
11. **S15.11** توقيع زبون على مهمة ← 201 بـ `signer` كامل و`signedAt` من السيرفر؛ لوحة فاضية ← 400 `Attachment.SignatureEmpty`؛ JPEG ← 400؛ على عميل ← 400 (R12).
12. **S15.12** حذف توقيع بـ `delivery.edit` بدون `delivery.delete` ← 403؛ بـ `delivery.delete` ← 204 (R11).
13. **S15.13** الإعداد `requireInstallationSignature = true`: مهمة تركيب ← `done` بدون توقيع ← 409 `Job.SignatureRequired`؛ بعد توقيع زبون ← 200؛ مهمة توصيل ما بتتأثر (R14).
14. **S15.14** طلب فيه مرفق ← الحذف 409 `Order.InUse` مع `usage:[{source:"attachments"}]`؛ بعد حذف المرفق (ناعم) ← بينحذف (R13).
15. **S15.15** صفحة الباب: طلب صيانة عام وبعدين 5 صور ← 201 كل وحدة (`count` 1..5)؛ السادسة ← 409 `Attachment.LimitReached`؛ الصور بتطلع بمرفقات التذكرة بـ `source = public` (R15، R18).
16. **S15.16** رفع عام على باب ما إله طلب حيّ ← 409 `Attachment.NoOpenRequest`؛ رمز غلط ← 404؛ `publicPhotoLimit = 0` ← 409 `Attachment.PublicUploadsOff`؛ `website` مليان ← 204 بدون حفظ (R15).
17. **S15.17** تقييم بعد الإرسال ← صورة 201؛ تقييم لسا ما انبعت أو انبعت من 25 ساعة ← 409 `Attachment.ReviewClosed` (R16).
18. **S15.18** 11 رفع عام بدقيقة من نفس الـ IP ← الحادي عشر 429.
19. **S15.19** المهمة اليومية: مرفق مهمة انحذفت ← بينحذف ناعم؛ مرفق محذوف من 31 يوم ← ملفه وسطره راحوا؛ محذوف من 10 أيام ← باقي (R17).
20. **S15.20** قائمة `ownerType=survey` ← فيها صور القياس وصور فتحاته (R، §5).
21. **S15.21** بدون دخول ← 401؛ `PUT /settings/files` بدون `setup.edit` ← 403؛ `publicPhotoLimit = 11` ← 400 `Settings.FilesInvalid`.
22. **S15.22** التخزين المحلي: ملف مكتوب تحت الجذر بالمفتاح، ومفتاح فيه `..` مرفوض (اختبار وحدة على `LocalFileStore`).

## 8. ملاحظات تصميم
- **ليش بدون FK على الصاحب:** المرفق بيتعلّق بعشر جداول؛ FK لكل واحد = عشر أعمدة فاضية. الحماية بعدّادات الاستعمال (المالك اللي إله حذف محمي) والتنظيف اليومي (الباقي).
- **ليش الصلاحية بالهاندلر:** رابط واحد لكل العمليات (`/files`)، والصلاحية بتتغيّر حسب الصاحب؛ `RequireAuthorization` بمفتاح واحد ما بيكفي.
- **الصور الكبيرة من التلفون:** الواجهة بتصغّر الصورة قبل الرفع (canvas، 2560 px) إذا المتصفح بيقدر، وهيك آيفون بيحوّل HEIC لـ JPEG كمان؛ السيرفر بيعيد المعالجة بكل الأحوال.

## 9. قرارات
**من المالك:** فكرة الرفع والتوقيع (الجزء 15 من الخارطة)؛ مكتبة صور برخصة MIT/Apache (**مش ImageSharp**)؛ تخزين خاص بدون bucket عام؛ ما في موديول صلاحيات جديد؛ الرفع العام محدود بالمعدّل والحجم.

**قرارات أخدتها أنا (صحّحني):**
1. **جدول واحد** `files.attachments` بـ `owner_type + owner_id` لكل أنواع المرفقات (صورة/مستند/توقيع)، بدل جدول لكل صاحب.
2. **SkiaSharp** (MIT) للفك والتدوير والتصغير والترميز؛ إعادة الترميز هي اللي بتشيل EXIF (أضمن من حذف وسوم بعينها).
3. **HEIC مش مدعوم بالسيرفر** (SkiaSharp ما بيفكّه على لينكس)؛ الواجهة بتحوّله بالمتصفح (Safari بيفكّه على canvas)، والباقي بيرجع `TypeNotAllowed` برسالة واضحة.
4. الحدود: صورة 15 MB / مستند 20 MB / توقيع 1 MB؛ 40 صورة، 20 مستند، 5 توقيعات لكل سجل؛ أطول ضلع 2560 px؛ مصغّرة 320 px. **ثوابت بالكود** (مش إعدادات) إلا عدد الصور العامة.
5. **الحذف ناعم** والتنظيف النهائي بعد 30 يوم بالمهمة اليومية؛ حذف التوقيع بدو صلاحية **الحذف** للصاحب لأنه دليل.
6. **شرط التوقيع** إعدادين منفصلين (توصيل / تركيب)، مطفيين افتراضياً، عبر عقد جديد `IJobCompletionCheck` بالجزء 08.
7. **الرفع العام مربوط بالرموز الموجودة**: صور طلب الصيانة بتروح على الطلب الحيّ للباب، وصور التقييم على التقييم خلال 24 ساعة من إرساله. الرد ما فيه معرّفات.
8. **topic `files` بمعرّف الصاحب** حتى المعرض المفتوح يتحدّث لحاله، بدون ما نكشف شي.
9. قائمة القياس بتجمع صور الفتحات (طلب واحد لمحرر القياس).
10. **ما في روابط موقّعة**: الواجهة بتجيب الصورة بـ `HttpClient` (Bearer) وبتعرضها كـ `blob:`؛ كاش المتصفح الخاص (`private, max-age=3600` + ETag) بيوفّر التكرار.

## 10. خارج النطاق
عرض صور التقييمات على الموقع العام، مسح الفيروسات، معاينة PDF كمصغّرة، تعديل التعليق بعد الرفع، استرجاع المحذوف من الواجهة، روابط موقّعة مباشرة للتخزين، ضغط الفيديو والفيديو عموماً، رفع جماعي من ZIP، OCR.

## 11. الواجهة (rawaq-web)
- **`<app-attachments>`** (إدارة، Material): معرض شبكي بالمصغّرات + أيقونة PDF، زر رفع (متعدد) وزر **كاميرا** على التلفون (`capture="environment"`)، سحب وإفلات، شريط تقدّم لكل ملف، **عارض كبير** (lightbox) بأسهم وتنزيل، حذف بتأكيد، وعرض التوقيعات ببطاقة (الاسم والصفة والوقت). المدخلات: `ownerType`، `ownerId`، `kinds`، `readonly`، `signatures`.
- **`<app-signature-pad>`**: canvas بأحداث المؤشّر (إصبع/قلم/ماوس)، مسح، اسم الموقّع والصفة، وبيرجّع PNG؛ نافذة «توقيع» بتستعمله وبتبعت `POST /files/signatures`.
- **الربط:** صفحة الطلب (صور + مستندات)، نافذة المهمة بصفحة التوصيل (صور + توقيع الزبون + عرضه، ورسالة `Job.SignatureRequired`)، نافذة تذكرة الصيانة (صور + توقيع)، محرّر القياس (صور لكل فتحة محفوظة)، نافذة مراجعة التقييم (صور الزبون).
- **الإعدادات:** صفحة `setup/files` (مفتاحين للتوقيع + عدد الصور العامة).
- **الموقع العام (بدون Material):** فورم طلب الصيانة بصفحة الباب وصفحة التقييم فيهم منتقي صور خفيف (لحد `photoLimit`) بيرفع بعد ما ينجح الإرسال، مع تقدّم وتصغير بالمتصفح.

## 12. انحرافات أثناء التنفيذ
- **نوع صاحب أو نوع مرفق مجهول** (`ownerType=x`) بيرجع `Request.InvalidEnum` (400) من طبقة الروابط (نفس قراءة الـ enums بباقي النظام)، مش `Attachment.Invalid`؛ الحقول الناقصة بتضل `Attachment.Invalid` مع `failedRules` (S15.8).
- **عقد `IJobCompletionCheck`** انحط بـ `Application/Abstractions/Operations` و`ChangeJobStatus` (08) صار يناديه قبل `done` (تعديل صغير بالهاندلر: معامل جديد وحلقة). الجزء 17 بيستفيد منه مباشرة.
- **الحذف المحمي (R13)** بعدّادات `attachments` على `Order` و`Customer` و`ContractProject` بس (هدول إلهم آلية `IUsageCounter`)؛ حذف مهمة/تذكرة/قياس/عرض ما تغيّر، ومرفقاتهم بتنحذف ناعم بالمهمة اليومية (ما لمسنا هاندلرات حذفهم حتى ما نتعارض مع 16/17).
- **فتحات القياس:** `Survey.Replace` (21) بيحذف الفتحة اللي ما إلها `clientId` مطابق وبيعمل غيرها بمعرّف جديد؛ صور فتحة قديمة (بدون `clientId`) ممكن تيتّم أول حفظ، والمهمة اليومية بتنظّفها. الواجهة بتعرض صور الفتحة بس للفتحات المحفوظة، وقائمة القياس بالواجهة بتفلتر صوره هو (صور الفتحات بكل بطاقة).
- **HEIC** مرفوض بالسيرفر (`TypeNotAllowed`، الرسالة بتقول حوّلها لـ JPEG)؛ الواجهة بتحوّله بالمتصفح عبر `createImageBitmap` + canvas لما المتصفح بيقدر (Safari)، وبتصغّر أي صورة أكبر من 2560 px أو 2.5 MB قبل الرفع.
- **سباق العدّ:** حد 40/20/5 (والحد العام) بينفحص قبل الكتابة بدون قفل، فرفعين بنفس اللحظة ممكن يزيدوا واحد عن الحد. مقبول (الحد للحماية مش للمحاسبة).
- **الحزم:** SkiaSharp `4.156.0` (+ `NativeAssets.Linux.NoDependencies` للحاوية)، وAWSSDK.S3 `4.0.104.4` (نسخ 4.1.x بتطلب `System.IO.Hashing 11` وهي أعلى من التثبيت المركزي 10.0.15).
- **محوّل S3 ما انفحص على خدمة حقيقية** (ما في MinIO بالاختبارات)؛ انبنى وانقرأ بس. المحلي مفحوص (S15.22) وكل سيناريوهات الـ API عليه.
- **الـ ETag:** المحتوى `"{أول 32 حرف من sha256}"` والمصغّرة `"t-…"`؛ `Content-Security-Policy: default-src 'none'; sandbox` على الصور بس (الـ PDF بلا sandbox لأن عارض PDF بالمتصفح ما بيشتغل جوّاه).
- **مصغّرة التوقيع** JPEG على خلفية بيضا (متل الصور)؛ التوقيع نفسه PNG شفاف.
- **نسخ احتياطي:** الـ volume الجديد `apifiles` (`/app/data/files`) **مش داخل** بنسخ الجزء 26 (اللي بيعمل dump لقاعدة البيانات بس)؛ لازم ينضاف للنسخ الاحتياطي بالإنتاج (ملاحظة بـ `docker-compose.full.yml`).
- **الواجهة:** صفحة الإعدادات `setup/files` انضافت بآخر قائمة التنقّل (مش جنب `aftersales`) حتى ما تتعارض مع الأجزاء الموازية؛ وفي إعادة تحميل تلقائية للمعرض من حدث `files` (معرّف الصاحب).
- **إضافات:** `GET /files/{id}` (مرفق واحد مع ETag للحذف)؛ حقول `width`/`height`/`uploadedByName` بالرد.
