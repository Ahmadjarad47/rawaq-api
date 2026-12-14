# الجزء 07: المخزون وسندات الصرف والمشتريات — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **مُسلَّم (2026-12-07)** (كانت: مسودة موافَق عليها مسبقاً من المالك).
> المرجع من الواجهة: `domain/stock/*`، `domain/vouchers/*`، `domain/purchasing/*`، `features/admin/{stock,vouchers,purchasing}/*`، `features/ai/snapshot.adapter.ts`، `data/mock/seed.ts` و`purchasing.seed.ts`.
> الاختبارات: `tests/Rawaq.Domain.UnitTests/Inventory`، `tests/Rawaq.IntegrationTests/Inventory` (سيناريوهات S7.* بأسماء `S7_n_…`). الأمثلة: `docs/http/07-inventory.http`.

## 1. الهدف
مصدر واحد موثوق لكميات المواد: أصناف المخزون مع **رصيد مخزَّن** (`qty`) يتغيّر فقط عن طريق **دفتر حركات** غير قابل للتعديل
(`stock_moves`)، وسندات صرف للإنتاج ترفض العجز، وأوامر شراء يحوّل استلامها إلى حركات إدخال، واقتراحات إعادة طلب مجمّعة حسب المورد.
كل عملية تلمس أكثر من سجل تتم بمعاملة واحدة مع أقفال صفوف مرتبة.
يعتمد على: 00 (الترقيم، المعاملات، `IDbLocks`، الكاش، outbox، `IUsageCounter<T>`)، 01 (المستخدم الحالي)، 02 (فئات المخزون كـ lookup)، 03 (قوائم المواد لاقتراحات الشراء، وعقد `IStockItemReader`)، 04 (`IActivityLog`)، 06 (الطلبات المرتبطة بالسند).

### 1.1 ما بيكمّله هالجزء للجزء 03 (بنفس الـ migration والبناء)
- **`IStockItemReader` الحقيقي:** `StockItemReader` (`IsAvailable=true`، استعلام SQL مُسقَط على `inventory.stock_items`) بيتسجّل **بدل** `UnavailableStockItemReader` تبع 03، فـ R13 بـ 03 (`Bom.UnknownStockItem`) وتكلفة المواد بالـ BOM بيشتغلوا.
- **FK مؤجّل:** migration هالجزء بيضيف `catalog.bom_lines.stock_item_id → inventory.stock_items(id) ON DELETE RESTRICT`.
- **بذرة بنود الـ BOM (تطوير):** بعد زرع الأصناف k1…k14 بيزرع بنود `catalog.bom_lines` من `seedBoms()` بالواجهة (`data/mock/bom.seed.ts`) على رؤوس الـ BOM اللي زرعها 03.
- **الكاش:** الـ ChangeMap تبع هالجزء بيربط `StockItem` (تغيير التكلفة وغيرها) بـ `boms` و`cost-profiles` و`eta` و`reports` كمان (تحت).
يعتمد عليه: 08 (لا شيء مباشر)، 09 (المخزون المنخفض، `eta-snapshot` بمفاتيح المواد).

## 2. الجداول (schema `inventory`)

### `stock_items`
| العمود | النوع | قيود |
|---|---|---|
| `id` | uuid (v7) | PK |
| `name` | text | NOT NULL، 1..120 |
| `category` | text | NOT NULL، كود lookup نوع `stock-category`؛ مع `category_kind text NOT NULL DEFAULT 'stock-category' CHECK (category_kind = 'stock-category')` وFK مركّب (`category_kind`,`category`) → `masterdata.lookups(kind, code)` RESTRICT (نمط العمود المثبّت، 02) |
| `unit` | text | NOT NULL، 1..20 (متر، لوح، قطعة…) |
| `qty` | numeric(14,3) | NOT NULL DEFAULT 0، `CHECK (qty >= 0)` — **رصيد مخزَّن**، يكتبه الـ aggregate فقط عند ترحيل حركة |
| `min_qty` | numeric(14,3) | NOT NULL، `CHECK (min_qty >= 0)` |
| `cost` | numeric(12,3) | NOT NULL، `CHECK (cost >= 0)` (د.ك للوحدة) |
| `active` | boolean | NOT NULL DEFAULT true |
| `supplier` | text NULL | ≤120، نص حر (لا يوجد كيان مورد بعد)، يُخزَّن بعد `btrim`، الفارغ يصبح NULL |
| `material_key` | text NULL | `CHECK (material_key IN ('profile_white','profile_grey','board_wpc','film_walnut','film_oak','film_black','hinges','lock','handle','glass','edge'))`؛ **فريد** حين لا يكون NULL (صنف واحد لكل مفتاح مادة في محرك ETA) |
| `created_at/by`، `updated_at/by`، `xmin` | | ختم + تزامن (00) |

### `stock_moves` (دفتر، إضافة فقط)
| العمود | النوع | قيود |
|---|---|---|
| `id` | uuid (v7) | PK |
| `item_id` | uuid | FK → `stock_items` ON DELETE RESTRICT |
| `kind` | text | `CHECK (kind IN ('in','out','adjust'))` |
| `qty` | numeric(14,3) | الكمية كما أدخلها المستخدم: لـ `in/out` كمية موجبة، لـ `adjust` **المستوى المطلق الجديد** |
| `delta` | numeric(14,3) | **التغيّر الفعلي الموقَّع** المطبَّق على الرصيد (`in` موجب، `out` سالب، `adjust` = الجديد − القديم) |
| `balance_after` | numeric(14,3) | `CHECK (balance_after >= 0)` — الرصيد بعد الحركة |
| `on_date` | date | تاريخ العمل الذي اختاره المستخدم |
| `at` | timestamptz | وقت الترحيل الفعلي (الخادم) — ترتيب الدفتر |
| `ref` | text NULL | ≤40 (PO-0014، ISS-0009، OPEN…) |
| `note` | text NULL | ≤200 |
| `source` | text | `CHECK (source IN ('manual','opening','voucher-issue','voucher-cancel','po-receive'))` |
| `source_id` | uuid NULL | السند/أمر الشراء المصدر |
| `created_by` | uuid NULL | المستخدم |
- **ثابت الدفتر:** لكل صنف `qty = Σ delta` و`balance_after` لآخر حركة = `qty`. لا يوجد UPDATE ولا DELETE على هذا الجدول (لا روابط لهما).

