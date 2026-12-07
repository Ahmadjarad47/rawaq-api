# الجزء 05: عروض الأسعار — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **مُسلَّم (2026-12-07) مع التحويل لطلب (بُني بآخر 06)** (معتمدة مسبقاً من المالك ضمن الخطة، 2026-12-06).
>
> المراجع (للفهم فقط): `rawaq-web/src/app/domain/quotes/quote.ts`، `domain/quotes/pricing.ts`، `domain/lookups/lookup.ts` (الإكسسوارات والمقاسات)،
> `features/site/quotes.facade.ts`، `features/site/configurator/configurator.page.ts`، `features/site/contact/contact.page.ts`، `features/admin/quotes/*`، `data/mock/quotes.seed.ts`.

## 1. الهدف
استقبال طلبات عروض الأسعار من الموقع العام **بدون تسجيل دخول** (المصمّم + نموذج التواصل)، و**الخادم بيعيد حساب السعر** وما بيثق بأي رقم جاي من المتصفح.
إدارة العروض بلوحة التحكم (قائمة، حالة) و**تحويل العرض لطلب** بمعاملة وحدة. عرض جديد بيطلع toast فوري بلوحة التحكم عبر SSE.
بيعتمد على: 02 (الإعدادات: حدود المقاسات؛ lookups: `accessory`، و`shape` تبع `door-family`)، 03 (المنتجات: السعر والمقاس الافتراضي والألوان)، 04 (`PhoneKey`، `IActivityLog`)، 06 (مجمّع الطلب، للتحويل).

> **ترتيب البناء:** كل شي هون بينبنى مع الجزء 05، **ما عدا التحويل** (`POST /quotes/{id}/convert`) وقيد الـ FK `quotes.order_id → sales.orders`:
> هدول بينبنوا بآخر الجزء 06 لأنهم بيحتاجوا مجمّع الطلب. المواصفة هون هي المرجع.

## 2. الجداول (schema `sales`)

### 2.1 `sales.quotes`
| العمود | النوع | القيود |
|---|---|---|
| `id` | uuid | PK، UUIDv7 |
| `no` | text | NOT NULL، UNIQUE، `Q-NNNN` (R10) |
| `customer_name` | text | NOT NULL، 1..120 |
| `phone` | text | NOT NULL ≤ 30 |
| `phone_digits` | text | generated stored `regexp_replace(phone,'[^0-9]','','g')`؛ CHECK `length >= 8` |
| `email` | text | NULL ≤ 200 |
| `city` | text | NULL ≤ 80 |
| `notes` | text | NULL ≤ 2000 |
| `source` | text | NOT NULL، CHECK `IN ('configurator','contact')` |
| `status` | text | NOT NULL default `'new'`، CHECK `IN ('new','contacted','converted','lost')` |
| `eta` | date | NULL — تاريخ التسليم المتوقع اللي وعد فيه محرّك ETA بالمتصفح |
| `total` | numeric(12,3) | NOT NULL، CHECK `>= 0` — مجموع `line_total` (الخادم بيحسبه) |
| `door_count` | int | NOT NULL — مجموع الكميات (عمود القائمة) |
| `order_id` | uuid | NULL؛ FK → `sales.orders(id)` ON DELETE RESTRICT (بينضاف بالجزء 06). حذف الطلب (06) بيرجّع العرض لـ `contacted` ويفضّي `order_id` بنفس المعاملة |
| `status_changed_at` | timestamptz | NOT NULL |
| ختم التدقيق + `xmin` | | `created_by` = NULL لما ينشأ من الموقع العام |
| CHECK | | `(status = 'converted') = (order_id IS NOT NULL)` — العمود موجود من 05 والـ FK بينضاف بـ 06 |

### 2.2 `sales.quote_lines` (لقطة غير قابلة للتعديل)
| العمود | النوع | القيود |
|---|---|---|
| `id` | uuid | PK |
| `quote_id` | uuid | FK → `quotes` ON DELETE CASCADE |
| `line_no` | smallint | UNIQUE `(quote_id, line_no)` |
| `product_id` | uuid | NOT NULL، **بدون FK** (لقطة؛ حذف منتج ما بيتأثر بالعروض) |
| `product_name`, `product_name_en` | text | لقطة الاسم وقت الطلب |
| `door_type`, `family`, `color` | text | لقطة الأكواد (بدون FK) |
| `width`, `height` | smallint | سم |
| `qty` | int | CHECK `1..500` |
| `unit_price` | numeric(12,3) | سعر الباب بعد معامل المقاس |
| `accessories_per_door` | numeric(12,3) | مجموع أسعار الإكسسوارات للباب الواحد |
| `line_total` | numeric(12,3) | `(unit_price + accessories_per_door) × qty` |

