# الجزء 04: العملاء وجهات الاتصال وسجل النشاط (CRM) — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **مُسلَّم (2026-12-07)** (معتمدة مسبقاً من المالك ضمن الخطة، 2026-12-06).
>
> المراجع (للفهم فقط): `rawaq-web/src/app/domain/customers/customer.ts`، `domain/contacts/contact.ts`، `domain/activity/activity.ts`،
> `core/activity.facade.ts`، `features/admin/customers/*`، `features/admin/contacts/*`، `domain/orders/order.ts` (`customerStats`، `customerHasOrders`)، `data/mock/seed.ts`.

## 1. الهدف
ملف العملاء (مع بحث سريع بالاسم والهاتف)، دفتر جهات الاتصال، وسجل النشاط اللي بيظهر على لوحة التحكم.
بعكس الواجهة الحالية، **السجل بيكتبه الخادم** بنفس معاملة العملية (طلب جديد، مرحلة، دفعة، سند…)، والواجهة بس بتقرأه.
بيعتمد عليه: 05 (مطابقة العميل بالهاتف عند التحويل)، 06 (الطلب بيرجع لعميل، وإحصائيات العميل وعدّاد استعماله للحذف المحمي)، 07/08 (بيكتبوا نشاط)، 09 (أعمار الذمم والربح حسب العميل).

## 2. الجداول (schema `crm`)

### 2.1 `crm.customers`
| العمود | النوع | القيود |
|---|---|---|
| `id` | uuid | PK، UUIDv7 من الدومين |
| `name` | text | NOT NULL، طول 1..150 بعد trim |
| `name_search` | text | **generated stored**: `translate(lower(name), 'أإآٱىة', 'اااايه')` — تطبيع عربي للبحث (انظر R9) |
| `type` | text | NOT NULL، كود lookup نوع `customer-type`؛ مع `type_kind text NOT NULL DEFAULT 'customer-type' CHECK (type_kind = 'customer-type')` وFK مركّب (`type_kind`,`type`) → `masterdata.lookups(kind, code)` RESTRICT (نمط العمود المثبّت، 02) |
| `phone` | text | NOT NULL، طول ≤ 30، كما أدخله المستخدم |
| `phone_digits` | text | **generated stored**: `regexp_replace(phone, '[^0-9]', '', 'g')`؛ CHECK `length(phone_digits) >= 7` |
| `email` | text | NULL، ≤ 200 |
| `city` | text | NULL، ≤ 80 |
| `status` | text | NOT NULL default `'active'`، CHECK `IN ('active','inactive')` |
| `notes` | text | NULL، ≤ 2000 |
| `created_at/by`, `updated_at/by` | timestamptz/uuid | ختم `AuditableEntity` (00) |
| `xmin` | xid | concurrency token → `version` / ETag |

الهاتف **مش فريد** (شركات بتشارك سنترال واحد). المطابقة بالهاتف بتمشي حسب R7.

### 2.2 `crm.contacts`
| العمود | النوع | القيود |
|---|---|---|
| `id` | uuid | PK |
| `name` | text | NOT NULL، 1..120 |
| `name_search` | text | generated stored، نفس تطبيع `customers.name_search` |
| `phone` | text | NOT NULL ≤ 30 |
| `phone_digits` | text | generated stored؛ CHECK `length >= 7` |
| `role` | text | NULL ≤ 80 |
| `company` | text | NULL ≤ 120 (نص حر، مش مربوط بعميل) |
| `notes` | text | NULL ≤ 2000 |
| ختم التدقيق + `xmin` | | كالعادة |