### `vouchers` + `voucher_lines`
| `vouchers` | النوع | قيود |
|---|---|---|
| `id` | uuid | PK |
| `no` | text | UNIQUE، `ISS-NNNN` من `numbering.counters(scope='voucher', year=0)` |
| `order_id` | uuid NULL | FK → `sales.orders` ON DELETE RESTRICT |
| `voucher_date` | date | NOT NULL |
| `status` | text | `CHECK (status IN ('draft','issued','cancelled'))` |
| `note` | text NULL | ≤200 |
| `issued_by` | text NULL | نص حر (افتراضياً اسم المستخدم الحالي) |
| `issued_at`، `cancelled_at` | timestamptz NULL | `CHECK (status <> 'issued' OR issued_at IS NOT NULL)`، `CHECK (status <> 'cancelled' OR cancelled_at IS NOT NULL)` (السند الملغى بعد الصرف يحتفظ بـ `issued_at`) |
| ختم + `xmin` | | |

`voucher_lines(voucher_id FK ON DELETE CASCADE, item_id FK → stock_items RESTRICT, qty numeric(14,3) CHECK (qty > 0), line_no smallint)` — PK `(voucher_id, item_id)`: الأسطر **مطبَّعة** (دمج المكرر كما في `normalizeLines`).

### `purchase_orders` + `po_lines`
| `purchase_orders` | النوع | قيود |
|---|---|---|
| `id` | uuid | PK |
| `no` | text | UNIQUE، `PO-NNNN` من `numbering.counters(scope='purchase-order', year=0)` |
| `supplier` | text | NOT NULL DEFAULT `''` (مسموح فارغ في المسودة فقط)، ≤120 |
| `po_date`، `expected_date` | date | `CHECK (expected_date >= po_date)` |
| `status` | text | `CHECK (status IN ('draft','sent','received','cancelled'))` |
| `notes` | text NULL | ≤500 |
| `total` | numeric(12,3) | مجموع `qty × unit_cost`، يحسبه الـ aggregate |
| `sent_at`، `received_at`، `cancelled_at` | timestamptz NULL | |
| ختم + `xmin` | | |

`po_lines(po_id FK CASCADE, item_id FK RESTRICT, qty numeric(14,3) CHECK (qty > 0), unit_cost numeric(12,3) CHECK (unit_cost >= 0), line_no smallint)` — PK `(po_id, item_id)`.

### الفهارس
| الفهرس | لماذا |
|---|---|
| `ix_stock_items_low` على `(qty, min_qty)` **partial** `WHERE active AND qty <= min_qty` | استعلام المخزون المنخفض (القائمة، اللوحة، اقتراحات الشراء) يقرأ الصفوف المنخفضة فقط؛ الشرط داخل الفهرس يجعله صغيراً جداً |
| `ix_stock_items_category` على `(category_kind, category)` | فلتر الفئة + عدّاد استخدام الـ lookup وفحص RESTRICT قبل حذفه (02) |
| `ux_stock_items_material_key` UNIQUE على `(material_key)` `WHERE material_key IS NOT NULL` | خريطة ETA (09) + منع صنفين لنفس المادة |
| `ix_stock_items_supplier` على `(lower(supplier))` `WHERE supplier IS NOT NULL` | تجميع الاقتراحات حسب المورد وفلتر `?supplier=` وقائمة الموردين المميزة |
| `ix_stock_moves_item_at` على `(item_id, at DESC, id DESC)` | سجل حركات صنف (نافذة السجل) بترقيم keyset |
| `brin_stock_moves_at` BRIN على `(at)` | تقارير/فلاتر بنطاق زمني على دفتر يكبر للأبد؛ BRIN صغير جداً لعمود يزيد مع الإدراج |
| `ix_stock_moves_source` على `(source_id)` `WHERE source_id IS NOT NULL` | إيجاد حركات سند/أمر شراء (الإلغاء، صفحة التفاصيل) |
| `ux_vouchers_no`، `ux_purchase_orders_no` | الأرقام البشرية فريدة |
| `ix_vouchers_status_date` على `(status, voucher_date DESC)` | قائمة السندات بتبويب الحالة |
| `ix_vouchers_order` على `(order_id)` `WHERE order_id IS NOT NULL` | سندات طلب معيّن + فحص RESTRICT عند حذف الطلب |
| `ix_voucher_lines_item` على `(item_id)` | فحص "الصنف مستخدم" قبل الحذف |
| `ix_purchase_orders_open` على `(status)` partial `WHERE status IN ('draft','sent')` | الكمية "قيد الطلب" في الاقتراحات + قيمة الأوامر المفتوحة |
| `ix_po_lines_item` على `(item_id)` | تجميع الكمية قيد الطلب لكل صنف + فحص الاستخدام |