### 2.3 `sales.quote_line_accessories`
`quote_line_id` uuid FK CASCADE · `code` text · `name`, `name_en` text (لقطة) · `price` numeric(12,3) · PK `(quote_line_id, code)`.

### 2.4 الفهارس / Indexes
| الجدول | الفهرس | ليش |
|---|---|---|
| `quotes` | UNIQUE `(no)` | الرقم البشري والبحث فيه |
| `quotes` | btree `(status, created_at DESC)` | تبويبات الحالة مع الأحدث أولاً، وعدّادات KPI |
| `quotes` | btree `(created_at DESC)` | تبويب "الكل" |
| `quotes` | UNIQUE partial `(order_id) WHERE order_id IS NOT NULL` | عرض واحد ← طلب واحد؛ وصلة الطلب ← العرض بتفاصيل الطلب (06) |
| `quote_lines` | UNIQUE `(quote_id, line_no)` | تحميل الأسطر بالترتيب |
| `quote_line_accessories` | PK `(quote_line_id, code)` | تحميل إكسسوارات السطر |

بحث `q` بالقائمة (`no`، الاسم، الأرقام) بدون فهرس trigram: العروض بالمئات، ومسح `(status, created_at)` كافي. منضيف trigram إذا تجاوزنا 50,000.

## 3. الصلاحيات
| العملية | المفتاح |
|---|---|
| إنشاء عرض من الموقع | **مجهول** (`AllowAnonymous`) + سياسة معدّل `public-write` (00) |
| القائمة، العدّادات، التفاصيل | `quotes.view` |
| تغيير الحالة | `quotes.edit` |
| حذف عرض (سبام) | `quotes.delete` |
| التحويل لطلب | `orders.create` (بيخلق طلب وممكن عميل) |

فلترة SSE: `quotes` → `quotes.view`.

## 4. قواعد العمل
| # | القاعدة | الخطأ |
|---|---|---|
| R1 | الاسم مطلوب (≤120)؛ الهاتف ≥ 8 أرقام؛ الإيميل اختياري بصيغة صحيحة؛ المدينة ≤80؛ الملاحظات ≤2000 | 400 |
| R2 | `source = contact` ← `lines` فاضية والملاحظات (الرسالة) مطلوبة. `source = configurator` ← 1..10 أسطر | 400 `Quote.LinesForSource` |
| R3 | المنتج لازم يكون موجود و**نشط** | 422 `Quote.ProductUnavailable` |
| R4 | اللون لازم يكون من ألوان المنتج (03) | 422 `Quote.ColorNotOffered` |
| R5 | العرض/الارتفاع أعداد صحيحة ضمن حدود الإعدادات (02: `minW..maxW`، `minH..maxH`)؛ الرسالة بتذكر الحد | 400 (`width`/`height`) |
| R6 | الكمية عدد صحيح 1..500 | 400 |
| R7 | **سعر الباب** = `roundHalf(product.price × max(1, (w×h)/(product.width×product.height))^0.8)`؛ `roundHalf(x) = round(2x, AwayFromZero)/2` (أقرب 0.5 د.ك). الأبواب الأصغر من المقاس الافتراضي بتاخد السعر الأساسي | — |
| R8 | **الإكسسوارات:** المسموح للسطر = إكسسوارات `accessory` **النشطة**، والـ `glassOnly` بس إذا `shape` تبع عائلة المنتج = `glass`. `accessoryIds` غائب (null) ← الافتراضية (`defaultOn`) من المسموح؛ `[]` ← بدون. أي كود مش من المسموح ← رفض. التكرار بينشال. السعر من lookups، **مش** من الطلب | 422 `Quote.AccessoryNotAllowed` |
| R9 | `line_total = (unit_price + Σ أسعار الإكسسوارات) × qty`؛ `total = Σ line_total`؛ `door_count = Σ qty`. إذا الطلب بعت `clientTotal` واختلف عن حساب الخادم بأكتر من 0.0005 ← تحذير بالسجل بس (بيانات أساسية قديمة بالمتصفح)، والرد بيرجّع أرقام الخادم | — |
| R10 | الرقم `Q-NNNN` من `numbering.counters(scope='quote', year=0)` (ذرّي، 00)؛ أقل شي 4 خانات، وبيكبر بعد 9999 | — |
| R11 | `eta` اختياري؛ إذا انبعت لازم يكون بين اليوم واليوم+365 (توقيت الكويت، `IClock.Today`) | 400 |
| R12 | **فخ البوتات:** الحقل `website` لازم يكون فاضي. إذا انملى ← 204 بدون حفظ ولا حدث (البوت ما بيعرف)، وتسجيل Information | — |
| R13 | **انتقالات الحالة اليدوية** (`PATCH status`): `new → contacted`، `new → lost`، `contacted → lost`، `lost → contacted` (إعادة فتح). نفس الحالة ← بدون تغيير (200). `converted` نهائية، وما بتنوصل إلا بالتحويل | 409 `Quote.InvalidTransition`؛ 422 `Quote.UseConvert` |
| R14 | **التحويل** مسموح من `new` و`contacted` و`lost`، ولازم يكون فيه سطر واحد على الأقل | 409 `Quote.AlreadyConverted`؛ 422 `Quote.NoLines` |
| R15 | التحويل بيحتاج المنتجات تكون لسا موجودة (ولو غير نشطة) | 422 `Quote.ProductMissing` |
| R16 | الحذف مسموح بس للعروض `new` أو `lost` اللي ما انحوّلت (للسبام) | 409 `Quote.CannotDelete` |
| R17 | أسطر العرض **ما بتتعدّل** بعد الإنشاء؛ أي تعديل بيصير على الطلب بعد التحويل | — |

