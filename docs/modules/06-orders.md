# الجزء 06: الطلبات — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **مُسلَّم (2026-12-07)** مع تحويل العرض لطلب (05) (معتمدة مسبقاً من المالك ضمن الخطة، 2026-12-06).
>
> المراجع (للفهم فقط): `rawaq-web/src/app/domain/orders/order.ts` (+ `order.spec.ts`)، `features/admin/orders/*`، `features/admin/customers/customer-detail.ts`،
> `features/admin/dashboard/dashboard.charts.ts` (`monthlyRevenue`)، `data/mock/seed.ts` (`seedOrders`).

## 1. الهدف
مجمّع الطلب (Order aggregate) مع البنود والدفعات (لكل واحد معرّف)، والمجاميع المخزّنة (`total`، `paid`، `sort` (`newest`|`due`|`amount`)، `include` (`items`|`payments`|`items,payments`)، `page`، `pageSize` (≤200) | `PagedList<OrderListItem>`: `id, no, customerId, customerName, site, status, statusKey, stage, stageKey, orderDate, dueDate, lateDays, doorCount, total, paid, due, paymentState, version, items?, payments?`، `door_count`) اللي بيحافظ عليها المجمّع نفسه.
آلة المراحل والحالة **متل الواجهة بالظبط** (`withStage`، `cancelOrder`، `reopenOrder`)، وقواعد الدفعات (`checkPayment`) والمسودة (`validateDraft`).
القوائم بفلاتر وفرز وعدّادات بـ SQL، وتصدير CSV.
بيعتمد عليه:
- 05: التحويل بيستعمل `Order.Create`، وبينبنى بآخر هالجزء.
- 07: السندات مربوطة بطلب.
- 08: الإنتاج والجودة والتوصيل بيغيّروا المرحلة عبر `IOrderStageService`.
- 09: الإيراد الشهري، الذمم، ETA.

بيعبّي نقاط التمديد تبع 04 (`ICustomerOrderStats`، و`IUsageCounter<Customer>`) و03 (`IUsageCounter<Product>`) و02 (`IUsageCounter<LookupRef>` للون البند)، وبيعرّف `IUsageCounter<Order>` لـ 07/08.

## 2. الجداول (schema `sales`)

### 2.1 `sales.orders`
| العمود | النوع | القيود |
|---|---|---|
| `id` | uuid | PK، UUIDv7 |
| `order_no` | text | NOT NULL، UNIQUE، `ORD-YYYY-NNNNN` (R1) |
| `customer_id` | uuid | NOT NULL، FK → `crm.customers(id)` ON DELETE RESTRICT |
| `site` | text | NOT NULL، 1..150 |
| `status` | text | NOT NULL، CHECK `IN ('pending','in-progress','completed','cancelled')` |
| `stage` | smallint | NOT NULL، CHECK `BETWEEN 0 AND 5` (0 قياس، 1 إنتاج، 2 جودة، 3 جاهز، 4 مُسلَّم، 5 مُركَّب) |
| `order_date` | date | NOT NULL — تاريخ الطلب التجاري (اليوم بتوقيت الكويت عند الإنشاء) |
| `due_date` | date | NOT NULL؛ CHECK `due_date >= order_date` |
| `notes` | text | NULL ≤ 2000 |
| `total` | numeric(12,3) | NOT NULL ≥ 0 — Σ `qty × unit_price` (المجمّع) |
| `paid` | numeric(12,3) | NOT NULL ≥ 0 — Σ الدفعات (المجمّع)؛ CHECK `paid <= total` |
| `sort` (`newest`|`due`|`amount`)، `include` (`items`|`payments`|`items,payments`)، `page`، `pageSize` (≤200) | `PagedList<OrderListItem>`: `id, no, customerId, customerName, site, status, statusKey, stage, stageKey, orderDate, dueDate, lateDays, doorCount, total, paid, due, paymentState, version, items?, payments?` | numeric(12,3) | **generated stored** `total - paid` |
| `door_count` | int | NOT NULL ≥ 0 — Σ `qty` |
| `stage_changed_at` | timestamptz | NOT NULL |
| `completed_at`, `cancelled_at` | timestamptz | NULL؛ بينضبطوا مع انتقالات الحالة |
| ختم التدقيق + `xmin` | | `version` / ETag |
| CHECK اتساق | | `status <> 'pending' OR stage = 0` · `status <> 'completed' OR stage = 5` · `stage <> 5 OR status IN ('completed','cancelled')` |

