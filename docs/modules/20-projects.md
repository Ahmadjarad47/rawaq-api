# الجزء 20: حسابات المقاولين والمشاريع الكبيرة — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **مُسلَّم**.
> المرجع من الكود (للفهم فقط): `Rawaq.Domain/Sales` (`Order`، `OrderItem`، `OrderPayment`، `QuotePricing`)، `Rawaq.Domain/Crm/Customer` (`Type` = lookup `customer-type`:
> `contractor` · `developer` · `showroom` · `individual`)، `Rawaq.Domain/Catalog/Product`، مستندات الجزء 13 (`IDocumentRenderer`، `IWorkbookWriter`، `DocumentTheme`).
> من الواجهة: `features/admin/customers/customer-detail.ts`، `features/admin/orders/order-form.ts`، `domain/quotes/pricing.ts`.

## 1. الهدف
جزء كبير من شغل رواق بيجي من **مقاولين ومطوّرين** بمشاريع عمارات وفلل بالجملة. هالجزء بيعطيهم معاملة خاصة:
- **مشروع** (`ContractProject`) لعميل مقاول، بيجمع تحته عدة طلبات، كل طلب = **مرحلة / طابق** (توصيل على دفعات). المشروع بيحسب مجاميعه (الإجمالي، المفوتر، المدفوع، المتبقي، المحتجز).
- **قائمة أسعار المقاول**: سعر ثابت لمنتج معيّن، أو نسبة خصم عامة على الكتالوج. السعر بيتقترح لحاله بنموذج الطلب، وبيدخل بتسعير عروض القياس الميداني (الجزء 21).
- **المحتجزات (Retention)**: نسبة من المفوتر بتضل محجوزة لحد التسليم وانتهاء مدة الحجز، وبتنفك بـ **إجراء صريح** بتاريخ.
- **كشف حساب** للمقاول (JSON + **PDF مصمّم** + **Excel مصمّم**) فيه الفواتير والدفعات والمحتجزات والرصيد الجاري.

بيعتمد على: 04 (العملاء)، 03 (المنتجات)، 06 (الطلبات والدفعات)، 13 (رقم الفاتورة وتاريخها، ومولّدات PDF/Excel)، 00 (الترقيم، الكاش، SSE).
بيستعمله: 21 (تسعير العرض الناتج عن القياس لما يكون إله عميل).

> ملاحظة تسمية: `masterdata.site_projects` (الجزء 02) هي **مشاريع معرض الموقع العام**. مشاريع هالجزء اسمها بالكود `ContractProject` والجدول `sales.contract_projects` والرابط `/contract-projects` حتى ما يصير خلط.

## 2. الجداول (schema `sales`)

### 2.1 `sales.contract_projects` (جديد)
| العمود | النوع | ملاحظات |
|---|---|---|
| `id` | uuid PK | |
| `no` | text NOT NULL UNIQUE | `PRJ-YYYY-NNN` من `numbering.counters` (`scope='project'`، سنوي) |
| `customer_id` | uuid NOT NULL FK `crm.customers` RESTRICT | المقاول |
| `name` | text NOT NULL | 2..120 |
| `site` | text NOT NULL | العنوان/الموقع 2..200 |
| `status` | text NOT NULL | `active` · `handed_over` · `closed`؛ CHECK |
| `retention_percent` | numeric(5,2) NOT NULL DEFAULT 0 | CHECK `0..20` |
| `retention_months` | smallint NOT NULL DEFAULT 12 | CHECK `0..36` — مدة الحجز بعد التسليم |
| `expected_handover` | date NULL | |
| `handed_over_on` | date NULL | CHECK `(status = 'active') = (handed_over_on IS NULL)` |
| `retention_released_on` | date NULL | |
| `retention_released_amount` | numeric(12,3) NULL | CHECK `(retention_released_on IS NULL) = (retention_released_amount IS NULL)` |
| `notes` | text NULL | ≤ 500 |
| + أعمدة `AuditableEntity` (`created_*`، `updated_*`، `version`) | | |

فهارس: `(customer_id, status)`، `(status, created_at DESC)`، trigram على `name` للبحث (نفس نمط `ArabicSearch`).

### 2.2 `sales.orders` (تعديل)
| العمود | التغيير |
|---|---|
| `project_id` | uuid NULL FK `sales.contract_projects` RESTRICT؛ فهرس partial `WHERE project_id IS NOT NULL` |
| `phase` | text NULL ≤ 60 (مثال: «الطابق 3»، «الفيلا B») |