### 4.1 أمر التحويل `ConvertQuoteCommand : ITransactionalCommand`
بمعاملة وحدة (`InTransactionAsync`)، بعد `If-Match` على العرض وقفل السطر (`IDbLocks`):
1. يتحقق من R14 وR15.
2. **العميل:** `PhoneKey.Candidates(quote.phone_digits)` ← بحث بـ `customers.phone_digits = ANY(…)` (قاعدة R7 بالجزء 04: النشط الأقدم أولاً).
   - لقاه وهو غير نشط ← بيرجع **نشط** (عميل رجع يشتري).
   - ما لقاه ← عميل جديد: `name = customer_name`، `type = 'individual'`، `phone`، `email`، `city`، `status = active`، `notes = "من عرض Q-…"`.
3. **الطلب** عبر `Order.Create` (06) ورقم `ORD-YYYY-NNNNN` من نفس المعاملة:
   - البنود من الأسطر: `productId`، `qty`، `color`، `width`، `height`، و`unitPrice = round3(unit_price + accessories_per_door)`.
   - `site = city`، وإذا فاضية `'—'`.
   - `dueDate = eta` إذا `eta ≥ اليوم`، وإلا `اليوم + 14`.
   - `notes = "Q-… — " + notes` (بعد trim).
   - الحالة `pending` والمرحلة 0.
4. العرض: `status = converted`، `order_id`، `status_changed_at`.
5. نشاط `order`: «طلب جديد ORD-… من عرض Q-…». وإذا انخلق عميل، نشاط `customer` كمان.
6. الرد 200: `{ quoteId, quoteNo, orderId, orderNo, customerId, customerCreated, quoteVersion }` مع `ETag` العرض الجديد.

## 5. الروابط
| الرابط | الصلاحية | الطلب | الرد | ملاحظات |
|---|---|---|---|---|
| `POST /api/v1/public/quotes` | مجهول، `public-write` | `{ customerName, phone, email?, city?, notes?, source, eta?, lines: [{ productId, color, width, height, qty, accessoryIds? }], clientTotal?, website }` | 201: `{ id, no, status, source, total, eta, createdAt, lines: [{ productId, productName, productNameEn, type, family, color, width, height, qty, unitPrice, accessories: [{ id, price }], lineTotal }] }` | الأسعار من الطلب بتتجاهل؛ حد الجسم 32KB؛ 429 عند تجاوز المعدّل؛ 204 للفخ (R12). ما في `Location` (المجهول ما بيقدر يقرأ) |
| `GET /api/v1/quotes` | `quotes.view` | `status` (`new`\|`contacted`\|`converted`\|`lost`\|`all`)، `source`، `q`، `from`، `to` (تاريخ الإنشاء)، `sort` (`newest`\|`total`\|`eta`)، `page`، `pageSize` | `PagedList<QuoteListItem>`: `id, no, customerName, phone, city, source, doorCount, total, eta, status, createdAt, orderId, version` | مخزّن |
| `GET /api/v1/quotes/counts` | `quotes.view` | — | `{ all, new, contacted, converted, lost, openValue }` (`openValue` = Σ total لـ new+contacted) | KPIs والتبويبات؛ `GROUP BY` واحد؛ مخزّن |
| `GET /api/v1/quotes/{id}` | `quotes.view` | — | التفاصيل + `lines` + `accessories` (مع `name`/`nameEn`) + `order: { id, no } \| null` | `ETag` |
| `PATCH /api/v1/quotes/{id}/status` | `quotes.edit` | `{ status }` | 200 + `ETag` + التفاصيل | `If-Match`؛ R13 |
| `POST /api/v1/quotes/{id}/convert` | `orders.create` | — | 200 (§4.1) | `If-Match` العرض؛ `ITransactionalCommand`؛ **بينبنى مع 06** |
| `DELETE /api/v1/quotes/{id}` | `quotes.delete` | — | 204 | `If-Match`؛ R16 |