### 2.2 `sales.order_items`
| العمود | النوع | القيود |
|---|---|---|
| `id` | uuid | PK |
| `order_id` | uuid | FK → `orders` ON DELETE CASCADE |
| `line_no` | smallint | UNIQUE `(order_id, line_no)` — ترتيب العرض |
| `product_id` | uuid | NOT NULL، FK → `catalog.products(id)` ON DELETE RESTRICT |
| `color` | text | NULL، كود lookup نوع `door-color`؛ مع `color_kind text NOT NULL DEFAULT 'door-color' CHECK (color_kind = 'door-color')` وFK مركّب (`color_kind`,`color`) → `masterdata.lookups(kind, code)` RESTRICT (نمط 02) |
| `width`, `height` | smallint | NULL، CHECK `1..1000` (سم) |
| `qty` | int | NOT NULL، CHECK `1..10000` |
| `unit_price` | numeric(12,3) | NOT NULL ≥ 0 |
| `line_total` | numeric(12,3) | generated stored `qty * unit_price` |

### 2.3 `sales.order_payments`
| العمود | النوع | القيود |
|---|---|---|
| `id` | uuid | PK |
| `order_id` | uuid | FK → `orders` ON DELETE CASCADE |
| `amount` | numeric(12,3) | NOT NULL، CHECK `> 0` |
| `paid_on` | date | NOT NULL |
| `method` | text | NOT NULL، CHECK `IN ('cash','knet','transfer','cheque')` |
| `note` | text | NULL ≤ 300 |
| `created_at`, `created_by` | | ختم الإنشاء (الدفعة ما بتتعدّل؛ بتنحذف وبتنضاف من جديد) |

البنود والدفعات **أبناء** للمجمّع. أي تغيير على ابن بيعلّم الجذر معدّل (`Order.Touch()` ← `updated_at`)، فبيتغيّر `xmin` والـ ETag، وبيطلع إشعار `orders/updated` واحد للجذر (R14).

### 2.4 الفهارس / Indexes
| الجدول | الفهرس | ليش |
|---|---|---|
| `orders` | UNIQUE `(order_no)` | الرقم البشري |
| `orders` | partial `(status, due_date) WHERE status IN ('pending','in-progress')` | المتأخر، القريب (`dueWithinDays`)، حمل الطلبات المفتوحة لـ ETA (09) — جزء صغير من الجدول |
| `orders` | btree `(status, stage)` | عدّادات المراحل ولوحة Kanban |
| `orders` | btree `(customer_id, order_date DESC)` | طلبات العميل، عدّاد `IUsageCounter<Customer>`، `GROUP BY` إحصائيات العميل |
| `orders` | btree `(order_date DESC, order_no DESC)` | فرز `newest` بدون Sort، ومدى الإيراد الشهري (09) |
| `orders` | GIN `gin_trgm_ops` على `(order_no \|\| ' ' \|\| site)` | بحث `q` بالرقم أو الموقع |
| `order_items` | UNIQUE `(order_id, line_no)` | تحميل البنود بالترتيب |
| `order_items` | btree `(product_id)` | عدّاد `IUsageCounter<Product>` (03)، المبيعات حسب المنتج (09) |
| `order_items` | btree `(color_kind, color)` | عدّاد `IUsageCounter<LookupRef>` للون (02) وفحص RESTRICT عند حذف لون |
| `order_payments` | btree `(order_id, paid_on)` | تحميل دفعات الطلب بالترتيب |
| `order_payments` | btree `(paid_on)` | التحصيل الشهري وأعمار الذمم (09) |

فرز `amount` بيفرز المجموعة المفلترة بالذاكرة (آلاف الطلبات بالسنة)، فما بدو فهرس على `total`. فهرس اللون موجود لأن 02 بيعدّ الاستعمال بـ `GROUP BY` على عمود مفهرس (قاعدة 00).

## 3. الصلاحيات
| العملية | المفتاح |
|---|---|
| القائمة، العدّادات، التفاصيل | `orders.view` |
| إنشاء | `orders.create` |
| تعديل، المرحلة، إلغاء/إعادة فتح | `orders.edit` |
| إضافة/حذف دفعة (عملية مالية) | `accounting.create` (عند دور المحاسب بالبذرة، 01) |
| حذف | `orders.delete` |
| تصدير CSV | `orders.export` |

فلترة SSE: `orders` → `orders.view`.