CHECK: `phase IS NULL OR project_id IS NOT NULL`.

### 2.3 `sales.contractor_terms` (جديد — شروط المقاول، سطر لكل عميل)
| العمود | النوع | ملاحظات |
|---|---|---|
| `customer_id` | uuid PK FK `crm.customers` CASCADE | |
| `discount_percent` | numeric(5,2) NOT NULL DEFAULT 0 | CHECK `0..50` — خصم عام على سعر الكتالوج |
| `default_retention_percent` | numeric(5,2) NOT NULL DEFAULT 0 | CHECK `0..20` — بيتعبّى تلقائياً بالمشروع الجديد |
| `payment_terms_days` | smallint NOT NULL DEFAULT 0 | CHECK `0..180` — بيطلع بكشف الحساب بس (معلومة) |
| `notes` | text NULL ≤ 300 | |
| + `updated_at`، `updated_by`، `version` | | |

### 2.4 `sales.contractor_prices` (جديد — سعر ثابت لمنتج)
| العمود | النوع | ملاحظات |
|---|---|---|
| `customer_id` | uuid FK `crm.customers` CASCADE | |
| `product_id` | uuid FK `catalog.products` CASCADE | |
| `unit_price` | numeric(12,3) NOT NULL | CHECK `> 0 AND <= 99999.999` — سعر الباب **بالمقاس الافتراضي للمنتج** |
| `updated_at`، `updated_by` | | |
| PK `(customer_id, product_id)` | | فهرس على `product_id` |

### الكاش والأحداث
- `ChangeMap`: `ContractProject` → `projects`، `projects:{id}`، `customers:{customerId}`، `orders`؛ `ContractorTerms`/`ContractorPrice` → `contractor-pricing:{customerId}`، `customers:{customerId}`.
- تعديل `orders.project_id` أو دفعة على طلب بمشروع بيلمس `projects:{projectId}` كمان (الطلب أب المشروع بالحساب).
- SSE: topic `projects` (`created` · `updated` · `deleted`)، فلترة `orders.view`.
- عدّادات الاستعمال: `IUsageCounter<Customer>` ← مصدر جديد `projects`. `IUsageCounter<ContractProject>` ← `orders` (حذف المشروع محمي).

## 3. الصلاحيات
**ولا مفتاح جديد** (القناع `UInt128` فيه 26 بت فاضي بس، ومحجوزين لأجزاء تانية).

| العملية | المفتاح |
|---|---|
| قراءة المشاريع والكشف والأسعار | `orders.view` |
| إنشاء مشروع | `orders.create` |
| تعديل مشروع، تسليم، ربط/فك طلب، تعديل شروط وأسعار المقاول | `orders.edit` |
| فك المحتجزات (إجراء مالي) | `accounting.create` (نفس صلاحية الدفعات والفاتورة) |
| حذف مشروع | `orders.delete` |
| كشف الحساب PDF | `orders.view`؛ Excel: `orders.export` |