### الكاش والأحداث
| الكيان | الوسوم المُبطَلة بعد الـ commit (`CacheTags`) | موضوع SSE (outbox) |
|---|---|---|
| `StockItem` | `stock`، `stock:{id}`، `boms`، `cost-profiles`، `eta`، `reports` (تكلفة المادة بتدخل تكلفة الـ BOM بـ 03) | `stock` |
| `StockMove` | `stock-moves`، `stock-moves:{itemId}` | `stock-moves` |
| `Voucher` | `vouchers`، `vouchers:{id}` | `vouchers` |
| `PurchaseOrder` | `purchase-orders`، `purchase-orders:{id}` | `purchase-orders` |
- كل الاستعلامات `ICachedQuery`: قائمة الأصناف/ملخصها (`stock`، 5 د)، صنف (`stock:{id}`)، حركات صنف (`stock-moves:{itemId}`)، قوائم السندات والأوامر وعناصرها، والاقتراحات (`stock` + `purchase-orders`؛ ومع `includeBom` أيضاً `orders` و`master-data`؛ TTL دقيقة).
- ترحيل سند يغيّر عدة أصناف ⇒ حدث `stock` لكل صنف + حدث `stock-moves` لكل حركة + حدث `vouchers` واحد، كلها بنفس المعاملة (outbox).

## 3. الصلاحيات
| المفتاح | يسمح بـ |
|---|---|
| `stock.view` | قراءة الأصناف والحركات والمنخفض والملخص |
| `stock.create` | إنشاء صنف (مع رصيد افتتاحي) |
| `stock.edit` | تعديل بيانات الصنف، **ترحيل حركة يدوية** (in/out/adjust) |
| `stock.delete` | حذف صنف غير مستخدم |
| `stock.export` | تصدير CSV للأصناف |
| `vouchers.view` / `create` / `edit` / `delete` | قراءة / إنشاء مسودة / تعديل مسودة و**صرفها** وإلغاء مسودة / حذف مسودة |
| `vouchers.approve` | **إلغاء سند مصروف** (يعيد الكميات للمخزون) |
| `purchasing.view` / `create` / `edit` / `delete` | قراءة والاقتراحات / إنشاء (ومنها تطبيق الاقتراحات) / تعديل مسودة و**الاستلام** والإلغاء / حذف مسودة أو ملغى |
| `purchasing.approve` | **إرسال** أمر الشراء للمورد |