## 4. قواعد العمل
| # | القاعدة | الخطأ |
|---|---|---|
| R1 | `order_no = ORD-{سنة order_date}-{n:D5}` من `numbering.counters(scope='order', year)` بنفس المعاملة (بدون فجوات عند rollback). الإنشاء `ITransactionalCommand` | — |
| R2 | **المسودة** (`validateDraft`): `customerId` مطلوب؛ `site` مش فاضي بعد trim (≤150)؛ `dueDate` مطلوب؛ 1..100 بند؛ `qty` عدد صحيح موجب | 400 لكل حقل (`customer`/`site`/`sort` (`newest`|`due`|`amount`)، `include` (`items`|`payments`|`items,payments`)، `page`، `pageSize` (≤200) | `PagedList<OrderListItem>`: `id, no, customerId, customerName, site, status, statusKey, stage, stageKey, orderDate, dueDate, lateDays, doorCount, total, paid, due, paymentState, version, items?, payments?`/`items`/`qty`) |
| R3 | العميل لازم يكون موجود؛ وإذا جديد على الطلب (إنشاء أو تغيير) لازم يكون **نشط** | 422 `Order.CustomerNotFound` / `Order.CustomerInactive` |
| R4 | المنتج موجود؛ البند الجديد (بدون `id`) لازم منتجه **نشط**؛ اللون إذا انبعت لازم يكون من ألوان المنتج؛ `unitPrice ≥ 0` بـ 3 منازل كحد أقصى | 422 `Order.ProductNotFound` / `Order.ProductInactive` / `Order.ColorNotOffered`؛ 400 |
| R5 | `dueDate >= order_date` | 422 `Order.DueBeforeOrderDate` |
| R6 | **التعديل** بيحافظ على الرقم والدفعات والمرحلة والحالة (`applyDraft`). البنود بمعرّفاتها: الموجود بيتحدّث، الغايب بينحذف، اللي بدون `id` بينضاف. `id` مش تبع الطلب ← رفض | 422 `Order.ItemNotFound` |
| R7 | ما بيتعدّل طلب ملغي (لازم إعادة فتح أول) | 409 `Order.Cancelled` |
| R8 | بعد التعديل لازم `total >= paid` | 422 `Order.TotalBelowPaid` |
| R9 | **المرحلة** (`withStage`) — `stage ∈ 0..5`. الطلب الملغي ما بتتغيّر مرحلته. نفس المرحلة ← بدون تغيير (200، بلا حدث). الحالة الجديدة: `stage = 5` ← `completed`؛ `stage = 0` والحالة `completed` ← `pending`؛ `stage > 0` ← `in-progress`؛ غير هيك (`stage = 0` من `pending`/`in-progress`) ← **الحالة ما بتتغيّر** | 409 `Order.Cancelled`؛ 400 |
| R10 | **الإلغاء** (`cancelOrder`): من أي حالة غير ملغية؛ المرحلة والبيانات بتضل؛ `cancelled_at = now` | 409 `Order.AlreadyCancelled` |
| R11 | **إعادة الفتح** (`reopenOrder`): بس للملغي: `status = pending` ثم `withStage(stage)` ← 5 = `completed`، >0 = `in-progress`، 0 = `pending` | 409 `Order.NotCancelled` |
| R12 | **الدفعة** (`checkPayment`)، بالترتيب: الطلب مش ملغي؛ المبلغ رقم > 0؛ بيتقرّب لـ 3 منازل (AwayFromZero)؛ `amount <= due + 0.0005`. كمان: `paidOn` مش بالمستقبل (توقيت الكويت)؛ `method` من القائمة | 409 `Order.PaymentOnCancelled`؛ 400 `amount`؛ 422 `Order.PaymentExceedsDue` (التفصيل فيه الحد)؛ 422 `Order.PaymentInFuture` |
| R13 | حذف دفعة: لازم تكون تبع الطلب؛ مسموح حتى على الملغي (تصحيح) | 404 `Order.PaymentNotFound` |
| R14 | المجمّع بيعيد حساب `total`، `paid`، `door_count` بعد كل تغيير، وبيضبط `completed_at` (دخول/خروج من `completed`) و`stage_changed_at` | — |
| R15 | **الحذف:** ممنوع إذا فيه دفعات (قاعدة المجمّع)، أو إذا مجموع `IUsageCounter<Order>` > 0 (07: سندات؛ 08: فحوصات، مهام) → `usage[{source,n}]` (آلية 00؛ الـ FK RESTRICT بيحمي من السباق). إذا الطلب جاي من عرض، العرض بيرجع `contacted` و`order_id = NULL` بنفس المعاملة | 409 `Order.HasPayments` / `Order.InUse` |
| R16 | **الحالة المشتقة** `statusKey`: `overdue` إذا `status IN (pending, in-progress)` و`due_date < اليوم`؛ غير هيك = `status`. `lateDays = اليوم − due_date`. **حالة الدفع**: `unpaid` إذا `paid <= 0`، `paid` إذا `paid >= total`، غير هيك `partial` | — |
| R17 | "اليوم" دايماً `IClock.Today` بتوقيت `Asia/Kuwait` | — |
| R18 | تعديل بدون `If-Match` ← 428، بـ ETag قديم ← 412 (كل PUT/PATCH/DELETE/POST حالة على الطلب أو أبنائه) | 428/412 |