## 4. قواعد العمل
| # | القاعدة | الخطأ |
|---|---|---|
| R1 | الاسم 2..120، الموقع 2..200، الملاحظات ≤ 500، نسبة الحجز 0..20 بمنزلتين، مدة الحجز 0..36 | `Project.Invalid` (400، `failedRules`) |
| R2 | العميل موجود ومش محذوف/معطّل | `Project.CustomerNotFound` (422) / `Project.CustomerInactive` (422) |
| R3 | مشروع جديد بياخد `retention_percent` من `contractor_terms.default_retention_percent` إذا ما انبعتت قيمة | — |
| R4 | ربط طلب بمشروع: **نفس العميل** | `Order.ProjectCustomerMismatch` (422) |
| R5 | ما بينربط طلب جديد بمشروع حالته `closed` | `Project.Closed` (409) |
| R6 | `phase` بدون `projectId` | `Order.PhaseWithoutProject` (400) |
| R7 | تغيير عميل المشروع ممنوع إذا إله طلبات | `Project.HasOrders` (409) |
| R8 | تعديل `retention_percent` ممنوع بعد فك المحتجزات | `Project.RetentionReleased` (409) |
| R9 | **التسليم** (`handover`): من `active` بس، بتاريخ ≤ اليوم (كويت)؛ بيثبّت `handed_over_on` | `Project.NotActive` (409) / `Project.HandoverInFuture` (400) |
| R10 | **المحتجز** = `round3(retention_percent / 100 × المفوتر)`؛ **المفوتر** = Σ `total` للطلبات غير الملغاة اللي إلها `invoice_no` (الجزء 13). الطلبات غير المفوترة ما بيتحجز عليها | — |
| R11 | **تاريخ استحقاق المحتجز** = `handed_over_on + retention_months` شهر | — |
| R12 | **فك المحتجزات**: الحالة `handed_over`، ومرة وحدة؛ بتاريخ ≤ اليوم. قبل تاريخ الاستحقاق مسموح بس مع `early: true` (ببيّن تحذير بالواجهة). بيثبّت `retention_released_on` و`retention_released_amount` = المحتجز ساعتها؛ نشاط `project` | `Project.NotHandedOver` (409) / `Project.RetentionAlreadyReleased` (409) / `Project.RetentionNotDue` (409) |
| R13 | **الإغلاق** (`close`): من `handed_over`، والمحتجزات انفكّت (أو النسبة 0)، وكل طلبات المشروع مكتملة أو ملغاة، والمتبقي = 0 | `Project.CannotClose` (409، `reasons[]`: `retention` · `orders` · `due`) |
| R14 | إعادة فتح مشروع `closed` ← `handed_over` (بس، بدون تغيير بالأرقام) | `Project.NotClosed` (409) |
| R15 | حذف المشروع: بدون طلبات (عدّاد الاستعمال) | `Project.InUse` (409 + `usage`) |
| R16 | **سعر المقاول للباب** (القاعدة الوحيدة، دالة دومين `ContractorPricing.BasePrice`): (1) إذا في `contractor_prices` للعميل والمنتج ← `unit_price`؛ (2) وإلا إذا `discount_percent > 0` ← `round3(product.price × (1 − discount / 100))`؛ (3) وإلا `product.price`. الناتج بيدخل بـ `QuotePricing.ScaledUnitPrice(base, w, h, product.W, product.H)` **بدون أي تعديل على `QuotePricing`**. الإكسسوارات **بدون خصم** (نفس R8 بالجزء 05) | — |
| R17 | الأسعار **لقطة** على البنود متل اليوم: تغيير قائمة الأسعار ما بيغيّر طلبات أو عروض موجودة | — |
| R18 | الطلب بيضل يقبل `unitPrice` من الأدمن (سلوك 06 ما بيتغيّر)؛ سعر المقاول **اقتراح** من `price-check`، والفرق عنه بيتسجّل بالرد كـ `priceSource` بس | — |
| R19 | شروط المقاول: خصم 0..50، حجز افتراضي 0..20، أيام الدفع 0..180، ملاحظات ≤ 300 | `Contractor.TermsInvalid` (400، `failedRules`) |
| R20 | سعر ثابت: المنتج موجود، `0 < unit_price ≤ 99999.999` بـ 3 منازل؛ الاستبدال الكامل للقائمة ≤ 500 سطر، بدون تكرار منتج | `Contractor.PriceInvalid` (400) / `Contractor.ProductNotFound` (422) |
| R21 | **كشف الحساب**: لعميل، مع فلتر اختياري `projectId`، وفترة `from..to` (افتراضي: آخر 12 شهر، أقصى 5 سنين). الحركات: **مدين** = فاتورة طلب (بتاريخ `invoiced_at` بتوقيت الكويت، بمبلغ `total`)؛ **دائن** = دفعة (بتاريخ `paid_on`)؛ **فك محتجز** = سطر معلومة بمبلغ صفر بالرصيد. **رصيد أول المدة** = المدين − الدائن قبل `from`. الرصيد الجاري بعد كل سطر | `Statement.RangeInvalid` (400) |
| R22 | بالكشف قسم منفصل «طلبات غير مفوترة» (إجمالي ومدفوع كل طلب) لأن دفعاتها بتنحسب دائن من غير ما يكون في مدين مقابلها | — |
| R23 | ملخص الكشف: المفوتر، المدفوع، المحتجز غير المستحق، **المستحق الآن** = `max(0, الرصيد − المحتجز غير المنفك)` | — |
| R24 | `lang` = `ar` · `en` متل 13 | `Document.InvalidLang` (400) |