## 4. قواعد العمل
| # | القاعدة | الخطأ (HTTP) |
|---|---|---|
| R1 | `qty` لا يُعدَّل إلا بحركة؛ PUT للصنف لا يقبل `qty`. الإنشاء مع `openingQty > 0` يرحّل حركة `adjust` بمصدر `opening` و`ref='OPEN'` | `StockItem.QtyNotEditable` (400) |
| R2 | حركة `in`/`out`: `qty > 0`؛ `adjust`: `qty >= 0` (المستوى الجديد)؛ `on_date` مطلوب ولا يتجاوز اليوم + 1 | `StockMove.InvalidQty` (400) |
| R3 | `adjust` يُخزَّن كـ `delta = new − current` (يمكن أن يكون 0 = جرد مؤكَّد) | — |
| R4 | **حركة `out` يدوية فوق الرصيد تُقصّ عند الصفر** (سلوك الواجهة `Math.max(0, …)`): `delta = −current`، `balance_after = 0`، وتبقى `qty` المطلوبة في السجل، والرد فيه `clamped: true` | — (نجاح) |
| R5 | الحركات اليدوية والسندات تقبل الأصناف **الفعّالة** فقط | `StockItem.Inactive` (422) |
| R6 | كل أمر يغيّر أرصدة يقفل صفوف الأصناف بـ `SELECT … FOR UPDATE` **بترتيب `id` تصاعدي** (منع الجمود deadlock) قبل القراءة والحساب | — |
| R7 | حذف صنف مستخدم ممنوع — يُعطَّل بدلاً من ذلك. الفحص بالآلية الوحيدة (00) `IUsageCounter<StockItem>` بعدّادات: `stock-moves` (`ix_stock_moves_item_at`)، `voucher-lines` (`ix_voucher_lines_item`)، `po-lines` (`ix_po_lines_item`)، `bom-lines` (فهرس 03 `bom_lines(stock_item_id)`)؛ الرد `usage[{source,n}]`، والـ FK RESTRICT تحمي من السباق | `StockItem.InUse` (409) |
| R8 | `material_key` فريد بين الأصناف | `StockItem.MaterialKeyTaken` (409) |
| R9 | أسطر السند: ≥1 سطر، `qty > 0`، المكرر يُدمَج (`normalizeLines`) | `Voucher.NoLines` (400) |
| R10 | الطلب المرتبط بالسند (إن وُجد) يجب أن يكون فعّالاً (`pending`/`in-progress`) عند الإنشاء أو تغييره | `Voucher.OrderNotActive` (422) |
| R11 | التعديل والحذف للمسودة فقط | `Voucher.NotDraft` (409) |
| R12 | **الصرف** (draft→issued): يحسب العجز لكل سطر مقابل الرصيد المقفول؛ أي عجز ⇒ رفض كامل بدون أي حركة، مع `extensions.shortages: [{itemId, itemName, need, have, short}]`. بلا عجز ⇒ حركة `out` لكل سطر (`ref = no`، `note = orderNo`، مصدر `voucher-issue`)، `status=issued`، `issued_at`، `issued_by` | `Voucher.Shortage` (422) |
| R13 | **الإلغاء**: مسودة ⇒ `cancelled` بلا حركات (`vouchers.edit`). مصروف ⇒ حركات `in` معاكسة بنفس الكميات (مصدر `voucher-cancel`، `note='cancel'`) ثم `cancelled` (`vouchers.approve`). ملغى ⇒ خطأ | `Voucher.AlreadyCancelled` (409) |
| R14 | انتقالات أمر الشراء المسموحة فقط: `draft→sent`، `draft→cancelled`، `sent→received`، `sent→cancelled` | `PurchaseOrder.InvalidTransition` (409) |
| R15 | الإرسال يتطلب مورداً غير فارغ و≥1 سطر | `PurchaseOrder.SupplierRequired` / `PurchaseOrder.NoLines` (422) |
| R16 | التعديل للمسودة فقط؛ الحذف للمسودة أو الملغى فقط | `PurchaseOrder.NotEditable` / `PurchaseOrder.NotDeletable` (409) |
| R17 | **الاستلام** (sent→received): يقفل الأصناف (R6)، حركة `in` لكل سطر (`ref = no`، مصدر `po-receive`)، `received_at`. **تكلفة الصنف (من الجزء 23، R10 هناك):** إذا إعداد `cost_from_receipt` مفعّل (الافتراضي `true`، `PUT /settings/margin`)، كل سطر `unit_cost` تبعه أكبر من 0 ومختلف عن `cost` الصنف بيصير هو `cost` الصنف (آخر سعر شراء، مش متوسط مرجّح)، حتى لو الصنف معطّل، وبينكتب سطر `inventory.cost_changes` (القديم والجديد، مصدر `po-receive`، id ورقم الأمر، المستخدم) بنفس المعاملة؛ سطر سعره 0 أو بنفس التكلفة ما بيلمسها. بعد الحفظ، تنبيه هامش الربح (23 R11) لكل صنف تغيّرت تكلفته، والرد فيه `costChanged: true`. مع الإعداد مطفي: التكلفة ما بتتغيّر ولا في سطر تاريخ | — |
| R18 | اقتراح إعادة الطلب لكل صنف فعّال `qty <= min_qty`: `need = max(2·min − qty, 0)`؛ مع `includeBom=true` يُدمج عجز BOM للطلبات الفعّالة (`Σ qty × qtyPerDoor × (1+waste%)` − الرصيد) بأخذ **الأكبر** لكل صنف (`mergeShortages`)؛ ثم يُطرح "قيد الطلب" (أسطر الأوامر `draft`+`sent`)، ويُقرَّب لأعلى (`ceil`)، ويُتجاهل ≤0، ويُجمَّع حسب `btrim(supplier)` (بدون مورد ⇒ `''`)، `unit_cost = cost` الحالي | — |
| R19 | تطبيق الاقتراحات يعيد الحساب على الخادم (لا يثق بالعميل) وينشئ مسودة لكل مورد بأرقام متتالية، `expected_date = اليوم + 7` | `PurchaseOrder.NothingToSuggest` (422) |
| R20 | كل الأوامر التي تلمس أكثر من aggregate (`PostStockMove`، `CreateStockItem` مع رصيد، `IssueVoucher`، `CancelVoucher`، `ReceivePurchaseOrder`، `ApplyReorderSuggestions`، `CreateVoucher` مع `issueNow`) تنفّذ `ITransactionalCommand` | — |
| R21 | الصرف، إلغاء مصروف، إرسال/استلام/إلغاء أمر شراء: سطر نشاط عبر `IActivityLog` (kind `stock`) بنفس المعاملة | — |

**عدّادات الاستعمال اللي بيسجّلها هالجزء (آلية 00):** `IUsageCounter<StockItem>` (الأربعة بـ R7)؛ `IUsageCounter<Order>` مصدر `vouchers` (`ix_vouchers_order`) لـ R15 بالجزء 06؛
`IUsageCounter<LookupRef>` لـ `stock-category` (`ix_stock_items_category`) لـ R6 بالجزء 02.