### 4.1 الخدمات الداخلية للأجزاء التانية (Application `Features/Sales/Orders/Common`)
| الخدمة | الاستعمال |
|---|---|
| `Order.Create(no, customerId, site, orderDate, dueDate, notes, items)` → `Result<Order>` (دومين) | رابط الإنشاء + تحويل العرض (05) |
| `IOrderNumbers.NextAsync(orderDate, ct)` | R1، داخل معاملة المستدعي |
| **`IOrderStageService.MoveAsync(orderId, targetStage, ct)`** → `Result<StageMove(orderNo, fromStage, toStage, fromStatus, toStatus)>` | 08: بدء الإنتاج ← 1، نتيجة الجودة (`stageAfter`)، حالة التوصيل (`stageForStatus`) |
| `IUsageCounter<Customer>` ← `OrdersPerCustomerCounter` (مصدر `orders`) | 04 R4: `count(*)` على `(customer_id, …)` |
| `ICustomerOrderStats` ← بديل الأصفار تبع 04 (مزوّد إحصائيات، مش حارس) | `GROUP BY customer_id`: `count(*)`، `sum(total) FILTER (WHERE status <> 'cancelled')`، `sum(paid) FILTER (…)` |
| `IUsageCounter<Product>` ← `OrderItemsPerProductCounter` (مصدر `orders`) | 03 R6: `count(DISTINCT order_id)` على `order_items(product_id)` |
| `IUsageCounter<LookupRef>` ← عدّاد ألوان البنود (مصدر `orders`) | 02 R6: على `order_items(color_kind, color)` |
| `IUsageCounter<Order>` (العقد من 00، الأهداف هون) | 07 (`vouchers`) و08 (`inspections`، `jobs`) بيسجّلوا عدّاداتهم (R15) |

`IOrderStageService`:
- بيقفل سطر الطلب (`IDbLocks`، `FOR UPDATE`) وبيستدعي `order.MoveToStage(target)` (R9)، فمنطق المراحل بيضل جوّا المجمّع.
- بيكتب نشاط `stage` («ORD-… انتقل إلى فحص الجودة»).
- **ما بيعمل `SaveChanges`**: الحفظ مع أمر المستدعي، وهو لازم يكون `ITransactionalCommand`.
- نفس المرحلة ← نجاح بدون تغيير وبدون نشاط. الطلب الملغي ← `Order.Cancelled`، والمستدعي بيقرّر يفشل أو يتجاهل.
- ما بيحتاج `If-Match` (المستدعي ما عنده ETag الطلب)؛ القفل والـ `xmin` بيمنعوا الكتابة فوق تغيير متزامن (409 إعادة محاولة).

## 5. الروابط
| الرابط | الصلاحية | الطلب | الرد | ملاحظات |
|---|---|---|---|---|
| `GET /api/v1/orders` | `orders.view` | `status` (`all`\|`pending`\|`in-progress`\|`completed`\|`cancelled`\|`overdue`)، `active` (bool)، `pay` (`unpaid`\|`partial`\|`paid`)، `stage` (0..5)، `customerId`، `dueWithinDays` (0..365)، `from`/`to` (`order_date`)، `q`، `sort` (`newest`|`due`|`amount`)، `include` (`items`|`payments`|`items,payments`)، `page`، `pageSize` (≤200) | `PagedList<OrderListItem>`: `id, no, customerId, customerName, site, status, statusKey, stage, stageKey, orderDate, dueDate, lateDays, doorCount, total, paid, due, paymentState, version, items?, payments?`\|`due`\|`amount`)، `page`، `pageSize` (≤200) | `PagedList<OrderListItem>`: `id, no, customerId, customerName, site, status, statusKey, stage, stageKey, orderDate, dueDate, lateDays, doorCount, total, paid, due, paymentState, version` | فلاتر الحالة **متنافية** متل `statusKey` (`pending` ما بيشمل المتأخر)؛ `dueWithinDays` = نشط و`due_date` بين اليوم واليوم+N؛ `q` على الرقم/الموقع/اسم العميل (مطبّع، 04 R9)؛ الترتيب الثانوي `order_no`؛ مخزّن |
| `GET /api/v1/orders/counts` | `orders.view` | — | `{ all, pending, inProgress, completed, cancelled, overdue, stages: [n0..n5] }` — `stages` للطلبات النشطة بس | استعلام واحد بـ `count(*) FILTER (…)`؛ بدون فلاتر (متل الواجهة)؛ مخزّن |
| `GET /api/v1/orders/export` | `orders.export` | نفس فلاتر وفرز القائمة | `text/csv; charset=utf-8` مع BOM، `orders-YYYY-MM-DD.csv`: `id,customer,site,status,stage,created,due,doors,total,paid,remaining` (`status` = `statusKey`، `stage` = المفتاح، المبالغ بـ 3 منازل، الهروب متل `ordersCsv`) | stream، حد 50,000 سطر، مش مخزّن |
| `GET /api/v1/orders/{id}` | `orders.view` | — | `OrderResponse`: حقول القائمة + `notes`، `customerPhone`، `items: [{ id, lineNo, productId, productName, productNameEn, color, width, height, qty, unitPrice, lineTotal }]`، `payments: [{ id, amount, paidOn, method, note, createdAt }]`، `quote: { id, no } \| null`، `completedAt`، `cancelledAt` | `ETag`؛ compiled query |
| `POST /api/v1/orders` | `orders.create` | `{ customerId, site, dueDate, notes?, items: [{ productId, qty, unitPrice, color?, width?, height? }] }` | 201 + `Location` + `ETag` + `OrderResponse` | `ITransactionalCommand`؛ `pending`/0؛ نشاط `order` |
| `PUT /api/v1/orders/{id}` | `orders.edit` | نفس الجسم، وكل بند ممكن يحمل `id` | 200 + `ETag` | `If-Match`؛ R6–R8 |
| `DELETE /api/v1/orders/{id}` | `orders.delete` | — | 204 | `If-Match`؛ R15 |
| `PATCH /api/v1/orders/{id}/stage` | `orders.edit` | `{ stage }` | 200 + `ETag` + `OrderResponse` | `If-Match`؛ R9؛ نشاط `stage` |
| `POST /api/v1/orders/{id}/cancel` | `orders.edit` | — | 200 + `ETag` | `If-Match`؛ R10؛ نشاط `order` |
| `POST /api/v1/orders/{id}/reopen` | `orders.edit` | — | 200 + `ETag` | `If-Match`؛ R11؛ نشاط `order` |
| `POST /api/v1/orders/{id}/payments` | `accounting.create` | `{ amount, paidOn, method, note? }` | 201 + `ETag` (الطلب) + `OrderResponse` | `If-Match` الطلب؛ R12؛ نشاط `payment` («دفعة جديدة 120.000 د.ك على ORD-…») |
| `DELETE /api/v1/orders/{id}/payments/{paymentId}` | `accounting.create` | — | 200 + `ETag` + `OrderResponse` | `If-Match` الطلب؛ R13 |