### 5.1 الكاش والأحداث / Cache & events
| العملية | الوسوم اللي بتنمسح | SSE |
|---|---|---|
| إنشاء عرض (عام) | `quotes`، `activities` (نشاط `quote`) | `quotes` · **`created`** ← الواجهة بتعمل toast «عرض سعر جديد Q-…» وبتحدّث العدّاد؛ و`activities` · `created` |
| تغيير الحالة / حذف | `quotes`، `quotes:{id}` | `quotes` · `updated` / `deleted` |
| التحويل | `quotes`، `quotes:{id}`، `orders`، `customers`، `customers:{customerId}`، `activities`، `reports`، `eta` | `quotes` · `updated`؛ `orders` · `created`؛ `customers` · `created` أو `updated`؛ `activities` · `created` |

- المفاتيح: `rawaq:v1:sales:quotes:list:{hash}`، `…:quotes:counts`، `…:quotes:{id}`. القائمة والعدّادات 5 دقائق، والتفاصيل 10 (المسح بالوسم هو الأساس).
- الإنشاء العام ما بيقرأ من الكاش إلا المنتج وحزمة البيانات الأساسية (وسوم `products`، `master-data`)، فالحساب سريع وبيتحدّث فوراً لما الأدمن يغيّر سعر.

## 6. البيانات الأولية
- **دائماً:** ما في (العدّاد `quote` بينخلق أول مرة بالـ upsert).
- **للتطوير فقط:** `Q-0001` (contact، new، بدون أسطر) و`Q-0002` (configurator، contacted، 8 × باب WPC مودرن 100×220 بلوط مع handle/lock/hinges = 856.000)، والعدّاد `quote` = 2.

## 7. سيناريوهات القبول
1. **S5.1** عرض من المصمّم: منتج سعره 64، مقاسه الافتراضي 90×210، طلب 100×230 كمية 2 مع الإكسسوارات الافتراضية ← `unitPrice = roundHalf(64 × (23000/18900)^0.8) = roundHalf(74.885) = 75.0`، `accessories = handle+lock+hinges (18)`، `lineTotal = (75 + 18) × 2 = 186.000`، `no = Q-0003`، `status = new`.
2. **S5.2** باب أصغر (80×200) ← السعر الأساسي 64 بالظبط.
3. **S5.3** الطلب بيبعت `unitPrice: 1` و`price: 0` للإكسسوارات ← بيتجاهلوا والرد فيه أرقام الخادم؛ `clientTotal` مختلف ← تحذير بالسجل.
4. **S5.4** `accessoryIds: ["glass"]` لمنتج عائلته مش زجاج ← 422 `Quote.AccessoryNotAllowed`؛ لنفس المنتج بعائلة شكلها `glass` ← مقبول.
5. **S5.5** `accessoryIds` غائب ← الافتراضية؛ `[]` ← بدون إكسسوارات.
6. **S5.6** عرض 130 والحد الأقصى 120 ← 400 على `lines[0].width` برسالة عربية فيها 120.
7. **S5.7** نموذج التواصل: `source = contact`، بدون أسطر ومع رسالة ← 201 و`total = 0`؛ نفس الشي بدون رسالة ← 400.
8. **S5.8** `website` مليان ← 204، ما في سطر بالقاعدة ولا حدث.
9. **S5.9** 11 طلب متتالي بأقل من دقيقة من نفس الـ IP (سياسة `public-write` بـ 00: 10 رموز) ← الحادي عشر 429 problem+json عربي مع `Retry-After`.
10. **S5.10** طلبين متزامنين ← رقمين متتاليين بدون تكرار (`Q-0003`، `Q-0004`).
11. **S5.11** مستخدم عنده `quotes.view` متصل بـ SSE ← بيوصله `quotes/created` بعد إنشاء عرض عام؛ مستخدم بدونها ما بيوصله.
12. **S5.12** `PATCH status`: new→contacted ← 200؛ contacted→new ← 409 `Quote.InvalidTransition`؛ أي شي→converted ← 422 `Quote.UseConvert`؛ lost→contacted ← 200.
13. **S5.13** تحويل عرض هاتفه `99771020` وعميل موجود `+965 9977 1020` ← بيرجع نفس العميل (`customerCreated = false`)، طلب `pending`/0 ببنود سعرها `unit + accessories`، والعرض `converted` مع `order_id`.
14. **S5.14** تحويل بهاتف جديد ← عميل `individual` جديد؛ `site = city`؛ `dueDate = eta` (أو اليوم+14 إذا ما في `eta` أو صار بالماضي).
15. **S5.15** تحويل مرتين (طلبين متوازيين بنفس `ETag`) ← واحد 200 والتاني 412 أو 409 `Quote.AlreadyConverted`؛ طلب واحد بس انخلق.
16. **S5.16** التحويل بيفشل بالخطوة 3 (منتج انحذف) ← 422 `Quote.ProductMissing`، وما بينخلق عميل ولا بيتحرك عدّاد الطلبات ولا بيصير حدث.
17. **S5.17** تحويل عرض `contact` بدون أسطر ← 422 `Quote.NoLines`.
18. **S5.18** حذف عرض `converted` ← 409 `Quote.CannotDelete`؛ حذف عرض `new` ← 204.