## 5. الروابط
| الرابط | الصلاحية | الطلب | الرد |
|---|---|---|---|
| `GET /api/v1/contract-projects` | `orders.view` | `customerId`، `status` (`active`\|`handed_over`\|`closed`\|`all`)، `q`، `sort` (`newest`\|`name`\|`due`)، `page`، `pageSize` ≤ 200 | `PagedList<ProjectListItem>`: `id, no, name, customerId, customerName, site, status, ordersCount, total, invoiced, paid, due, retentionHeld, expectedHandover, version` |
| `GET /api/v1/contract-projects/{id}` | `orders.view` | — | التفاصيل + `orders: [{ id, no, phase, stage, status, total, paid, due, invoiceNo }]` + `retention: { percent, months, held, dueOn, releasedOn, releasedAmount }` + `ETag` |
| `POST /api/v1/contract-projects` | `orders.create` | `{ customerId, name, site, retentionPercent?, retentionMonths?, expectedHandover?, notes? }` | 201 + `Location` + `ETag`؛ نشاط `project` |
| `PUT /api/v1/contract-projects/{id}` | `orders.edit` + `If-Match` | نفس الجسم | 200 + `ETag` (R7، R8) |
| `POST /api/v1/contract-projects/{id}/handover` | `orders.edit` + `If-Match` | `{ on }` | 200 + `ETag` (R9) |
| `POST /api/v1/contract-projects/{id}/release-retention` | `accounting.create` + `If-Match` | `{ on, early? }` | 200 + `ETag` (R12) |
| `POST /api/v1/contract-projects/{id}/close` · `/reopen` | `orders.edit` + `If-Match` | — | 200 + `ETag` (R13، R14) |
| `DELETE /api/v1/contract-projects/{id}` | `orders.delete` + `If-Match` | — | 204 (R15) |
| `POST /api/v1/orders` · `PUT /api/v1/orders/{id}` | كما في 06 | يضاف `projectId?`، `phase?` | يضاف `project: { id, no, name } \| null`، `phase` (R4–R6) |
| `GET /api/v1/orders` | كما في 06 | فلتر جديد `projectId` | يضاف `projectId`، `phase` |
| `GET /api/v1/customers/{id}/contractor` | `orders.view` | — | `{ terms: {…} \| null, prices: [{ productId, productName, productNameEn, defaultWidth, defaultHeight, catalogPrice, unitPrice }] }` + `ETag` (نسخة الشروط) |
| `PUT /api/v1/customers/{id}/contractor/terms` | `orders.edit` + `If-Match` (أو `If-None-Match: *` لأول مرة) | `{ discountPercent, defaultRetentionPercent, paymentTermsDays, notes? }` | 200 + `ETag` (R19) |
| `PUT /api/v1/customers/{id}/contractor/prices` | `orders.edit` + `If-Match` الشروط | `{ prices: [{ productId, unitPrice }] }` — **استبدال كامل** | 200 + القائمة (R20) |
| `POST /api/v1/customers/{id}/price-check` | `orders.view` | `{ lines: [{ productId, width, height, qty, accessoryIds? }] }` (≤ 100) | `{ lines: [{ productId, basePrice, priceSource: 'fixed'\|'discount'\|'catalog', unitPrice, accessoriesPerDoor, lineTotal }], total }` (R16) |
| `GET /api/v1/customers/{id}/statement` | `orders.view` | `from`، `to`، `projectId?` | `{ customer, project?, from, to, opening, rows: [{ date, kind: 'invoice'\|'payment'\|'retention-release', ref, orderNo, projectNo, phase, debit, credit, balance }], uninvoiced: [...], summary: { invoiced, paid, retentionHeld, dueNow, closing } }` (R21–R23) |
| `GET /api/v1/customers/{id}/statement.pdf` | `orders.view` | نفس الفلاتر + `lang` | `application/pdf`، `statement-<customer>-YYYY-MM-DD.pdf`، `inline` |
| `GET /api/v1/customers/{id}/statement.xlsx` | `orders.export` | نفس الفلاتر | xlsx (§6.2) |

## 6. التصميم (إلزامي، نفس هوية الجزء 13)