## 5. الروابط
| الرابط | الصلاحية | الطلب | الرد | ملاحظات |
|---|---|---|---|---|
| `GET /api/v1/stock` | `stock.view` | `?q&category&level=ok\|low\|out&active&supplier&sort=name\|qty\|value&page&pageSize` | `PagedList<StockItemResponse>` | كل عنصر فيه `level` و`value` و`version` |
| `GET /api/v1/stock/summary` | `stock.view` | — | `{ count, value, low, out }` | `value = Σ qty·cost` بـ SQL |
| `GET /api/v1/stock/low` | `stock.view` | `?limit=50` | `[StockItemResponse]` | الفهرس الجزئي؛ ترتيب `qty/min_qty` |
| `GET /api/v1/stock/suppliers` | `stock.view` | — | `[string]` | `suppliersOf` مميز ومرتب |
| `GET /api/v1/stock/{id}` | `stock.view` | — | `StockItemResponse` + `ETag` | |
| `POST /api/v1/stock` | `stock.create` | `{ name, category, unit, minQty, cost, supplier?, materialKey?, active, openingQty? }` | 201 + `Location` + `ETag` | R1 |
| `PUT /api/v1/stock/{id}` | `stock.edit` | نفس الحقول بدون `qty`/`openingQty` | 200 + `ETag` | `If-Match` |
| `DELETE /api/v1/stock/{id}` | `stock.delete` | — | 204 | `If-Match`، R7 |
| `GET /api/v1/stock/export` | `stock.export` | فلاتر القائمة | `text/csv` (UTF-8 BOM) | |
| `GET /api/v1/stock-moves` | `stock.view` | `?itemId&ref&source&from&to&after&limit≤200` | `CursorPage<StockMoveResponse>` (00): `{ items, nextCursor, hasMore }` | **keyset** على `(at DESC, id DESC)`، `after` = مؤشر 00 |
| `POST /api/v1/stock-moves` | `stock.edit` | `{ itemId, kind, qty, date, ref?, note? }` | 201 `{ move, item: { id, qty, level, version }, clamped }` | بدون If-Match (قفل صف R6) |
| `GET /api/v1/vouchers` | `vouchers.view` | `?status&orderId&q&from&to&page` | `PagedList<VoucherListItem>` (`no`, `orderNo`, `lineCount`, `qty`, `value`) | `value = Σ qty·cost` الحالي |
| `GET /api/v1/vouchers/{id}` | `vouchers.view` | — | `VoucherResponse` (أسطر مع اسم/وحدة/تكلفة الصنف) + `ETag` | يغذّي ورقة الطباعة |
| `POST /api/v1/vouchers` | `vouchers.create` | `{ orderId?, date, note?, lines:[{itemId, qty}], issueNow?, issuedBy? }` | 201 | `issueNow` = حفظ وصرف ذرّي (يحتاج `vouchers.edit` أيضاً)؛ عجز ⇒ لا شيء يُحفظ |
| `PUT /api/v1/vouchers/{id}` | `vouchers.edit` | نفس الحقول | 200 | `If-Match`، R11 |
| `POST /api/v1/vouchers/{id}/issue` | `vouchers.edit` | `{ issuedBy? }` | 200 `VoucherResponse` | `If-Match`، R12 |
| `POST /api/v1/vouchers/{id}/cancel` | `vouchers.edit` (مسودة) / `vouchers.approve` (مصروف) | — | 200 | `If-Match`، R13 — فحص الصلاحية الثانية داخل المعالج |
| `DELETE /api/v1/vouchers/{id}` | `vouchers.delete` | — | 204 | `If-Match`، مسودة فقط |
| `GET /api/v1/purchase-orders` | `purchasing.view` | `?status&supplier&q&page` | `PagedList<PoListItem>` (`no`, `supplier`, `total`, `lineCount`…) | |
| `GET /api/v1/purchase-orders/summary` | `purchasing.view` | — | `{ openCount, openValue, byStatus }` | |
| `GET /api/v1/purchase-orders/{id}` | `purchasing.view` | — | `PoResponse` + `ETag` | |
| `POST /api/v1/purchase-orders` | `purchasing.create` | `{ supplier, date, expectedDate, notes?, lines:[{itemId, qty, unitCost}] }` | 201 | يبدأ `draft` |
| `PUT /api/v1/purchase-orders/{id}` | `purchasing.edit` | نفسه | 200 | `If-Match`، R16 |
| `POST /api/v1/purchase-orders/{id}/send` | `purchasing.approve` | — | 200 | `If-Match`، R14–R15 |
| `POST /api/v1/purchase-orders/{id}/receive` | `purchasing.edit` | — | 200 (`PoResponse` + `costChanged` من 23) | `If-Match`، R17 |
| `POST /api/v1/purchase-orders/{id}/cancel` | `purchasing.edit` | — | 200 | `If-Match`، R14 |
| `DELETE /api/v1/purchase-orders/{id}` | `purchasing.delete` | — | 204 | `If-Match`، R16 |
| `GET /api/v1/purchase-orders/suggestions` | `purchasing.view` | `?includeBom=false` | `[{ supplier, lines:[{itemId, itemName, unit, qty, unitCost, reason: low\|bom}], total }]` | R18، مرتبة بالمورد |
| `POST /api/v1/purchase-orders/suggestions/apply` | `purchasing.create` | `{ includeBom }` | 201 `[PoResponse]` | R19 |

**استعلام الاقتراحات (SQL واحد):** `low` (الفهرس الجزئي) ∪ `bom` (طلبات فعّالة × `catalog.bom_lines`) → `GREATEST` لكل صنف → طرح `on_order` (`SUM(po_lines.qty)` على `ix_purchase_orders_open`) → `GROUP BY lower(btrim(supplier))`.

## 6. البيانات الأولية
- **دائماً:** عدّادات الترقيم `voucher` و`purchase-order` (تُنشأ عند أول استخدام). لا أصناف.
- **للتطوير فقط:** الأصناف `k1..k14` من `seedStock()` بنفس الأسماء والكميات والحدود والتكاليف والموردين، و`material_key` حسب `STOCK_TO_MATERIAL`:
  k1 `profile_white`، k2 `profile_grey`، k3 `board_wpc`، k4 `film_walnut`، k5 `film_oak`، k6 `film_black`، k7 `hinges`، k8 `lock`، k9 `handle`، k10 `glass`، k14 `edge` (k11–k13 بلا مفتاح).
  حركات `seedMoves()` + حركة `opening` لكل صنف بتاريخ أقدم تجعل `Σ delta = qty` (يحافظ على ثابت الدفتر).
  السندات ISS-0007/0008 (`issued`) وISS-0009 (`draft`) مربوطة بطلبات 06 حسب `order_no`؛ أوامر الشراء PO-0001..0003؛ العدّادات: voucher=9، purchase-order=3.
  **بنود الـ BOM** (`catalog.bom_lines`) من `seedBoms()` بالواجهة على رؤوس 03، مع ربط `itemId` (k1…k14) بمعرّفات الأصناف المزروعة (§1.1).