**الإيراد والتحصيل الشهري** مش هون: بالجزء 09 (`GET /api/v1/insights/revenue/monthly`) بنفس تعريف `monthlyRevenue`:
- `sales` = Σ `total` للطلبات غير الملغاة حسب شهر `order_date`؛
- `collected` = Σ دفعات الطلبات غير الملغاة حسب شهر `paid_on`.

هالجزء بيوفّر الفهارس اللازمة بس.

### 5.1 الكاش والأحداث / Cache & events
| العملية | الوسوم اللي بتنمسح | SSE |
|---|---|---|
| أي كتابة على طلب (إنشاء، تعديل، مرحلة، إلغاء، إعادة فتح، دفعات) | `orders`، `orders:{id}`، `customers`، `customers:{customerId}` (والقديم إذا تغيّر العميل)، `reports`، `eta` | `orders` · `created`/`updated` |
| النشاط المكتوب معها | `activities` | `activities` · `created` |
| حذف طلب | نفس الوسوم + `quotes`، `quotes:{quoteId}` إذا جاي من عرض | `orders` · `deleted` (+ `quotes` · `updated`) |
| `IOrderStageService` من 08 | نفس وسوم الطلب (تلقائي حسب نوع الكيان) | `orders` · `updated` |

- خريطة `CacheTags` لـ `Order` (وأبنائه `OrderItem`/`OrderPayment` ← الجذر): `orders`، `orders:{id}`، `customers`، `customers:{customerId}`، `reports`، `eta`.
- **مفاتيح القائمة والعدّادات فيها `today`** (`rawaq:v1:sales:orders:list:{today}:{hash}`، `…:orders:counts:{today}`)، لأن `overdue` بيتغيّر بنص الليل بدون أي كتابة. القائمة 5 دقائق، العدّادات دقيقتين، التفاصيل 10 دقائق (`orders:{id}`).

## 6. البيانات الأولية
- **دائماً:** ما في.
- **للتطوير فقط:**
  - 28 طلب من مولّد ثابت (منفذ `seedOrders`، `rng(7)`)، تواريخ نسبية لليوم، مربوطة بعملاء 04 ومنتجات 03؛
  - بينهم طلبين متأخرين و7 بأول خط الإنتاج؛
  - الدفعات بمعرّفات وطريقة دفع؛
  - العدّاد `order` لكل سنة = أكبر رقم مستعمل.