### 2.3 `crm.activities` (سجل إلحاقي فقط)
| العمود | النوع | القيود |
|---|---|---|
| `id` | uuid | PK، UUIDv7 (مرتّب زمنياً) |
| `at` | timestamptz | NOT NULL default `now()` |
| `kind` | text | NOT NULL، CHECK `IN ('order','stage','payment','quote','customer','stock','production','quality','delivery')` |
| `text` | text | NOT NULL ≤ 300 (عربي) |
| `text_en` | text | NULL ≤ 300 |
| `ref` | text | NULL ≤ 40 — الرقم البشري للموضوع (`ORD-2026-00028`، `Q-0007`، `ISS-0009`) |
| `topic` | text | NULL — موضوع SSE/الكاش للكيان (`orders`، `quotes`، `vouchers`…) |
| `entity_id` | uuid | NULL — معرّف الكيان (بدون FK: السجل بيعيش أطول من الكيان) |
| `actor_id` | uuid | NULL، FK → `identity.users(id)` ON DELETE SET NULL؛ NULL = النظام أو زائر مجهول |

بدون ختم تعديل (ما في تعديل)، وبدون تدقيق (`audit_log`) لأنه هو نفسه سجل. ما في روابط إضافة/تعديل/حذف من الواجهة.

### 2.4 الفهارس / Indexes
| الجدول | الفهرس | ليش |
|---|---|---|
| — | الإضافة `pg_trgm` موجودة من migration الأساس (00) | |
| `customers` | GIN `gin_trgm_ops` على `name_search` | بحث `q` بالاسم (`ILIKE '%…%'`) بدون مسح كامل |
| `customers` | GIN `gin_trgm_ops` على `phone_digits` | بحث جزئي بالأرقام (`LIKE '%9912%'`) |
| `customers` | btree `(phone_digits)` | مطابقة **تامة** بالهاتف عند تحويل عرض السعر (05) — `= ANY(:candidates)` |
| `customers` | GIN `gin_trgm_ops` على `(coalesce(city,'') \|\| ' ' \|\| coalesce(lower(email),''))` | حتى يكون فرع المدينة/الإيميل بـ `q` مفهرس، فيصير `OR` بين الفروع الثلاثة BitmapOr بدل Seq Scan |
| `customers` | btree `(type)` | فلتر النوع + أرباح حسب نوع العميل (09) |
| `customers` | btree `(status, name)` | الفلتر الافتراضي (النشطين) مع الترتيب بالاسم، وقائمة الاختيار `options` |
| `customers` | FK `(type_kind, type)` → lookups | حسب آلية 02؛ بيمنع حذف نوع مستعمل |
| `contacts` | GIN trgm على `name_search`، GIN trgm على `phone_digits` | بحث الدفتر |
| `contacts` | btree `(name)` | الترتيب الافتراضي بالاسم |
| `activities` | btree `(at DESC, id DESC)` | الصفحات بالمؤشر (keyset) من الأحدث، وحذف الاحتفاظ (`at < …`) |
| `activities` | btree `(kind, at DESC)` | فلتر النوع بلوحة التحكم |

## 3. الصلاحيات
| المورد | قراءة | كتابة |
|---|---|---|
| العملاء | `customers.view` | `customers.create` · `customers.edit` · `customers.delete` · تصدير `customers.export` |
| جهات الاتصال | `contacts.view` | `contacts.create` · `contacts.edit` · `contacts.delete` · تصدير `contacts.export` |
| سجل النشاط | `dashboard.view` | ما في (الخادم بس) |

فلترة SSE: `customers` → `customers.view`، `contacts` → `contacts.view`، `activities` → `dashboard.view`.