## 7. سيناريوهات القبول
- **S7.1** إنشاء صنف مع `openingQty=100` ⇒ `qty=100` وحركة `adjust` واحدة `delta=100`, `source=opening`.
- **S7.2** حركة `in 50` ثم `out 30` ⇒ `qty=120`، `balance_after` صحيح لكل حركة، و`GET /stock-moves?itemId` يعيدهما بالأحدث أولاً.
- **S7.3** `adjust` إلى 80 على رصيد 120 ⇒ `delta=-40`، `qty` المخزّنة 80 (المطلق).
- **S7.4** `out 500` على رصيد 120 ⇒ 201 مع `clamped=true`، `delta=-120`، `qty=0`.
- **S7.5** PUT صنف بـ `qty` ⇒ 400 `StockItem.QtyNotEditable`؛ PUT بدون If-Match ⇒ 428؛ بـ ETag قديم ⇒ 412.
- **S7.6** حذف صنف له حركات ⇒ 409 `StockItem.InUse`.
- **S7.7** صنفان بنفس `material_key` ⇒ 409.
- **S7.8** المخزون المنخفض يعيد k2، k4، k6، k9 فقط من البذرة (والمعطّل لا يظهر).
- **S7.9** صرف سند بلا عجز ⇒ `issued`، حركة `out` لكل سطر بـ `ref=ISS-…`، الأرصدة نقصت، سطر نشاط، وأحداث SSE `vouchers` و`stock` و`stock-moves`.
- **S7.10** صرف سند فيه سطر يتجاوز الرصيد ⇒ 422 `Voucher.Shortage` مع `shortages`، ولا أي حركة ولا تغيّر حالة.
- **S7.11** صرف متزامن لسندين على نفس الصنف يكفي رصيده لواحد فقط ⇒ واحد ينجح والآخر 422 (الأقفال)، والرصيد لا يصير سالباً.
- **S7.12** صرف متزامن لسندين يلمسان (A,B) و(B,A) ⇒ لا جمود (ترتيب الأقفال).
- **S7.13** إلغاء سند مصروف بـ `vouchers.edit` فقط ⇒ 403؛ بـ `vouchers.approve` ⇒ حركات `in` معاكسة والرصيد عاد.
- **S7.14** إلغاء سند ملغى ⇒ 409؛ تعديل/حذف سند مصروف ⇒ 409.
- **S7.15** `POST /vouchers` مع `issueNow=true` وعجز ⇒ 422 ولا سند محفوظ ولا رقم مستهلك ظاهر.
- **S7.16** أرقام ISS و PO متتالية بلا تكرار تحت 20 طلب متزامن.
- **S7.17** أمر شراء: `draft→received` مباشرة ⇒ 409؛ إرسال بمورد فارغ ⇒ 422؛ `sent→received` ⇒ حركات `in` وارتفاع الأرصدة.
- **S7.17b** (من الجزء 23) استلام أمر سعر سطره غير تكلفة الصنف مع `costFromReceipt=true` ⇒ `cost` الصنف صار سعر السطر وسطر `cost_changes` بمصدر `po-receive` ورقم الأمر و`costChanged:true`؛ مع `false` ⇒ التكلفة ما تغيّرت ولا في سطر (R17). الاختباران بأسماء الجزء 23: `S23_3_…` و`S23_4_…` (`tests/Rawaq.IntegrationTests/MarginWatch/CostChangeTests.cs`).
- **S7.18** حذف أمر `sent` ⇒ 409؛ حذف `cancelled` ⇒ 204.
- **S7.19** الاقتراحات على البذرة: k9 حاجته `max(300−55,0)=245` ناقص 250 قيد الطلب (PO-0002) ⇒ لا يظهر؛ k4 `300−0=300` ناقص 300 (PO-0003) ⇒ لا يظهر؛ k6 `240−95=145` ناقص 145 (PO-0003) ⇒ لا يظهر؛ k2 `1000−420=580` ⇒ **الاقتراح الوحيد**، تحت "الخليج للبلاستيك".
- **S7.20** تطبيق الاقتراحات ⇒ مسودة لكل مورد؛ تطبيق ثانٍ فوراً ⇒ 422 `NothingToSuggest` (الكميات صارت قيد الطلب).
- **S7.21** ثابت الدفتر: بعد سيناريوهات عشوائية `qty = Σ delta` لكل صنف.
- **S7.22** GET قائمة مخزّنة بالكاش ← ترحيل حركة ← GET يعيد الرصيد الجديد (إبطال `stock` بعد الـ commit)، و`eta-snapshot` (09) يتغيّر.
- **S7.23** (تكامل 03) بعد البذرة: `GET /boms/{p}` فيه `costAvailable:true` وأسماء المواد؛ `PUT /boms/{p}` بمادة غير موجودة ⇒ 422 `Bom.UnknownStockItem`؛ حذف صنف مستعمل ببند BOM ⇒ 409 `StockItem.InUse` مع `{source:'bom-lines'}`؛ تعديل `cost` صنف ⇒ `GET /boms/{p}` المخزّن يعيد التكلفة الجديدة (إبطال `boms`).

## 8. قرارات
**قرّرها المالك:** رصيد مخزّن + دفتر بـ `delta` موقَّع و`balance_after`؛ `adjust` يُخزَّن كـ delta؛ لا كيان مورد (نص حر مفهرس)؛ `issuedBy` نص حر؛ الصرف يرفض العجز؛ إلغاء المصروف بحركات معاكسة؛ FusionCache بالوسوم.