## 7. سيناريوهات القبول
1. **S6.1** إنشاء طلب صحيح ← 201، `ORD-2026-00029` (بعد البذرة)، `pending`/0، `total`/`door_count` صح، `due = total`، نشاط `order`، حدث `orders/created`.
2. **S6.2** مسودة فاضية: بدون عميل، `site = "  "`، بدون بنود، و`qty = 1.5` ← 400 بخطأ عربي لكل حقل.
3. **S6.3** عميل غير نشط على طلب جديد ← 422 `Order.CustomerInactive`؛ تعديل طلب قديم لعميل صار غير نشط بدون تغيير العميل ← 200.
4. **S6.4** 20 إنشاء متوازي ← 20 رقم متتالي فريد. طلب بتاريخ 2027-01-01 (ساعة وهمية) ← `ORD-2027-00001`.
5. **S6.5** آلة المراحل:

   | من | الطلب | النتيجة |
   |---|---|---|
   | `pending`/0 | ←2 | `in-progress`/2 |
   | `in-progress`/4 | ←5 | `completed`/5 + `completed_at` |
   | `completed`/5 | ←0 | `pending`/0، `completed_at = NULL` |
   | `completed`/5 | ←3 | `in-progress`/3 |
   | `in-progress`/3 | ←0 | `in-progress`/0 (متل الواجهة) |
   | ملغي | أي مرحلة | 409 `Order.Cancelled` |
   | نفس المرحلة | | 200 بدون حدث |
6. **S6.6** إلغاء طلب `in-progress`/3 ← `cancelled`/3. إعادة الفتح ← `in-progress`/3. إعادة فتح ملغي بمرحلة 5 ← `completed`، وبمرحلة 0 ← `pending`. إعادة فتح غير ملغي ← 409 `Order.NotCancelled`. إلغاء ملغي ← 409.
7. **S6.7** دفعات على طلب `due = 100.000`:
   - `100.0004` ← مقبولة كـ 100.000 و`paymentState = paid`؛
   - `100.001` ← 422 `Order.PaymentExceedsDue` والتفصيل فيه 100.000؛
   - `0` ← 400؛ تاريخ بكرا ← 422؛ على ملغي ← 409.
8. **S6.8** حذف دفعة ← `paid` بيرجع، الـ ETag بيتغيّر، حدث `orders/updated`. حذف دفعة على طلب ملغي ← 200.
9. **S6.9** تعديل بينزّل `total` تحت `paid` ← 422 `Order.TotalBelowPaid`. تعديل بند بمعرّف غريب ← 422 `Order.ItemNotFound`. تعديل طلب ملغي ← 409.
10. **S6.10** تعديل لون بند بس ← الـ ETag بيتغيّر وفي حدث `orders/updated` (Touch على الجذر).
11. **S6.11** القائمة:
    - `status=overdue` بترجّع الطلبين المتأخرين بس، و`status=in-progress` ما بتشملهم؛
    - مجموع العدّادات المتنافية = `all`، و`stages` بتعدّ النشطين بس؛
    - `dueWithinDays=7&sort=due` مرتبة تصاعدياً؛
    - `pay=partial` صح؛
    - `q=الخليج` بيلاقي طلبات «شركة الخليج للمقاولات»؛
    - `sort=amount` تنازلي.
12. **S6.12** الساعة بتتقدّم يوم بدون كتابة ← `GET /orders/counts` بيرجّع `overdue` جديد (مفتاح فيه `today`).
13. **S6.13** `GET /orders/export` ← BOM، الترويسة، `overdue` بعمود الحالة، مبالغ بـ 3 منازل، علامات `"` مهروبة؛ بدون `orders.export` ← 403.
14. **S6.14** حذف طلب عليه دفعة ← 409 `Order.HasPayments`. حذف طلب محوّل من عرض بدون دفعات ← 204، والعرض `contacted` بدون `order_id`، وحدث `quotes/updated`.
15. **S6.15** عدّاد 04: حذف عميل عنده طلب ملغي بس ← 409 `Customer.InUse` مع `usage:[{source:'orders', n:1}]`. `GET /customers/{id}/stats` ← الملغي محسوب بـ `orders` ومستثنى من `total`/`paid`.
16. **S6.16** `IOrderStageService` من أمر تجريبي بمعاملة بيفشل بعد النقل ← المرحلة ما بتتغيّر وما في نشاط ولا حدث. على طلب ملغي ← `Order.Cancelled` بيرجع للمستدعي.
17. **S6.17** `PATCH /stage` بدون `If-Match` ← 428؛ بـ ETag قديم ← 412.
18. **S6.18** `GET /orders/{id}` مخزّن ← إضافة دفعة ← `GET` بيرجّع `paid` الجديد؛ و`GET /customers` بيرجّع إحصائيات محدّثة (وسم `customers`).
19. **S6.19** تحديث SQL مباشر لـ `status='pending', stage=3` ← بيفشل بقيد الاتساق؛ `paid > total` ← بيفشل.
20. **S6.20** حذف منتج (03) مستعمل ببند ← 409 `Product.InUse` مع `usage:[{source:'orders', n}]`؛ حذف لون مستعمل ببند ← 409 `Lookup.InUse`.
21. **S6.21** `EXPLAIN` لـ `status=overdue` على 100,000 طلب بيستعمل الفهرس الجزئي `(status, due_date)`.
22. **S6.22** التحويل (05، S5.13–S5.17) بينجح هون ضمن اختبارات هالجزء.
23. **S6.23** مستخدم معه `orders.edit` بدون `accounting.create` ← إضافة/حذف دفعة 403؛ `u-mariam` (محاسب) ← 201.