## 8. قرارات
**من المالك:** الخادم بيعيد حساب السعر (منفذ `quote.ts`/`pricing.ts`)؛ رقم `Q-NNNN` من العدّادات؛ معدّل `public-write`؛ التحويل بمعاملة وحدة (مطابقة/إنشاء العميل بالهاتف، طلب، `converted`)؛ toast عبر SSE.

**أخدتها أنا (صحّحني):**
- الطلب العام بيبعت **معرّفات وأبعاد بس**؛ أي سعر جاي من المتصفح بيتجاهل.
- إكسسوار مش مسموح ← **رفض** (422) بدل التجاهل الصامت تبع `resolveAccessories`، حتى ما يتغيّر المجموع على الزبون بدون ما يعرف. الواجهة بتعيد تحميل البيانات الأساسية وبتعيد المحاولة.
- الواجهة كانت تحسب السعر الأساسي لما المقاس غلط؛ الخادم **بيرفض** المقاس الغلط (400).
- `eta` بيجي من محرّك ETA بالمتصفح (معلوماتي) مع فحص مدى معقول بس؛ ما بنعيد حساب ETA بالخادم هون.
- انتقال `lost → contacted` مسموح (إعادة فتح)، والتحويل من `lost` مسموح (متل الواجهة).
- التحويل بصلاحية `orders.create`؛ العميل الموجود غير النشط بيرجع نشط.
- `quotes.order_id` (مش `orders.quote_id`) مع فهرس فريد جزئي، حتى ما يصير FK دائري.
- حذف العروض مسموح بس لـ `new`/`lost` (سبام).
- فخ البوتات بيرجّع 204 صامت.
- الأسطر لقطة بدون FK للمنتج أو الأكواد، حتى حذف/تعطيل بالكتالوج ما يتأثر بالعروض.

## 9. خارج النطاق
تعديل أسطر العرض من الأدمن، طباعة/PDF للعرض، إرسال إيميل/واتساب تلقائي للزبون، تصدير CSV للعروض، CAPTCHA (منكتفي بالمعدّل والفخ)، حساب ETA بالخادم (الجزء 09 بيوفّر `eta-snapshot` بس).