## 4. قواعد العمل
| # | القاعدة | الخطأ |
|---|---|---|
| R1 | اسم العميل مطلوب (≤150)، والهاتف مطلوب وفيه ≥ 7 أرقام | 400 تحقق لكل حقل |
| R2 | الإيميل إذا انبعت لازم يكون صيغة صحيحة (`^[^\s@]+@[^\s@]+\.[^\s@]+$`) | 400 |
| R3 | `type` لازم يكون كود `customer-type` موجود؛ وإذا **تغيّر** أو العميل جديد لازم يكون **نشط** (عميل قديم بنوع صار غير نشط بيضل صالح) | 422 `Customer.TypeUnknown` / `Customer.TypeInactive` |
| R4 | **ما بينحذف عميل عنده أي طلب** (حتى الملغي): مجموع `IUsageCounter<Customer>` (00) > 0 → رفض مع `usage[{source:'orders', n}]`؛ الرسالة بتقترح التعطيل (`status = inactive`) بدل الحذف. الـ FK `orders.customer_id` RESTRICT بيحمي من السباق | 409 `Customer.InUse` |
| R5 | إحصائيات العميل: `orders` = عدد كل طلباته (مع الملغي)؛ `total`/`paid` = مجموع الطلبات **غير الملغاة**؛ `outstanding = total − paid` | — |
| R6 | جهة الاتصال: الاسم مطلوب (≤120) والهاتف ≥ 7 أرقام | 400 |
| R7 | **مطابقة الهاتف** (`PhoneKey.Candidates` بالدومين): من أرقام الهاتف بنطلع مجموعة مرشحين: الأرقام نفسها؛ بدون `00` بالبداية؛ إذا 8 أرقام نضيف `965`+الأرقام؛ إذا 11 رقم وبيبلش بـ `965` نضيف آخر 8. المطابقة `phone_digits = ANY(candidates)`، والأولوية للعميل **النشط الأقدم** ثم الأقدم | — |
| R8 | سجل النشاط **بيكتبه الخادم بس**، عبر `IActivityLog` بنفس معاملة العملية؛ إذا العملية فشلت ما بينكتب شي | — |
| R9 | البحث `q`: بيتطبّع بنفس قاعدة `name_search` (`ArabicSearch.Normalize`: lower + أإآٱ→ا، ى→ي، ة→ه)، وإذا فيه ≥ 3 أرقام بندوّر كمان بـ `phone_digits`. أقل من حرفين → بيتجاهل | — |
| R10 | الاحتفاظ بالنشاط: مهمة ليلية بتحذف اللي أقدم من `Activities:RetentionDays` (افتراضي 180 يوم) على دفعات 5000 سطر؛ بدل حد الواجهة القديم (60 سطر) | — |
| R11 | تعديل/حذف بـ `If-Match` (00): بدونه 428، قديم 412 | 428/412 |

### 4.1 `IActivityLog` (خدمة تطبيق مشتركة، مكانها `Application/Abstractions/Activity/`)
- `void Write(ActivityKind kind, ActivityText text, ActivitySubject? subject = null)` — بيضيف `Activity` للـ DbContext **بدون** `SaveChanges`؛ الحفظ بيصير مع أمر المستدعي (نفس المعاملة).
- `ActivityText` = زوج (عربي، إنكليزي) بيتولّد من كتالوج قوالب ثابت `ActivityTexts` (مثلاً `OrderCreated(no)`، `OrderFromQuote(orderNo, quoteNo)`، `StageChanged(no, stage)`، `PaymentAdded(no, amount)`، `QuoteReceived(no, name)`، `CustomerCreated(name)`، وكل جزء بيضيف قوالبه). المبالغ بتنكتب `0.000 د.ك` / `0.000 KWD`.
- `ActivitySubject(topic, entityId, ref)`؛ `actor_id` من `IUserContext` (NULL للمجهول/الخدمات الخلفية)، `at` من `IClock.UtcNow`.
- كل سطر نشاط كيان مضاف ← الـ interceptor (00) بيكتب `ChangeNotification {topic:'activities', action:'created'}` تلقائياً.
- الأنواع (`ActivityKind`، kebab): `order` · `stage` · `payment` · `quote` · `customer` · `stock` · `production` · `quality` · `delivery`. (البذرة القديمة كانت تستعمل `pay` → صار `payment`.)