## 8. قرارات
**من المالك:** معرّفات للبنود والدفعات؛ المجاميع المخزّنة بيحافظ عليها المجمّع؛ آلة المراحل والإلغاء وإعادة الفتح وقواعد الدفعة متل الواجهة؛ `ORD-YYYY-NNNNN` بعدّاد سنوي؛ تصدير CSV؛ الإيراد الشهري بالجزء 09.

**أخدتها أنا (صحّحني):**
- **تواريخ الطلب:** `order_date` (تاريخ تجاري، من الخادم) منفصل عن `created_at` (لحظة)؛ الـ API بيرجّع `orderDate`، والواجهة بتربطه بـ `createdAt` القديم.
- **قيود قاعدة البيانات:**
  - `sort` (`newest`|`due`|`amount`)، `include` (`items`|`payments`|`items,payments`)، `page`، `pageSize` (≤200) | `PagedList<OrderListItem>`: `id, no, customerId, customerName, site, status, statusKey, stage, stageKey, orderDate, dueDate, lateDays, doorCount, total, paid, due, paymentState, version, items?, payments?` عمود محسوب؛
  - قيود CHECK لاتساق الحالة والمرحلة و`paid <= total`؛
  - `due_date >= order_date`.
- **القرب من الواجهة:**
  - الحالة بالـ API kebab (`in-progress`)؛ الواجهة (`in_progress`) بتحوّل بطبقة الربط (README §2.7). مفاتيح كائن العدّادات camelCase (`inProgress`).
  - الانتقال لمرحلة 0 من `in-progress` بيخلّي الحالة `in-progress` متل `withStage` بالظبط (غريب بس محفوظ). إذا بدك يرجع `pending`، بتتغيّر قاعدة وحدة.
  - العدّادات بدون فلاتر.
- **قيود أشد من الواجهة:**
  - ممنوع تعديل الطلب الملغي؛
  - ممنوع ينزل `total` تحت `paid`؛
  - البند الجديد لازم منتجه نشط ولونه من ألوانه؛
  - تاريخ الدفعة مش بالمستقبل؛
  - طريقة الدفع إلزامية.
- **الحذف:** ممنوع مع دفعات أو مراجع من 07/08 (`IUsageCounter<Order>`، آلية 00 الوحيدة). حذف طلب محوّل بيرجّع العرض `contacted`.
- **الصلاحيات (قرار المالك/القائد):** إضافة/حذف الدفعات بـ **`accounting.create`** (عملية مالية؛ دور المحاسب عنده)، والإلغاء وإعادة الفتح والمرحلة بـ `orders.edit`. الواجهة بتخفي زر الدفعة حسب `accounting.create`.
- **تقسيم البناء:** التحويل (05) وقيد `quotes.order_id` بينبنوا بآخر هالجزء.

## 9. خارج النطاق
الفواتير والإيصالات المطبوعة من الخادم (الطباعة بالمتصفح)، الخصومات والضرائب، الاسترداد كحركة سالبة (حذف الدفعة بيكفي)، تقسيم الطلب لدفعات تسليم، سجل تاريخ المراحل كجدول (النشاط والتدقيق بيكفّوا)، الإيراد الشهري (09).