### 6.1 كشف الحساب PDF (A4 عمودي)
1. **الرأس** نفس الفاتورة (الشعار + بيانات الشركة) وعلى الجهة التانية «كشف حساب» بخط كبير، الفترة، وتاريخ الإصدار.
2. **بطاقتين**: «العميل» (الاسم، النوع، التلفون، أيام الدفع) و«المشروع» (الرقم، الاسم، الموقع، الحالة، نسبة الحجز) — بطاقة المشروع بتنشال إذا الكشف لكل المشاريع.
3. **شريط ملخص** بأربع خانات: المفوتر · المدفوع · المحتجز · **المستحق الآن** (خلفية فحمية، رقم كبير).
4. **جدول الحركات**: التاريخ · المرجع (رقم الفاتورة/الإيصال) · البيان (رقم الطلب + المرحلة) · مدين · دائن · الرصيد. سطر «رصيد أول المدة» بالأول وسطر «الرصيد الختامي» بالآخر بخط عريض. سطر فك المحتجز بلون الكتّاني الغامق مع أيقونة.
5. **جدول الطلبات غير المفوترة** (إذا في) بخط أصغر.
6. **التذييل** نفس 13 + سطر «يرجى مراجعة الكشف خلال 15 يوم» من ملاحظة المستندات.
7. الصفحات الكتيرة: رأس الجدول بيتكرر، و«الرصيد المنقول» بأول كل صفحة.

### 6.2 كشف الحساب Excel
نفس قواعد 13 §6.3 (RTL، صف عنوان فحمي مدموج، رأس مجمّد مع فلتر، صيغ `#,##0.000`، تواريخ حقيقية). شيتين: «الحركات» (مع عمود رصيد بمعادلة جارية) و«الملخص» (المفوتر، المدفوع، المحتجز، المستحق، مع `SUBTOTAL` على الحركات).

## 7. البيانات الأولية
- دايماً: ولا شي (العدّاد `project` بيتولّد عند أول استعمال).
- تطوير فقط: مقاول واحد من الـ seed (نوع `contractor`) بشروط خصم 8% وحجز 10%، و3 أسعار ثابتة، ومشروع «برج السالمية» فيه 3 طلبات (طابق 1 مفوتر ومدفوع جزئياً، طابق 2 مفوتر، طابق 3 غير مفوتر)، ومشروع تاني `handed_over` جاهز لفك المحتجز.

## 8. سيناريوهات القبول
1. **S20.1** إنشاء مشروع لمقاول عنده حجز افتراضي 10% بدون `retentionPercent` ← المشروع بـ 10%، رقم `PRJ-2026-001` (R3).
2. **S20.2** مشروع بعميل مش موجود ← 422 `Project.CustomerNotFound`؛ بنسبة 25% ← 400 (R1).
3. **S20.3** إنشاء طلب بـ `projectId` لعميل تاني ← 422 `Order.ProjectCustomerMismatch` (R4)؛ `phase` بدون مشروع ← 400 (R6).
4. **S20.4** طلب لمشروع `closed` ← 409 `Project.Closed` (R5).
5. **S20.5** مشروع فيه طلبين مفوترين (1000 + 500) وطلب غير مفوتر (300)، حجز 10% ← `invoiced = 1500`، `retentionHeld = 150.000`، و`total = 1800` (R10).
6. **S20.6** تسليم بتاريخ بكرا ← 400؛ تسليم صحيح ← `handed_over`، و`retention.dueOn` = التاريخ + 12 شهر (R9، R11).
7. **S20.7** فك المحتجز قبل الاستحقاق بدون `early` ← 409 `Project.RetentionNotDue`؛ مع `early: true` ← بيتثبّت المبلغ؛ مرة تانية ← 409 (R12).
8. **S20.8** فك المحتجز بدون `accounting.create` ← 403.
9. **S20.9** إغلاق مشروع فيه طلب لسا بالإنتاج ← 409 مع `reasons: ["orders"]` (R13).
10. **S20.10** حذف مشروع إله طلب ← 409 `Project.InUse` مع `usage`؛ مشروع فاضي ← 204 (R15).
11. **S20.11** `price-check`: منتج سعره 64 (90×210)، المقاول عنده سعر ثابت 55، مقاس 100×230 ← `basePrice = 55`، `priceSource = fixed`، `unitPrice = roundHalf(55 × (23000/18900)^0.8)` (R16).
12. **S20.12** نفس المنتج بدون سعر ثابت وخصم 10% ← `basePrice = 57.600`، `priceSource = discount`؛ عميل بدون شروط ← `catalog` و64 (R16).
13. **S20.13** تعديل السعر الثابت بعد إنشاء طلب ← بنود الطلب ما بتتغيّر (R17).
14. **S20.14** استبدال قائمة أسعار فيها نفس المنتج مرتين ← 400 (R20)؛ بدون `If-Match` ← 428؛ ETag قديم ← 412.
15. **S20.15** كشف حساب لفترة فيها فاتورتين ودفعتين وفاتورة قبل `from` ← `opening` صحيح، الرصيد الجاري صحيح بكل سطر، والملخص `dueNow = closing − retentionHeld` (R21، R23).
16. **S20.16** كشف فيه دفعة على طلب غير مفوتر ← الدفعة دائن، والطلب بقسم `uninvoiced` (R22).
17. **S20.17** `statement.pdf` ← `%PDF`، النص فيه «كشف حساب» واسم العميل والرصيد الختامي بـ 3 منازل؛ `lang=en` ← LTR.
18. **S20.18** `statement.xlsx` ← شيتين، RTL، صف عنوان مدموج، رأس مجمّد، المبالغ أرقام، `SUBTOTAL` بالملخص؛ بدون `orders.export` ← 403.
19. **S20.19** فترة أكتر من 5 سنين أو `from > to` ← 400 `Statement.RangeInvalid`.
20. **S20.20** إضافة دفعة على طلب بمشروع ← حدث SSE `projects/updated` للمشروع ومجاميعه بتتحدّث (الكاش بيتبطّل).