### 4.2 نقاط تمديد بيعبّيها الجزء 06
هالجزء قبل 06، فالطلبات مش موجودة وقت بنائه. لهيك:
- الحذف المحمي بالآلية الوحيدة تبع 00: `IUsageCounter<Customer>` (تسجيلات متعددة). هالجزء ما بيسجّل عدّادات عليه؛ 06 بيسجّل عدّاد الطلبات (مصدر `orders`، `count(*)` على فهرس `(customer_id, order_date)`) لـ R4.
- هالجزء بيسجّل `IUsageCounter<LookupRef>` لـ `customer-type` (مصدر `customers`، على فهرس `(type)`) لصالح R6 بالجزء 02.
- `ICustomerOrderStats`: بيرجّع `IQueryable<CustomerOrderTotals(CustomerId, Orders, Total, Paid)>` من نفس الـ DbContext. التطبيق الافتراضي بهالجزء بيرجّع أصفار (`customers.Select(c => new(c.Id, 0, 0, 0))`)، و06 بيستبدله بـ `GROUP BY` على `sales.orders`. قائمة العملاء بتعمل LEFT JOIN عليه، فالفرز بالإجمالي/المتبقي بيصير بـ SQL مش بالذاكرة.

## 5. الروابط
| الرابط | الصلاحية | الطلب | الرد | ملاحظات |
|---|---|---|---|---|
| `GET /api/v1/customers` | `customers.view` | query: `q`، `type`، `status` (`active`\|`inactive`\|`all`، افتراضي `all`)، `sort` (`name`\|`created`\|`orders`\|`total`\|`outstanding`، افتراضي `name`؛ بادئة `-` للتنازلي مثل `-outstanding`، حسب 00)، `page`، `pageSize` (≤200) | `PagedList<CustomerListItem>`: `id, name, type, phone, email, city, status, createdAt, orders, total, paid, outstanding, version` | مخزّن (كاش) |
| `GET /api/v1/customers/options` | `customers.view` | `q`، `limit` (≤50، افتراضي 20)، `includeId` | `[{ id, name, phone, status }]` — النشطين فقط + `includeId` إذا انبعت | لاختيار العميل بنموذج الطلب |
| `GET /api/v1/customers/{id}` | `customers.view` | — | `CustomerResponse`: `id, name, type, phone, email, city, status, notes, createdAt, updatedAt, version` | `ETag` |
| `GET /api/v1/customers/{id}/stats` | `customers.view` | — | `{ orders, total, paid, outstanding }` (R5) | مخزّن بوسم `customers:{id}`؛ طلبات العميل نفسها من `GET /orders?customerId=` (06) |
| `POST /api/v1/customers` | `customers.create` | `{ name, type, phone, email?, city?, status?, notes? }` | 201 + `Location` + `ETag` + `CustomerResponse` | نشاط `customer` |
| `PUT /api/v1/customers/{id}` | `customers.edit` | نفس الجسم كامل | 200 + `ETag` جديد | `If-Match` مطلوب |
| `DELETE /api/v1/customers/{id}` | `customers.delete` | — | 204 | `If-Match`؛ R4 → 409 |
| `GET /api/v1/customers/export` | `customers.export` | نفس فلاتر القائمة | `text/csv; charset=utf-8` مع BOM، `customers-YYYY-MM-DD.csv` | أعمدة: name,type,phone,email,city,status,orders,total,paid,outstanding؛ حد 50,000 سطر؛ مش مخزّن |
| `GET /api/v1/contacts` | `contacts.view` | `q`، `page`، `pageSize`؛ الترتيب بالاسم | `PagedList<ContactListItem>`: `id, name, phone, role, company, notes, createdAt, version` | مخزّن |
| `GET /api/v1/contacts/{id}` | `contacts.view` | — | `ContactResponse` | `ETag` |
| `POST /api/v1/contacts` | `contacts.create` | `{ name, phone, role?, company?, notes? }` | 201 + `Location` + `ETag` | |
| `PUT /api/v1/contacts/{id}` | `contacts.edit` | الجسم كامل | 200 + `ETag` | `If-Match` |
| `DELETE /api/v1/contacts/{id}` | `contacts.delete` | — | 204 | `If-Match`؛ حذف فعلي (ما حدا بيرجعله) |
| `GET /api/v1/contacts/export` | `contacts.export` | `q` | CSV مع BOM: name,phone,role,company,notes | |
| `GET /api/v1/activities` | `dashboard.view` | `limit` (≤100، افتراضي 20)، `after` (مؤشر 00: أقدم من)، `since` (مؤشر: أحدث من)، `kind` | `CursorPage<ActivityItem>` (00): `{ items: [{ id, at, kind, text, textEn, ref, topic, entityId }], nextCursor, hasMore }` | keyset على `(at DESC, id DESC)`؛ المؤشر = base64url لـ `(at,id)`؛ مع `since` الترتيب نفسه و`nextCursor = null` |
| `GET /api/v1/activities/{id}` | `dashboard.view` | — | عنصر واحد | للواجهة لما يوصلها حدث SSE وبدها تضيفه بالأعلى |