**انحرافات/تفاصيل أثناء التنفيذ (المسلَّم، 2026-12-07):**
- **القفل:** `IOrderStageService` وكل أوامر الطلب بتاخد `IDbLocks` (`pg_advisory_xact_lock` بمفتاح `order:{id}`) بدل `SELECT … FOR UPDATE`، لأن طبقة التطبيق ما بتعرف SQL خام؛ النتيجة نفسها (تسلسل الكتابة) و`xmin` بيحمي بعدها. نقطة النهاية `PATCH /stage` بتستعمل نفس الخدمة بحمولة زيادة (`If-Match`)؛ الواجهة العامة للخدمة `MoveAsync(orderId, targetStage, ct)` زي ما هي.
- **أسماء الحقول بأخطاء 400:** مفاتيح `errors` بأسماء حقول الطلب (`customerId`، `site`، `dueDate`، `notes`، `items`، `items[0].qty`، `items[0].unitPrice`) مش `customer`/`sort` (`newest`|`due`|`amount`)، `include` (`items`|`payments`|`items,payments`)، `page`، `pageSize` (≤200) | `PagedList<OrderListItem>`: `id, no, customerId, customerName, site, status, statusKey, stage, stageKey, orderDate, dueDate, lateDays, doorCount, total, paid, due, paymentState, version, items?, payments?`/`qty` المجرّدة. الكمية بتنقرا كرقم (decimal) حتى `1.5` تطلع خطأ حقل عربي، مش جسم مشوّه.
- **عمود الرقم:** `order_no` (مطابق للمواصفة). الأعمدة المولّدة `sort` (`newest`|`due`|`amount`)، `include` (`items`|`payments`|`items,payments`)، `page`، `pageSize` (≤200) | `PagedList<OrderListItem>`: `id, no, customerId, customerName, site, status, statusKey, stage, stageKey, orderDate, dueDate, lateDays, doorCount, total, paid, due, paymentState, version, items?, payments?` و`line_total` بتتقرا من الدومين (`Order.Due`، `OrderItem.LineTotal`) وبتنكتب بالقاعدة `stored`.
- **رقم البند:** البند الموجود بيحتفظ بـ `line_no`، والجديد بياخد (أكبر رقم) + 1، بدون إعادة ترقيم، حتى ما يصطدم الفهرس الفريد `(order_id, line_no)` مع حذف أو تبديل بنفس الحفظ.
- **التعديل بيلمس الجذر دايماً** (`Touch`) فبيتغيّر الـ `ETag` حتى بدون تغيير بالقيم؛ الدفعات بتحدّث `paid` تراكمياً (بدون تحميل كل الدفعات)، وحذف الدفعة بيعيد حساب `paid` من الباقي.
- **الدفعة:** بعد التقريب (AwayFromZero) المبلغ ما بيتجاوز المتبقي أبداً (`100.0005` على متبقي 100 بتنحفظ 100.000)، والمبلغ اللي بيتقرّب لصفر (`0.0004`) 400.
- **الإلغاء** بيصفّر `completed_at` (خروج من `completed`)، وإعادة الفتح لمرحلة 5 بتضبطه من جديد.
- **`lateDays`** = اليوم − `due_date` للمتأخر فقط، و0 لغيره (مش سالب).
- **الكاش:** القائمة بدون كاش لما `q` مستعمل (متل 04 و05)؛ التفاصيل مفتاحها فيه اليوم كمان (لأن `statusKey` و`lateDays` بيتغيّروا بنص الليل)، وبوسوم `orders` و`orders:{id}` و`customers` (اسم العميل جوّاه). تغيير عميل الطلب بالتعديل بيبطّل وسم العميل القديم صراحة (`IAfterCommit`).
- **الحذف من عرض:** `Quote.ReleaseOrder` بيرجّع العرض `contacted` ويفضّي `order_id` بنفس الحفظ، والـ FK `quotes.order_id → sales.orders` (RESTRICT) بالـ migration `QuoteOrderLink`.
- **التصدير:** مبني بـ `CsvBuilder` بالذاكرة (حد 50,000 سطر) متل 04، مش stream فعلي.
- **بذرة التطوير:** مولّد `rng(7)` بنفس ترتيب السحوبات (12 مكتمل، 13 قيد التنفيذ بينهم متأخرين، 3 pending، بدون ملغي)؛ ترقيم `ORD-{سنة تاريخ الطلب}-{n}` والعدّاد لكل سنة = أكبر رقم مستعمل بها؛ تاريخ الدفعة ما بيتجاوز اليوم. `ResetOrdersAsync` بالاختبارات بيعيد البذرة، وأي اختبار قديم بيحذف منتج أو عميل صار يمسح الطلبات المبذورة أولاً.
- **الاختبارات:** البدائل المؤقتة (`FakeProductUsage`، `FakeCustomerUsage`، `FakeCustomerOrderStats`، وجدول `test.probe_customer_stats`) انشالت لصالح الأعداد الحقيقية. اختبارا الساعة (S6.4، S6.12) بيشغّلوا مضيفاً ثانياً بـ `FakeTimeProvider` وبنفس التوكن.
- **`include` على القائمة (إضافة بعد التسليم، لإلغاء N+1 بالواجهة):** `GET /orders?include=items,payments` (قائمة بفواصل؛ قيمة غير معروفة ⇒ 400 على الحقل `include`). كل صف بيرجّع `items` و/أو `payments` بنفس شكل `OrderResponse` (البنود بترتيب `lineNo` مع اسم المنتج، الدفعات بالأقدم أولاً)، و`null` بدون `include`. كل `include` بيكلّف استعلاماً واحداً إضافياً للصفحة كلها مفتاحه `order_id IN (ids الصفحة)` (بدون استعلام لكل صف)؛ مفتاح الكاش فيه `include` ووسم `products` مع `items`. اختبار: القائمة = الـ GET الفردي، وعدد الاستعلامات ثابت مع نمو الصفوف.