## 9. قرارات
**من المالك:** فكرة حسابات المقاولين والمشاريع والمحتجزات وكشف الحساب (الفكرة 3)؛ كل PDF وExcel بتصميم مرتّب؛ **جدول الدفعات حسب المراحل ورابط الدفع مش مطلوبين** (الفكرة 2 مستبعدة).

**قرارات أخدتها (صحّحني):**
1. **مرحلة/طابق = طلب منفصل** مربوط بالمشروع، مش بنود جوّا طلب واحد. هيك كل مرحلة إلها إنتاج وتوصيل وفاتورة لحالها وما منلمس منطق الطلب.
2. **أولوية السعر:** سعر ثابت للمنتج ← خصم عام ← سعر الكتالوج. الثابت محسوب للمقاس الافتراضي وبيمرق بنفس معامل المقاس. الإكسسوارات بدون خصم.
3. **الطلب بيضل يقبل السعر اليدوي** (متل اليوم)؛ سعر المقاول بيتعبّى تلقائياً بالنموذج من `price-check`. ما فرضنا السعر بالسيرفر حتى ما نكسر تعديلات الأدمن.
4. **المحتجز على المفوتر بس** (مش على إجمالي الطلبات)، على مستوى المشروع كلّه، مش لكل طلب. فكّه دفعة وحدة بإجراء صريح.
5. المحتجز **ما بيغيّر `paid`/`due` تبع الطلبات**؛ هو بس بيفصل بالكشف بين «المستحق الآن» و«المحتجز». يعني متابعة الذمم القديمة (09) بتضل تشوف المتبقي كامل.
6. ما في تقييد على نوع العميل بالسيرفر (رموز `customer-type` قابلة للتعديل)؛ الواجهة بتبيّن تبويب المقاول لكل نوع غير `individual`.
7. الكشف **بيتولّد عند الطلب** (ما بينخزّن)، والمدين = الفاتورة الصادرة (الجزء 13)، مش إنشاء الطلب.
8. أنواع نشاط جديدة: `project` (إنشاء، تسليم، فك محتجز، إغلاق) — بتنضاف لـ `ActivityKind` مع CHECK.

## 10. خارج النطاق
جدول دفعات حسب المراحل وروابط الدفع (مستبعد من المالك)، بوابة دخول للمقاول، حد ائتماني وإيقاف الطلبات عند تجاوزه، محتجز لكل طلب أو فك جزئي، مستخلصات أعمال (progress billing) بنسبة إنجاز، أسعار حسب فترة زمنية (`valid_from/to`)، أسعار مختلفة حسب اللون أو المقاس، خصم على الإكسسوارات، ضريبة، إرسال الكشف بالإيميل/واتساب (الجزء 18).