### 5.1 الكاش والأحداث / Cache & events
| العملية | الوسوم اللي بتنمسح بعد الـ commit | SSE |
|---|---|---|
| إنشاء/تعديل/حذف عميل | `customers`، `customers:{id}`، `reports` | `customers` · `created`/`updated`/`deleted` |
| إنشاء/تعديل/حذف جهة اتصال | `contacts`، `contacts:{id}` | `contacts` · `created`/`updated`/`deleted` |
| أي نشاط ينكتب (من أي جزء) | `activities` | `activities` · `created` |
| مهمة الاحتفاظ | `activities` (مرة وحدة بعد ما تخلص) | ما في (حذف جماعي بـ `ExecuteDelete`، ما بيمرّ على الـ interceptors) |

- مفاتيح الكاش: `rawaq:v1:crm:customers:list:{hash}` (وسم `customers`)، `…:customers:{id}` و`…:customers:{id}:stats` (وسوم `customers`، `customers:{id}`)، `…:activities:{hash}` (وسم `activities`، مدة 60 ث).
- **تنبيه للجزء 06:** إحصائيات العميل مشتقة من الطلبات، فخريطة `CacheTags` لكيان `Order` لازم تشمل `customers` و`customers:{customerId}`.

## 6. البيانات الأولية
- **دائماً:** ما في (أنواع العملاء من lookups بالجزء 02).
- **للتطوير فقط:** 12 عميل (c1..c12 من `seed.ts`، `c12` غير نشط)، 5 جهات اتصال (t1..t5)، 4 أسطر نشاط (مع `kind = payment` بدل `pay`). المعرّفات UUIDv7 ثابتة بجدول بذرة حتى 06 يربط الطلبات فيها.