**انحرافات/تفاصيل أثناء التنفيذ (المسلَّم، 2026-12-07، التحويل لسا مؤجّل لآخر 06):**
- **التحويل (اتبنى بآخر 06):** كان مؤجّلاً وانبنى: `POST /quotes/{id}/convert` والـFK `quotes.order_id → sales.orders` (RESTRICT، migration `QuoteOrderLink`) والسيناريوهات S5.13–S5.17 (`QuoteConvertTests`). الرد `{ quoteId, quoteNo, orderId, orderNo, customerId, customerCreated, quoteVersion }` مع ETag العرض الجديد؛ `notes` الطلب = `Q-… — ` + ملاحظة العرض (بدون الشرطة إذا ما في ملاحظة)، والعميل الجديد ملاحظته `من عرض Q-…`، وحقل `order` بتفاصيل العرض صار يتعبّى. الوصف الأصلي للتأجيل: `POST /quotes/{id}/convert` والـFK `quotes.order_id → sales.orders` والسيناريوهات S5.13 إلى S5.17 بتنبني بآخر الجزء 06. عمود `order_id` (nullable، بدون FK)، وقيد `CHECK ((status='converted') = (order_id IS NOT NULL))`، والفهرس الفريد الجزئي `(order_id)` موجودين من الآن (migration `Quotes`). أخطاء `Quote.AlreadyConverted` و`Quote.NoLines` و`Quote.ProductMissing` معرّفة بالدومين وجاهزة. حقل `order` بتفاصيل العرض دائماً `null` لحد 06، ومعها `orderId`. S5.18 اتختبر مع عرض محوَّل مُدخَل بـSQL.
- **التسعير بالدومين:** `QuotePricing` (`RoundHalf` بـ`MidpointRounding.AwayFromZero` مثل `Math.round`، و`SizeFactor` بـ`double` مثل JS، والنتيجة `decimal`). الحقول `unit_price`/`accessories_per_door`/`line_total` محسوبة من الخادم بس؛ أي خاصية سعر زيادة بجسم الطلب بتتجاهل (غير موجودة بنموذج الطلب).
- **التحقق من المقاس (R5)** بـFluentValidation غير متزامن (`CustomAsync` على `IMasterDataReader`، مكاش) حتى تطلع الرسالة بالحد (`العرض بين 60 و120 سم`) والمفتاح `lines[0].width`. مفاتيح `errors` بـcamelCase لكل جزء من المسار (تعديل `GlobalExceptionHandler`). باقي القواعد (R1، R6، R11، `source`) بنفس الـvalidator؛ R2 بالدومين (`Quote.LinesForSource`، 400، وبيشمل أكتر من 10 أسطر).
- **فخ البوتات وحد الجسم بمرشّحات endpoint** (`HoneypotFilter`، `BodySizeLimitFilter`، و`IHoneypotRequest`): الفخ بيرجّع 204 قبل الـhandler (وقبل التحقق، حتى ما يعرف البوت)، والجسم المعلَن (`Content-Length`) فوق 32KB بيرجّع 413 `Request.TooLarge`؛ ومعه `RequestSizeLimit` metadata لـKestrel (للجسم المقطّع). الرد 201 بدون `Location` (`Results.Json`).
- **الإكسسوارات (R8):** من `IMasterDataReader` (النشطة بس)؛ `glassOnly` بس إذا `shape` العائلة (من lookups `door-family`) = `glass`؛ اللقطة بتاخد الاسم العربي والإنكليزي والسعر وقت الطلب.
- **`clientTotal` (R9):** بيقارن بدقة 0.0005 وبيكتب تحذير (`LoggerMessage`) بدون تأثير على الرد.
- **`ETA` (R11):** بين `IClock.Today` و+365 يوم، 400 على الحقل `eta`.
- **البحث `q` بالقائمة:** `lower(no)` و`lower(customer_name)` (`LIKE` بهروب صريح، بدون ILIKE لأن طبقة التطبيق ما بتعرف Npgsql) وأرقام الهاتف (≥3) على `phone_digits`؛ بدون كاش مع `q`. `from`/`to` بأيام الكويت (`KuwaitDays`).
- **الأحداث:** إنشاء العرض بيطلع حدثين: `quotes · created` و`activities · created` (سطر النشاط `quote` بنفس المعاملة، `actor_id` NULL للمجهول). `created_by` NULL للمجهول، وسطر `audit_log` (`quote.insert`) بدون منفّذ.
- **الأسطر والإكسسوارات** مش `Entity` (لا `xmin` ولا تدقيق ولا ChangeMap)، والجذر بس مربوط (`Map<Quote>("quotes")`). الأرقام من `numbering.counters(scope='quote', year=0)` بنفس معاملة الإنشاء؛ البذرة بتضبط العدّاد بـ`GREATEST(value, 2)`.
- **الاختبارات:** معدّل `public-write` برفع الحد بالمضيف الرئيسي (`RateLimiting:PublicWrite:Tokens=100000`) والسيناريو S5.9 بمضيف خاص بحد 10؛ `ResetSalesAsync` بيفرّغ العروض والعدّاد وبيعيد البذرة.