## 11. الواجهة (rawaq-web) — بعد الباك
- **قائمة جديدة** «المشاريع» بمجموعة المبيعات (`/admin/projects`، صلاحية `orders`): جدول مع فلاتر الحالة والعميل، KPIs (مشاريع نشطة، المفوتر، المحتجز الكلي، المستحق).
- **صفحة المشروع** `/admin/projects/:id`: بطاقة المجاميع، جدول المراحل (الطلبات) مع زر «طلب مرحلة جديدة» بيفتح نموذج الطلب معبّى بالعميل والمشروع، بطاقة المحتجزات (المبلغ، تاريخ الاستحقاق، زر «فك المحتجز» مع تأكيد وتحذير إذا مبكر)، أزرار التسليم والإغلاق، وزر «كشف الحساب» (PDF/Excel).
- **صفحة العميل**: تبويب «المقاول» (لكل نوع غير فرد): الشروط (خصم، حجز افتراضي، أيام الدفع) وجدول الأسعار الثابتة قابل للتعديل (منتج، سعر الكتالوج، سعر المقاول، الفرق %)، وتبويب «كشف الحساب» بفلتر فترة ومشروع.
- **نموذج الطلب**: حقل «المشروع» (autocomplete من مشاريع العميل النشطة) و«المرحلة»؛ لما يتغيّر العميل أو المنتج أو المقاس بينطلب `price-check` وبيتعبّى السعر مع شارة صغيرة (`ثابت` / `خصم 8%`)، والأدمن بيقدر يعدّل.
- **قائمة الطلبات**: عمود/شارة المشروع والمرحلة، وفلتر المشروع.

## 12. انحرافات أثناء التنفيذ
- **نص الحالة:** `handed-over` (kebab، متل `in-progress` بالطلبات) بدل `handed_over` بالمواصفة، بالـ API وبالقاعدة وبفلتر `status`؛ نفس كل الحالات الباقية بالنظام.
- **مفاتيح الصلاحيات:** ولا مفتاح جديد؛ مواضيع SSE/الكاش الجديدة `projects` و`contractor-pricing` (كلاهما `orders.view`).
- **الأسعار بلا شروط:** `PUT .../contractor/prices` لعميل ما إله شروط بينشئ شروط افتراضية (صفر) بنفس الحفظ بدون If-Match، وإلا (شروط موجودة) If-Match إلزامي (428/412). وشروط أول مرة بتنقبل بدون header (201) بدل اشتراط `If-None-Match: *`.
- **المجاميع:** كل أرقام المشروع (الإجمالي والمفوتر والمدفوع والمتبقي وعدد الطلبات) من الطلبات غير الملغاة؛ طلب ملغى ما بيدخل. الحذف (R15) بيحسب كل الطلبات حتى الملغاة.
- **مدين الكشف:** فاتورة طلب ملغى ما بتنحسب مدين (الفاتورة ملغاة بالختم)؛ دفعاته بتضل دائن. المحتجز بالكشف = نسبة المشاريع غير المنفكّة من المفوتر لحد `to`.
- **تحديث المشروع مع كل تغيير بطلب:** أي إنشاء/تعديل/دفعة/فاتورة/إلغاء/مرحلة/حذف لطلب بمشروع بيلمس المشروع (نسخته وحدثه `projects/updated` والكاش)؛ ممكن يعطي 412 لو طلبين من نفس المشروع انحفظوا بنفس اللحظة.
- **الـ PDF:** عنوان «كشف حساب» وأسماء العميل والمشروع بخط Tajawal (مش Noto Kufi) لأن استخراج النص من خط Kufi المتغيّر بيفقد النقط (البحث بالـ PDF)؛ الأرقام والملخص بخط العناوين. الصفحات بتتقسم بعدد الصفوف (10 بالأولى، 24 بالباقي) وكل صفحة بعد الأولى بتبدأ بـ«الرصيد المنقول».
- **اسم الملف:** `statement-<ASCII slug الاسم أو 8 خانات من id>-YYYY-MM-DD` حتى يضل الـ header آمن.
- **المنتجات بالسعر الثابت:** الإكسسوارات بدون خصم؛ `QuotePricing` ما اتغيّر، والمنطق بـ`ContractorPricing` و`ContractorPriceResolver` (للجزء 21). عروض الموقع العام (بلا عميل) ما إلها سعر مقاول.
- **بيانات التطوير:** `ProjectSeeder` بيربط/بيفوتر طلبات من الـ seed الموجودة بدل ما يضيف طلبات (حتى ما تتغيّر أعداد الجزء 06)؛ بيشتغل من `Program.cs` فقط وليس من تهيئة الاختبارات.
- **ما انعمل:** معاينة Excel بصرياً (مثل الجزء 13).