## 7. سيناريوهات القبول
1. **S4.1** إنشاء عميل صحيح ← 201 مع `ETag` و`Location`، وسطر بـ `audit_log`، وسطر نشاط `customer`، وحدث SSE `customers/created`.
2. **S4.2** إنشاء بدون اسم، وهاتف `12-34` (أقل من 7 أرقام)، وإيميل `x@y` ← 400 بخطأ عربي لكل حقل.
3. **S4.3** نوع غير موجود ← 422 `Customer.TypeUnknown`؛ نوع معطّل لعميل جديد ← 422 `Customer.TypeInactive`؛ تعديل عميل قديم نوعه صار معطّل بدون تغيير النوع ← 200.
4. **S4.4** بحث `q=الخليج` بيلاقي «شركة الخليج للمقاولات»؛ `q=اسامه` بيلاقي «أسامة» (تطبيع)؛ `q=9912` بيلاقي هاتف `+965 9912 3456`؛ `q=الكويت` بيلاقي حسب المدينة.
5. **S4.5** `EXPLAIN` لبحث `q` على 50,000 عميل بيستعمل فهارس GIN (Bitmap)، مش Seq Scan.
6. **S4.6** `PhoneKey`: `99123456` بيطابق عميل `+965 9912 3456`، و`0096599123456` كمان؛ عميلين بنفس الهاتف (واحد غير نشط أقدم) ← بينختار النشط.
7. **S4.7** حذف عميل بدون طلبات ← 204؛ حذف عميل عنده طلب ملغي (بعد 06) ← 409 `Customer.InUse` مع `usage:[{source:'orders', n:1}]` واقتراح التعطيل.
8. **S4.8** تعديلين بنفس `ETag` ← التاني 412؛ تعديل بدون `If-Match` ← 428.
9. **S4.9** قائمة بفرز `outstanding desc` (بعد 06) بترجع الأعلى دين أولاً والإحصائيات مطابقة لـ `customerStats` بالواجهة.
10. **S4.10** `GET /customers` مخزّن ← `PUT` لعميل ← `GET` بيرجّع القيمة الجديدة فوراً (نفس المثيل)، وعلى مثيل تاني بعد رسالة الـ backplane.
11. **S4.11** أمر بيكتب نشاط ثم بيفشل (rollback) ← ما في سطر نشاط ولا حدث.
12. **S4.12** `GET /activities?limit=2` ثم `after=nextCursor` ← صفحتين بدون تكرار ولا فجوات؛ `since=<أحدث مؤشر>` بعد إضافة سطر ← بيرجّع السطر الجديد بس.
13. **S4.13** مهمة الاحتفاظ مع `RetentionDays=1` ← الأسطر الأقدم بتنحذف على دفعات والأحدث بتضل؛ وسم `activities` بينمسح.
14. **S4.14** مستخدم بدون `contacts.view` ← 403 على `GET /contacts`، وما بيوصله حدث `contacts` على SSE.
15. **S4.15** `GET /contacts/export` ← CSV بيبلش بـ BOM، والقيم اللي فيها `"` بتنهرب صح.

## 8. قرارات
**من المالك:** النشاط بيكتبه الخادم ومحدود بالاحتفاظ بدل حذف الواجهة؛ بحث trigram على الاسم والهاتف؛ منع حذف عميل عنده طلبات.

**أخدتها أنا (صحّحني):**
- الهاتف **مش فريد**، والمطابقة بقاعدة R7 (بتعالج `+965` و`00965`) بدل مساواة الأرقام الحرفية اللي بالواجهة.
- عمود `name_search` مطبّع للعربي (همزات الألف، الياء/الألف المقصورة، التاء المربوطة) وعليه فهرس trigram، بدل الفهرس على `name` الخام.
- فهرس trigram تالت على المدينة+الإيميل حتى يضل البحث مفهرس (الواجهة بتدوّر فيهم كمان).
- حد أدنى 7 أرقام للهاتف للعملاء كمان (الواجهة كانت بس "مش فاضي").
- `customers.export` و`/customers/options` جديدين (الصلاحية موجودة بالمصفوفة، والقائمة لازمة لنموذج الطلب بعد ما الترقيم صار من الخادم).
- الاحتفاظ بالنشاط 180 يوم (قابل للتعديل) بدل 60 سطر.
- إحصائيات العميل (`ICustomerOrderStats`) وعدّاد الاستعمال (`IUsageCounter<Customer>`) بيعبّيهم 06 (R4، §4.2)، حتى يضل ترتيب البناء حسب الاعتماد.
- `createdAt` بالـ API صار instant (`timestamptz`)؛ محوّل الواجهة بياخد التاريخ منه.

## 9. خارج النطاق
ربط جهة الاتصال بعميل (الشركة نص حر)، دمج العملاء المكررين، سجل تواصل لكل عميل، استيراد CSV، حدود ائتمان العملاء.