**أخذتها أنا (صحّحني):**
- **القصّ عند الصفر للحركة اليدوية** (R4) اتباعاً للواجهة، مع تسجيل `delta` الفعلي و`clamped` في الرد؛ أما السندات فترفض (R12). البديل الأصرم (رفض `out` فوق الرصيد) سطر واحد في الـ domain.
- `qty` بدقة `numeric(14,3)` (كميات كسرية: متر، م²) منفصلة عن نوع المال.
- تمييز `on_date` (تاريخ العمل) عن `at` (وقت الترحيل)؛ الدفتر والـ keyset يرتّبان على `at`.
- `issueNow` في إنشاء السند لدعم "حفظ وصرف" ذرّياً.
- صلاحيات: الصرف `vouchers.edit` (دور المصنع يصرف اليوم)، إلغاء المصروف `vouchers.approve`؛ إرسال أمر الشراء `purchasing.approve`، الاستلام `purchasing.edit`.
- الاستلام كامل فقط. (كان: «ولا يغيّر تكلفة الصنف» — من الجزء 23 بيغيّرها لسعر السطر إذا `cost_from_receipt` مفعّل، شوف R17 و§10.)
- الصنف المعطَّل لا يقبل حركات يدوية ولا أسطر سندات جديدة، لكن السندات المصروفة قبله تبقى قابلة للإلغاء.
- `material_key` بـ CHECK على المفاتيح الـ11 الحالية لمحرك ETA (إضافة مفتاح = migration).
- الروابط تحت `/api/v1/stock` (الموضوع `stock`) بدل `stock-items`.

## 9. خارج النطاق
كيان الموردين وكشوفهم، الاستلام الجزئي، متوسط التكلفة المرجّح، مواقع/مستودعات متعددة، الجرد الدوري كمستند، الباركود، مفاتيح idempotency للحركات.

## 10. انحرافات/تفاصيل أثناء التنفيذ (المسلَّم، 2026-12-07)
- **الأقفال:** `IStockLocks` (Application) = `SELECT 1 FROM inventory.stock_items WHERE id = ANY(@ids) ORDER BY id FOR UPDATE` داخل المعاملة؛ الـ `ORDER BY` قبل قفل الصفوف فكل المعاملات بتقفل بنفس الترتيب (لا جمود) وبعدها بيتحمّل الصنف عادياً (فبيقرأ آخر رصيد ملتزَم والـ `xmin` سليم). كل أمر على سند أو أمر شراء كمان بياخد قفل استشاري `voucher:{id}`/`purchase-order:{id}` **قبل** صفوف المخزون (والترقيم قبلهم بإنشاء السند)، وتطبيق الاقتراحات بقفل `purchase-orders:suggestions`. تعديل/حذف صنف بيقفل صفّه كمان (فما بيتسابق مع حركة).
- **حدود الأرقام:** `qty`/`min_qty` حتى `9,999,999.999` (أضيق من `numeric(14,3)`) والتكلفة حتى `999,999.999`، وإجمالي أمر الشراء حتى `999,999,999.999` (`PurchaseOrder.TotalTooLarge`)؛ رصيد ينتج أكبر من الحد ← 422 `StockMove.BalanceTooLarge`. كل الأرقام بحد أقصى 3 خانات عشرية (400 غير ذلك). تقريب القيمة/الأسطر **نصف بعيداً عن الصفر** (مثل `round` بـ PostgreSQL).
- **أكواد الأخطاء:** حقول الطلب (اسم، فئة، كمية السطر، تاريخ…) بيرجّع `400` بكود `Validation` وقاموس `errors` بأسماء الحقول (مثل `lines[0].qty`، `expectedDate`)؛ أكواد الـ domain (`StockMove.InvalidQty`، `StockMove.InvalidDate`، `Voucher.LineInvalid`، `PurchaseOrder.DateInvalid`…) بتظهر لما يكون الفحص بالـ aggregate لحاله (مثلاً كمية `adjust` سالبة بحركة، أو `date` بعد الغد). أكواد زيادة عن المواصفة: `StockItem.UnknownCategory`/`InactiveCategory` (422)، `StockItem.CategoryInvalid`/`NameInvalid`/`UnitInvalid`/`SupplierInvalid`/`QtyInvalid`/`CostInvalid`/`MaterialKeyInvalid` (400)، `StockMove.InvalidKind`/`InvalidText`/`BalanceTooLarge`، `Voucher.ItemNotFound`/`OrderNotFound`/`LineInvalid`/`TooManyLines`/`NoteInvalid`/`DateInvalid`، `PurchaseOrder.ItemNotFound`/`DuplicateItem`/`LineInvalid`/`TooManyLines`/`DateInvalid`/`NotesInvalid`/`SupplierInvalid`/`TotalTooLarge`. `Voucher.Shortage` بيحمل `shortages[{itemId,itemName,need,have,short}]`.
- **أسطر السند:** سطر بدون صنف أو بكمية ≤ 0 ← 400 (الواجهة كانت تُسقطه بصمت في `normalizeLines`)؛ المكرر يُدمج ويحتفظ بموضع أول ظهور. أسطر أمر الشراء: الصنف المكرر ← 400 `PurchaseOrder.DuplicateItem` (المفتاح الأساسي `(po_id,item_id)`)، ويجوز أمر شراء لصنف معطّل. الصنف المعطّل الموجود أصلاً على سند مسودة بيضل بالتعديل (R5 للأسطر الجديدة فقط)، لكن الصرف يرفضه (`StockItem.Inactive`).
- **تاريخ حركات السند/الاستلام:** حركات الصرف والإلغاء والاستلام بتاريخ **اليوم** (الكويت) مش بتاريخ السند أو الأمر (مثل الواجهة)؛ وملاحظة حركة الصرف = رقم الطلب (الواجهة كانت تخزّن id الطلب). `issuedBy` الافتراضي = اسم المستخدم.
- **`GET /stock`:** الحقل `minQty` (الواجهة `min`) و`level`/`value`/`version`؛ `q` بيطابق الاسم (مطبَّع عربياً بعمود مولَّد `name_search` + فهرس trigram) **والمورد** كمان (مثل الواجهة)؛ فلتر `level=low` بيعني فوق الصفر وحتى الحد الأدنى (`out` منفصل)، أما `GET /stock/low` فيعيد المنخفض **بما فيه النافد** (S7.8: k4 فيها) والملخص `low` بدون النافد. `suppliers` مرتبة بترتيب قاعدة البيانات. التصدير: أعمدة `name,category,unit,qty,min,level,cost,value,supplier,active`.
- **`GET /stock-moves`:** `from`/`to` أيام الكويت على وقت الترحيل (`at`، فهرس BRIN)؛ الرد فيه `itemName`/`unit` (قراءة ثانية بأسماء الصفحة)؛ مخزّن 60 ث بـ `stock-moves` و`stock-moves:{itemId}`. `POST /stock-moves` بيرجّع 201 مع `Location` = `/api/v1/stock-moves?itemId=…`.
- **الاقتراحات:** `reason` = `bom` فقط لما عجز الـ BOM **أكبر** من حاجة النقص (التعادل ← `low`)؛ جزء الـ BOM بيشمل الأصناف المعطّلة (مثل الواجهة) وجزء النقص الفعّالة فقط؛ الأسطر داخل المورد بالاسم والموردين بالترتيب الحرفي (الفارغ أولاً). تُحسب بـ 3 إلى 4 استعلامات مفهرسة (النقص من الفهرس الجزئي، طلب الـ BOM بـ `JOIN` أسطر الطلبات الفعّالة × `bom_lines`، "قيد الطلب" من `po_lines` مع `purchase_orders`) والدمج بالذاكرة، مش SQL واحد.
- **فهارس زيادة:** `ix_stock_moves_at_id` (الدفتر العام بدون صنف بـ keyset)، `ix_stock_moves_ref` (فلتر `ref`)، `ix_stock_items_name_search` (trigram للبحث)، `ix_purchase_orders_date` (القائمة). `ix_stock_items_category` هو نفسه فهرس الـ FK المركّب (`category_kind`,`category`). فهرس المورد `lower(supplier)` بـ SQL خام داخل migration `Inventory`. اختبارات EXPLAIN: المنخفض يقرأ `ix_stock_items_low`، سجل الصنف `ix_stock_moves_item_at` بلا `Sort`، و"قيد الطلب" بلا مسح تسلسلي (يمرّ بـ `ix_po_lines_item` أو `ix_purchase_orders_open` حسب الإحصاءات).
- **بيانات التطوير (فرق عن §6):** حركة الصرف تُرحَّل لكل سطر من السندات المصروفة، فـ ISS-0008 فيها حركة `k7` (160) كمان (الواجهة فيها حركة `k9` بس)، وPO-0001 (المستلم) فيه حركة `po-receive` للصنف k2 (400) بيوم الاستلام، وحركتا `seedMoves()` اليدويتان `PO-0012`/`PO-0013` بمصدر `manual` (لا أوامر بهالأرقام)؛ حركات الصرف m3/m4 هي حركات السندات نفسها (مش مكرّرة). حركة `opening` لكل صنف بفرق الرصيد (k1 850، k2 20، k3 60، k4 120، k7 1140، k9 135، والباقي = رصيده) بتاريخ اليوم − 30. مجموع الحركات 20. السندات مربوطة بطلبات التطوير رقم 4 و6 و11 (الرقم بآخر `ORD-YYYY-NNNNN`). `InventorySeeder` يشتغل بعد seed الطلبات وبنفس شرط `Seed:Demo`؛ يزرع بنود الـ BOM (81) لما ما يكون فيه أي بند.
- **`StockMove`** كيان بدون تدقيق `data` (الدفتر هو السجل) لكن كل حركة حدث `stock-moves` و tag `stock-moves:{itemId}`. تعديل الصنف بالـ qty (حركة) بيطلّع حدث `stock` بنسخة جديدة للـ ETag.
- **الـ migration:** `Inventory` بيضيف الـ FK `fk_bom_lines_stock_items_stock_item_id` (RESTRICT)؛ على قاعدة فيها بنود BOM بمواد غير موجودة (ما كان ممكن تُقبل إلا والـ reader غير متاح) لازم تُنظَّف قبل الترحيل.
- **الواجهة (SPA):** `min` ← `minQty`؛ `PoLine.itemId`/`Voucher.lines[].itemId` معرّفات uuid؛ رقم السند/الأمر الآن `no` والمعرّف `id` (uuid)؛ `orderId` بالسند uuid الطلب والرقم `orderNo`؛ `PO.date` ← `date`.
- **تكلفة الصنف عند الاستلام (تحديث التوثيق، 2026-12-14):** R17 كانت بتقول إن الاستلام «لا يغيّر تكلفة الصنف»، وهالشي تغيّر بالجزء 23 (`ReceivePurchaseOrderCommandHandler` + `CostChangeRecorder` + `MarginAlerts`): مع `cost_from_receipt` (افتراضي مفعّل) سعر السطر الأكبر من 0 والمختلف بيصير تكلفة الصنف، بسطر `cost_changes` مصدره `po-receive`، وتنبيه هامش بعد الحفظ، و`costChanged` بالرد. صحّحنا R17 وقرار «الاستلام كامل فقط» وزدنا S7.17b (مغطّى باختبارات S23.3 وS23.4). توثيق فقط، ما في تغيير كود.