**انحرافات/تفاصيل أثناء التنفيذ (المسلَّم، 2026-12-07):**
- **`PhoneKey` و`ArabicSearch`** بالدومين (`Domain/Crm/PhoneKey.cs`، `Domain/Common/ArabicSearch.cs`، والأخير بيعطي نص SQL الـ`translate` نفسه لعمود `name_search`). **`ICustomerPhoneMatcher`** (`Application/Abstractions/Crm`) جديد: بيطبّق R7 (النشط الأقدم ثم الأقدم) وبيرجّع العميل متتبَّعاً، حتى يستعمله التحويل بالجزء 06.
- **`Activity` مش `Entity`** (بدون `xmin` وبدون تدقيق): كلاس بسيط بـ`Id` UUIDv7. الـ`ChangeMap` بيشتغل على أي نوع، والإصدار بحدث `activities` بيكون 0.
- **فهرس `phone_digits` الـbtree** (للمطابقة التامة) وفهرس **المدينة+الإيميل** التعبيري مكتوبين `migrationBuilder.Sql` بـ migration `Crm` (EF ما بيعبّر عنهم، وفهرسين على نفس العمود بيندمجوا). استعلام البحث بيكتب نفس التعبير (`COALESCE(city,'') || ' ' || COALESCE(lower(email),'')`) فبيبقى الفرع مفهرساً؛ الاختبار S4.5 بيلتقط الـSQL الفعلي اللي بيبعته الـAPI وبيعيده بـ`EXPLAIN` على 50,000 عميل (بعد `VACUUM`، متل الـautovacuum).
- **`LIKE` بحرف هروب صريح** (`\`): المزوّد ما بيحط هروب افتراضي، فـ`%` و`_` و`\` بنص البحث حرفية. البحث `q` ما بينخزّن بالكاش (معدل إصابة منخفض)، والقوائم من غير `q` مخزّنة (وسم `customers`/`contacts`، 5 د).
- **`ICustomerOrderStats`** بيرجّع `CustomerOrderTotals` بـ`init` properties (مش constructor) حتى يصير الـjoin على الاستعلام الفرعي قابلاً للترجمة؛ القائمة بتعمل LEFT JOIN والفرز بـSQL (الاختبار S4.9 بيستبدله بجدول اختبار ويتأكد من الترتيب بالـSQL).
- **أخطاء التحقق بالحقول المتداخلة:** مفاتيح `errors` صارت camelCase لكل جزء من المسار (`lines[0].width`).
- **`customer.status` الناقص:** بالإنشاء يعني `active`، وبالتعديل يعني "بدون تغيير". `kind` بـ`GET /activities` نص (kebab) بيتحقق منه (400 إذا غير معروف).
- **النشاط:** `GET /activities` مخزّن 60 ث (وسم `activities`)؛ `limit` الافتراضي 20 والأقصى 100؛ مع `since` بيرجع الأحدث بس (آخر `limit`) وبدون `nextCursor`. مهمة الاحتفاظ `ActivityRetentionService` (03:00 الكويت، قفل advisory، دفعات 5000 بـ`DELETE … LIMIT`) و`RunOnceAsync(retention)` متاحة للاختبار.
- **البذرة:** معرّفات ثابتة `01900000-0000-7000-8000-{0x100+n:x12}` للعملاء (c1..c12) و`{0x200+n}` لجهات الاتصال (t1..t5)؛ `CrmSeeder` (فقط مع `Seed:Demo`، كل جدول لو كان فاضي)؛ تواريخ الإنشاء بتتحرّك للخلف بعد الحفظ (`ExecuteUpdate`).
- **الاختبارات:** `FakeCustomerUsage` (عدّاد `orders` للحذف المحمي) و`FakeCustomerOrderStats` (جدول `test.probe_customer_stats`) بدل الجزء 06؛ `probe/activity-fail` و`probe/activity-ok` لـS4.11.
