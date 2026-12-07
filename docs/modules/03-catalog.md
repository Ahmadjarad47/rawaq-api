# الجزء 03: الكتالوج (المنتجات، التكاليف، قوائم المواد) — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **مُعتمدة مسبقاً (2026-12-06)**.
> المرجع (للفهم): `rawaq-web/src/app/domain/catalog/product.ts`، `domain/accounting/accounting.ts` (`CostProfile`، `unitCost`، `costBreakdown`، `LOW_MARGIN_PCT`)،
> `domain/bom/bom.ts`، `data/mock/{seed,bom.seed}.ts`، `features/admin/catalog/*`، `features/admin/bom/bom-editor.ts`، `features/admin/accounting/costs.tab.ts`،
> `shared/three/door-spec.ts` (`DOOR_LIMITS`)، `app.routes.server.ts` (prerender `/doors/:id`).
> الاختبارات: `tests/Rawaq.Domain.UnitTests/Catalog`، `tests/Rawaq.IntegrationTests/Catalog`. الأمثلة: `docs/http/03-catalog.http`.

## 1. الهدف
المنتجات (موديلات الأبواب) مع ألوانها، ملف التكلفة لكل منتج (1:1)، وقائمة المواد لكل منتج (1:1) مع دقائق مراحل التصنيع الأربع.
وقراءة عامة مجهولة للمنتجات الفعّالة (الموقع، الـ SSG، المكوّن). **بيعتمد عليه:** 05 (التسعير من سعر المنتج)، 06 (بنود الطلب)،
07 (احتياجات المواد من الـ BOM)، 08 (حمل الإنتاج)، 09 (الربح حسب النوع وتكلفة الوحدة).
**اعتماد لقدّام:** بنود الـ BOM بتأشّر على مواد المخزون (الجزء 07)، ومنع حذف منتج مستعمل بيجي من 06 — التعامل معهم بالقسم 4.

## 2. الجداول (schema `catalog`)
| الجدول | الأعمدة | القيود |
|---|---|---|
| `products` | `id` uuid، `slug`، `type` (+ `type_kind` مثبّت `door-type`)، `family` (+ `family_kind` مثبّت `door-family`)، `name` (ar)، `name_en`، `width` int، `height` int، `price` numeric(12,3)، `active` bool، `description` text NULL + الأختام + xmin | FK مركّب للـ lookups (RESTRICT)؛ `slug` فريد `^[a-z0-9]+(-[a-z0-9]+)*$` ≤ 80؛ الأسماء 1–120؛ `width BETWEEN 60 AND 150`، `height BETWEEN 180 AND 260` (`DOOR_LIMITS`)؛ `price > 0`؛ الوصف ≤ 1000 |
| `product_colors` | `product_id` FK CASCADE، `color` (+ `color_kind` مثبّت `door-color`)، `sort_order` smallint | PK (`product_id`,`color`)؛ FK اللون RESTRICT |
| `cost_profiles` | **`product_id` PK** FK CASCADE، `material_cost`، `labor_cost` numeric(12,3)، `overhead_pct` numeric(6,2) + الأختام + xmin | التكاليف ≥ 0؛ `overhead_pct BETWEEN 0 AND 500` |
| `boms` | **`product_id` PK** FK CASCADE، `cutting_min`، `assembly_min`، `finishing_min`، `packing_min` numeric(7,2) + الأختام + xmin | الدقائق ≥ 0 |
| `bom_lines` | `product_id` FK CASCADE → `boms`، `line_no` smallint، `stock_item_id` uuid، `qty_per_door` numeric(12,4)، `waste_pct` numeric(5,2) | PK (`product_id`,`line_no`)؛ **فريد (`product_id`,`stock_item_id`)** (ما في مادة مكررة)؛ `qty_per_door > 0`؛ `waste_pct BETWEEN 0 AND 100`؛ **FK لـ `inventory.stock_items` RESTRICT بيضيفه الجزء 07** |

- 1:1 بمفتاح المنتج نفسه (`product_id` PK) بدل `cp-p1`/`bom-p1`: ما في معرّف تاني يتزامن، والرابط بيكون `/cost-profiles/{productId}` و`/boms/{productId}`.
- **الابن بيلمس الأب**: تعديل `product_colors` بيحدّث `products.updated_at`؛ تعديل `bom_lines` بيحدّث `boms.updated_at` (ETag + تدقيق).
- تكلفة الوحدة (`unitCost`) = `(material + labor) × (1 + overhead/100)`؛ كمية البند مع الهدر = `qty × (1 + waste/100)`؛ تكلفة المواد = Σ كمية × `stock_items.cost`.
  كلها **محسوبة بالـ SQL projection**، ما بتنخزن.

### الفهارس
| الفهرس | السبب |
|---|---|
| `products`: فريد `slug` | الرابط العام `/doors/{slug}` |
| `products`: `(active, family)` | القائمة العامة (`active`) مع فلتر/ترتيب العائلة |
| `product_colors`: PK (`product_id`,`color`) + `(color_kind, color)` | قراءة ألوان المنتج؛ عدّاد استعمال اللون وفحص RESTRICT عند حذف لون |
| `bom_lines`: PK + فريد (`product_id`,`stock_item_id`) | قراءة الـ BOM بالترتيب؛ R11 |
| `bom_lines`: `(stock_item_id)` | "وين مستعملة هالمادة" وفحص RESTRICT عند حذف مادة (07) واحتياجات المواد |
| `cost_profiles`، `boms`: PK فقط | 1:1 |
`products` صغير (عشرات)، ففحوص RESTRICT على `type`/`family` من حذف lookup بتمسح الجدول — مقبول وأرخص من فهرسين إضافيين.

## 3. الصلاحيات
| العملية | الصلاحية |
|---|---|
| قراءة المنتجات (الكل، مع غير الفعّالة) | أي مستخدم مسجّل (العروض والطلبات والمحاسبة كلها بتحتاجها، والبيانات عامة أصلاً) |
| إنشاء / تعديل (وتفعيل/تعطيل) / حذف منتج | `catalog.create` / `catalog.edit` / `catalog.delete` |
| قراءة ملفات التكلفة | `accounting.view` |
| حفظ / حذف ملف تكلفة | `accounting.edit` / `accounting.delete` |
| قراءة قوائم المواد وتكلفتها | `bom.view` |
| إنشاء / تعديل / حذف BOM | `bom.create` (أول حفظ) / `bom.edit` / `bom.delete` |
| القراءة العامة | مجهول (`public-read`) — الفعّال بس |

## 4. قواعد العمل
| # | القاعدة | الخطأ |
|---|---|---|
| R1 | الاسم العربي والإنجليزي إلزاميين | `Product.NameRequired` 400 |
| R2 | العرض 60–150 والارتفاع 180–260 سم، والسعر > 0 (≤ 99999.999) | `Product.SizeInvalid` / `Product.PriceInvalid` 400 |
| R3 | لون واحد على الأقل، بدون تكرار، وكلها أكواد `door-color` موجودة | `Product.ColorsRequired` 400 / `Product.UnknownColor` 422 |
| R4 | `type` و`family` أكواد موجودة؛ **القيمة الجديدة** (إنشاء أو تغيير) لازم تكون فعّالة؛ نفس الشي للون مضاف جديد (القديم المعطّل بيضل مسموح) | `Product.InactiveReference` 422 |
| R5 | `slug` فريد بالصيغة؛ لو ما انبعت بيتولّد من `nameEn` (لاحقة `-2`… عند التعارض) | `Product.SlugTaken` 409 |
| R6 | **الحذف محمي**: مجموع `IUsageCounter<Product>` > 0 → رفض مع العدد واقتراح التعطيل. هالجزء ما بيسجّل عدّادات؛ 06 بيسجّل عدّاد بنود الطلبات وبيضيف FK `RESTRICT` (بنود العروض بالجزء 05 لقطة بدون FK، فما بتمنع الحذف) | `Product.InUse` 409 (+ `usage[{source,n}]`) |
| R7 | حذف منتج غير مستعمل بيحذف ألوانه وملف تكلفته والـ BOM تبعه **بنفس المعاملة**؛ الـ handler بيحمّلهم ويحذفهم صراحة حتى يشوفهم الـ ChangeTracker (تدقيق + أحداث) | — |
| R8 | المنتج المعطّل بيختفي من القراءة العامة (404 على تفاصيله)، وبيضل بالإدارة والطلبات القديمة؛ العروض الجديدة (05) بترفضه | — |
| R9 | ملف التكلفة: التكاليف ≥ 0، `overheadPct` 0–500؛ المنتج موجود | `CostProfile.Invalid` 400 / `Product.NotFound` 404 |
| R10 | حفظ ملف التكلفة **upsert**: غير موجود → إنشاء بدون `If-Match` (201)؛ موجود → `If-Match` إلزامي (200) | 428/412 حسب 00 |
| R11 | الـ BOM: كل بند فيه مادة، الكمية > 0، الهدر 0–100، **بدون مادة مكررة** (`bom.err.item/qty/dup`)؛ حد 100 بند | `Bom.LineItemRequired` / `Bom.QtyInvalid` / `Bom.DuplicateItem` 400 |
| R12 | الدقائق الأربعة ≥ 0 (≤ 9999) | `Bom.MinutesInvalid` 400 |
| R13 | مواد البنود لازم تكون موجودة بالمخزون — **بيتفحص عبر `IStockItemReader`** (تحت) | `Bom.UnknownStockItem` 422 |
| R14 | حفظ BOM upsert بيستبدل البنود كاملة؛ الإنشاء بدو `bom.create` كمان (بيتفحص بالـ handler)، والتعديل بدو `If-Match` | 403 / 428 / 412 |
| R15 | BOM أو ملف تكلفة لمنتج معطّل مسموح (التكاليف التاريخية) | — |

**التعامل مع الاعتماد على المخزون (07):** هالجزء بيعرّف بالـ Application `IStockItemReader { bool IsAvailable; GetAsync(ids) → {id,name,unit,cost,active}[] }`.
- بالجزء 03 التسجيل الافتراضي `UnavailableStockItemReader` (`IsAvailable=false`): R13 **بيتخطى**، والتكلفة بترجع `materialCost: null` مع `costAvailable: false`،
  واسم/وحدة المادة `null`. اختبارات التكامل للجزء 03 بتسجّل reader وهمي بالـ `ApiFactory` حتى تتجرّب R13 والتكلفة.
- الجزء 07 بيسجّل الـ reader الحقيقي `StockItemReader` (استعلام SQL على `inventory.stock_items`) **بدل** `UnavailableStockItemReader`، بيضيف FK `catalog.bom_lines.stock_item_id → inventory.stock_items(id) ON DELETE RESTRICT`
  بالـ migration تبعه، وبيزرع بنود الـ BOM التجريبية من `seedBoms()` (لأنها بتحتاج المواد k1…k14). الأجزاء بتنشر سوا، فما في بنود يتيمة خارج فترة البناء.
- حذف مادة مخزون مستعملة ببند BOM بيمنعه عدّاد 07 `IUsageCounter<StockItem>` (مصدر `bom-lines`) على فهرس `bom_lines(stock_item_id)` تبع هالجزء.
- **التكلفة بالـ SQL** لما يكون المخزون موجود: `SUM(l.qty_per_door * (1 + l.waste_pct/100) * s.cost)` بـ `JOIN` و`GROUP BY product_id` باستعلام واحد للقائمة كلها.

## 5. الروابط (`/api/v1`)
| الرابط | الصلاحية | الطلب | الرد / ملاحظات |
|---|---|---|---|
| `GET /public/products` | مجهول، `public-read` | `type?`، `family?` | `PublicProduct[] {id,slug,type,family,name,nameEn,width,height,price,colors[],description}` الفعّال بس، مرتّبة (`type`، `family`، `price`)؛ ETag/304 |
| `GET /public/products/{idOrSlug}` | مجهول، `public-read` | — | `PublicProduct`؛ معطّل/مش موجود → 404؛ ETag/304 |
| `GET /products` | مسجّل | `active?`، `type?`، `family?`، `q?`، `sort(name\|price\|type\|family)`، `page`، `pageSize` | `PagedList<ProductListItem>` مع `colors[]`، `hasBom`، `hasCostProfile`، `version` |
| `GET /products/{id}` | مسجّل | — | `ProductDetail` + ETag |
| `POST /products` | `catalog.create` | `{type,family,name,nameEn,width,height,price,colors[],active,description?,slug?}` | 201؛ R1–R5 |
| `PUT /products/{id}` | `catalog.edit` | نفسها | If-Match؛ R1–R5، R8 |
| `DELETE /products/{id}` | `catalog.delete` | — | If-Match؛ R6/R7 |
| `GET /cost-profiles` | `accounting.view` | `active?` | لكل منتج (left join): `{productId,name,nameEn,type,family,price,active,hasProfile,materialCost,laborCost,overheadPct,unitCost,profit,marginPct,lowMargin,bomMaterialCost,version}`؛ `lowMargin` = `marginPct < 25`؛ `version` فاضي إذا ما في ملف |
| `GET /cost-profiles/{productId}` | `accounting.view` | — | + ETag؛ 404 إذا ما في ملف (الواجهة بتعرض أصفار) |
| `PUT /cost-profiles/{productId}` | `accounting.edit` | `{materialCost, laborCost, overheadPct}` | 201/200؛ R9/R10 |
| `DELETE /cost-profiles/{productId}` | `accounting.delete` | — | If-Match؛ 204 |
| `GET /boms` | `bom.view` | `?include=lines` (اختياري) | لكل منتج عنده BOM: `{productId,productName,lineCount,processMinutes{cutting,assembly,finishing,packing},processTotal,materialCost,costAvailable,version,lines}`؛ `lines` = `null` بدون include، ومعه نفس بنود `GET /boms/{productId}` (طلب واحد بدل N+1) |
| `GET /boms/{productId}` | `bom.view` | — | `{productId, lines[{lineNo,itemId,itemName,unit,qtyPerDoor,wastePct,qtyWithWaste,unitCost,lineCost}], processMinutes, processTotal, materialCost, costAvailable, version}` + ETag؛ 404 إذا ما في (الواجهة بتستعمل `emptyBom`) |
| `PUT /boms/{productId}` | `bom.edit` (+ `bom.create` للأول) | `{lines[{itemId,qtyPerDoor,wastePct}], processMinutes{…}}` | 201/200؛ `lineNo` = ترتيب المصفوفة؛ R11–R14 |
| `DELETE /boms/{productId}` | `bom.delete` | — | If-Match؛ 204 |

## 6. الكاش والأحداث
| الأمر | tags تُبطَل | SSE topic / action |
|---|---|---|
| إنشاء/تعديل منتج (مع الألوان والتفعيل) | `products`، `products:{id}`، **`public-catalog`**، `reports`، `cost-profiles`، `boms` (القوائم فيها اسم وسعر المنتج) | `products` / created\|updated |
| حذف منتج (مع المحذوف معه) | نفسها + `cost-profiles:{id}`، `boms:{id}` | `products` / deleted (+ `cost-profiles`/`boms` deleted إذا كانوا موجودين) |
| حفظ/حذف ملف تكلفة | `cost-profiles`، `cost-profiles:{productId}`، `reports` | `cost-profiles` / … |
| حفظ/حذف BOM | `boms`، `boms:{productId}`، `cost-profiles` (اقتراح `bomMaterialCost`)، `eta` (دقائق الباب بـ `eta-snapshot`، 09) | `boms` / … |
| (الجزء 07) تغيير `StockItem` (التكلفة وغيرها) | `stock`… + `boms`، `cost-profiles`، `eta`، `reports` — **مسجّل بـ ChangeMap تبع 07** (جدول 00 §4.3) | `stock` (مش `boms`) |
- المكاش:
  | الاستعلام | المفتاح | tags | المدة |
  |---|---|---|---|
  | `GET /public/products` | `rawaq:v1:catalog:public:{hash(type,family)}` (بايتات + ETag) | `public-catalog` | 1 س |
  | `GET /public/products/{idOrSlug}` | `rawaq:v1:catalog:public-one:{key}` | `public-catalog`، `products:{id}` | 1 س |
  | `GET /products` بدون `q` | `rawaq:v1:catalog:products:{hash}` | `products` | 5 د |
  | `GET /products/{id}` | — | `products:{id}` | 10 د |
  | `GET /cost-profiles` | — | `cost-profiles`، `products`، `stock` | 5 د |
  | `GET /boms`، `GET /boms/{productId}` | — | `boms` / `boms:{productId}`، `products`، `stock` | 5 د |
- البث: `products` لأي مستخدم مسجّل، `cost-profiles` بـ `accounting.view`، `boms` بـ `bom.view`. عدّاد استعمال الألوان (`product_colors`) وعدّاد `door-type`/`door-family` مسجّلين هون لصالح R6 بالجزء 02.

## 7. البيانات الأولية
**دايماً (إذا جدول المنتجات فاضي، `Seed:Catalog=true` افتراضياً):** المنتجات العشرة من `seedProducts()` بنفس الأنواع والعائلات والأسماء والمقاسات والأسعار والألوان والوصف،
مع `slug` من الاسم الإنجليزي (`pvc-plain-door`، `wpc-luxury-door`…). السبب: الموقع العام والـ SSG بيحتاجوا كتالوج من أول تشغيل.

**تطوير فقط:** ملفات التكلفة العشرة (`seedCosts()`: مواد 42% وعمالة 16% من السعر، مقرّبة لـ 3 خانات، overhead 8%)؛ رؤوس الـ BOM العشرة بدقائق `seedBoms()`
(بدون بنود؛ **البنود بيزرعها الجزء 07** بعد مواد المخزون).

## 8. سيناريوهات القبول
1. **S03.1** `GET /public/products` بدون توكن ← 10 منتجات فعّالة بألوانها؛ تعطيل واحد ← 9، وتفاصيله العامة 404، وبيضل بـ `GET /products`.
2. **S03.2** `GET /public/products/wpc-luxury-door` و`/{id}` ← نفس المنتج؛ تكرار مع `If-None-Match` ← 304.
3. **S03.3** تعديل سعر منتج ← القراءة العامة التالية بالسعر الجديد على نسختين API (backplane)، ومشترك SSE (أي مستخدم) بيستلم `products` updated.
4. **S03.4** إنشاء بعرض 55 أو ارتفاع 270 أو سعر 0 ← 400؛ بدون ألوان ← 400؛ بلون مش موجود ← 422.
5. **S03.5** إنشاء بعائلة معطّلة ← 422 `Product.InactiveReference`؛ منتج قائم عائلته انعطّلت بعدين ← تعديل سعره بينجح.
6. **S03.6** `slug` مكرر ← 409؛ بدون `slug` واسم إنجليزي مكرر ← لاحقة `-2`.
7. **S03.7** حذف منتج عنده BOM وملف تكلفة ← 204، والتلاتة انحذفوا بنفس المعاملة، وصفوف تدقيق `data` للتلاتة، وأحداث `deleted` للتلات topics.
8. **S03.8** (عدّاد وهمي مسجّل بالاختبار بيرجّع 3) حذف ← 409 `Product.InUse` مع `usage`؛ التعطيل ← بينجح.
9. **S03.9** حذف لون `door-color` مستعمل بمنتج (من الجزء 02) ← 409 مع `[{source:'products', n}]`.
10. **S03.10** `PUT /cost-profiles/{p}` بدون ملف وبدون `If-Match` ← 201؛ مرة تانية بدون `If-Match` ← 428؛ بـ ETag صحيح ← 200 و`unitCost = (m+l)×1.08` بالقائمة.
11. **S03.11** `GET /cost-profiles` ← 10 صفوف حتى للمنتجات بدون ملف (`hasProfile:false`)؛ منتج هامشه < 25% ← `lowMargin:true`.
12. **S03.12** `u-noura` (مبيعات، بدون `accounting.view`) ← `GET /cost-profiles` = 403، و`GET /products` = 200.
13. **S03.13** `PUT /boms/{p}` ببندين لنفس المادة ← 400 `Bom.DuplicateItem`؛ كمية 0 ← 400؛ هدر 120 ← 400.
14. **S03.14** (reader وهمي: المادة A بتكلفة 2.000، B بـ 0.500) BOM: A×9.4 هدر 5%، B×3 هدر 0 ← `materialCost = 9.4×1.05×2 + 3×0.5 = 21.240`، و`processTotal` = مجموع الدقائق.
15. **S03.15** (reader وهمي) بند بمادة مش موجودة ← 422 `Bom.UnknownStockItem`؛ (الـ reader الافتراضي) نفس الطلب ← 201 و`costAvailable:false`.
16. **S03.16** مستخدم معه `bom.edit` بدون `bom.create` ← أول `PUT /boms/{p}` = 403؛ تعديل BOM موجود ← 200.
17. **S03.17** تعديل بنود BOM ← `boms.version` تغيّر (الابن بيلمس الأب)، وكاش `GET /boms/{p}` انبطل.
18. **S03.18** `PUT /products/{id}` بـ ETag قديم ← 412؛ إضافة لون للمنتج بيغيّر `version`.

## 9. قرارات
**من صاحب المشروع:** المنتجات + الألوان، ملف التكلفة 1:1، الـ BOM بالبنود والدقائق الأربع، قراءة عامة للفعّال مكاشة (`public-catalog`)، منع حذف المستعمل (التعطيل بديل).

**قرارات أخدتها (صحّحني):**
- **`slug` جديد** لروابط `/doors/{slug}` الثابتة بالموقع (الـ prerender بيقرا `/public/products`)؛ الرابط العام بيقبل المعرّف أو الـ slug.
- **قراءة المنتجات لأي مستخدم مسجّل** (المحاسب ما عنده `catalog.view` بس بيحتاج المنتجات بالتكاليف والطلبات).
- **`product_id` هو مفتاح ملف التكلفة والـ BOM** (1:1)، والحفظ upsert.
- **حدود المقاس من `DOOR_LIMITS` (60–150 × 180–260)**، مش حدود عرض السعر بالإعدادات (60–120)؛ هديك للعروض العامة (05).
- **`IStockItemReader` + FK مؤجّل للجزء 07** لحل الاعتماد لقدّام بدون ما ننقل الـ BOM لبعد المخزون؛ بنود الـ BOM التجريبية بتنزرع بـ 07.
- **`IUsageCounter<Product>`** للحذف المحمي؛ العدّاد والـ FK `RESTRICT` من 06 (العروض لقطة).
- **المنتجات العشرة بتنزرع دايماً إذا الكتالوج فاضي**؛ التكاليف (افتراضات مالية) تطوير فقط.
- **احتياجات المواد (`bomRequirements`) ونقص المخزون** بالجزء 07؛ **الكمية المباعة لكل منتج** (`catalog.page`) بالجزء 09.

## 10. خارج النطاق
صور المنتجات ورفعها (الموقع بيرسم الباب)، متغيرات المقاس بأسعار مختلفة (التسعير بالحجم بالجزء 05)، تاريخ الأسعار (التدقيق بيكفي)،
تسعير الإكسسوارات (lookups بالجزء 02)، احتياجات المواد والنقص (07)، تحليلات المبيعات (09).

**انحرافات/تفاصيل أثناء التنفيذ (المسلَّم، 2026-12-07):**
- **حفظ ملف التكلفة وقائمة المواد (`PUT`) بأمر واحد `Save…Command` يرجّع `Upserted<T>(Value, Created)`**: الرابط بيعطي 201 + `Location` للإنشاء و200 للاستبدال، والـ `If-Match` اختياري بالرابط (`ReadOptionalIfMatch`: غير موجود = بيمرّ، مشوّه = 400) والـ handler بيطلبه فقط لما السجل موجود. لهالغرض زاد `ErrorType.PreconditionRequired` (428) و`Error.MissingVersion` (`Concurrency.PreconditionRequired`) بالأساس.
- **التكلفة بالذاكرة مش بـ SQL join** (جدول المخزون مش موجود لحد 07): `unitCost`/`profit`/`marginPct` بيتحسبوا بعد استعلام واحد للقائمة (left join منتجات ← ملفات التكلفة)، وتكلفة المواد عبر `IStockItemReader.GetAsync(ids)` (طلب واحد لكل قراءة) ضمن `BomCosting` (خدمة scoped): `lineCost = round(round(qty×(1+waste/100), 4) × cost, 3)`، `materialCost = Σ lineCost`. 07 بيقدر يحسّنها بـ JOIN داخل قارئه الحقيقي. بدون المخزون: `materialCost`/`itemName`/`unit`/`unitCost`/`lineCost` = `null` و`costAvailable=false`، والـ `qtyWithWaste` بيتحسب دايماً.
- **تحليل صفوف التكلفة:** منتج بدون ملف بيرجع `hasProfile:false` والأرقام 0 (`unitCost` 0، `profit` = السعر، `marginPct` 100، `lowMargin:false`) و`version:null`. `GET /cost-profiles/{productId}` بيرجّع `{productId, materialCost, laborCost, overheadPct, unitCost, version}`.
- **استبدال بنود الـ BOM:** بالـ upsert بيتحذف القديم بـ `ExecuteDelete` (داخل نفس المعاملة، البنود ما بتنحمّل) ثم بتنضاف الجديدة؛ هيك التبديل بين مادتين ما بيكسر الفهرس الفريد (`product_id`,`stock_item_id`). تعديل البنود بيمرّ بـ `Bom.Update` اللي بيلمس الـ BOM (`updated_at`) فبيتغيّر `version` والتدقيق والحدث `boms`. أكواد أخطاء زيادة: `Bom.WasteInvalid` (الهدر 0 إلى 100) و`Bom.TooManyLines` (> 100)، و`Bom.UnknownStockItem` فيه `itemIds` للمواد الناقصة. القائمة بدون بنود مسموحة (رؤوس الـ seed).
- **`bom.create` للأول:** الرابط بيطلب `bom.edit` والـ handler بيفحص `bom.create` (عبر `UserGuards.HasPermissionAsync`) لما ما يكون في BOM: `403 Auth.Forbidden`.
- **القراءة العامة:** مفتاح الكاش `rawaq:v1:catalog:public:{hash(type,family)}` و`public-one:{key}` (المفتاح صغير الأحرف)، بـ tag `public-catalog` بس (مش `products:{id}`: الـ id غير معروف قبل القراءة عند الطلب بالـ slug؛ وأي تغيير منتج بيبطّل `public-catalog` على كل حال). الاثنين بـ `ToPublicCachedResult` (ETag من المحتوى و304). الترتيب (`type`، `family`، `price`) على نصوص الأكواد. `GET /public/products/{idOrSlug}`: إذا النص Guid بيدوّر بالمعرّف وإلا بالـ slug.
- **قراءة المنتج الواحد:** `GET /products/{id}` بيرجّع `ProductResponse` (+ `createdAt`/`updatedAt`) مكاش 10 د بـ tag `products:{id}`؛ القائمة `PagedList<ProductListItem>` (`colors`، `hasBom`، `hasCostProfile`، `version`) مكاشة 5 د بـ tag `products` بدون `q`. الفرز غير المعروف ← 400 `Validation`. الافتراضي بالاسم.
- **`slug` بالتعديل:** إذا ما انبعت بيضل القديم؛ إذا انبعت ومختلف لازم يكون حرّ (`Product.SlugTaken`) بالصيغة (`Product.SlugInvalid`). أكواد زيادة: `Product.UnknownReference` (نوع/عائلة مش موجودين، 422)، `Product.DescriptionInvalid`، `Product.SlugInvalid` (400).
- **الألوان (R4):** اللون المضاف الجديد لازم يكون فعّالاً؛ اللون القديم المعطّل بيضل مسموح. تعديل الألوان لحاله (إضافة/حذف/إعادة ترتيب) بيلمس المنتج (`Product.Update` بيعمل `SetUpdated`).
- **الحذف (R7):** بيحمّل ملف التكلفة والـ BOM (مع بنوده) والألوان ويحذفهم صراحة، فبيطلع تدقيق `data` (`product.delete`، `cost-profile.delete`، `bom.delete`) وأحداث `deleted` للتلات topics.
- **عدّاد استعمال القوائم `products`** (`ProductUsageCounter`: `door-type`/`door-family` من `products`، `door-color` من `product_colors`) مسجّل هون، فشاشة استعمال القوائم (02) بتعرضه. `IUsageCounter<Product>` ما إله تسجيل هون (06): الاختبارات بتسجّل عدّاداً وهمياً (`FakeProductUsage`، المصدر `orders`).
- **`IStockItemReader`** (`Abstractions/Inventory`) مع `UnavailableStockItemReader` مسجّل `TryAddSingleton`؛ الاختبارات بتستبدله بـ`FakeStockItemReader` قابل للتشغيل/الإيقاف.
- **(الجزء 07، 2026-12-07) قائمة الـ BOM بطلب واحد (حل N+1):** `GET /boms?include=lines` بيرجّع لكل BOM نفس صف القائمة + `lines[]` بنفس شكل بنود `GET /boms/{productId}` (`lineNo,itemId,itemName,unit,qtyPerDoor,wastePct,qtyWithWaste,unitCost,lineCost`)، فالواجهة ما بتجيب كل BOM لحاله. بدون `include` بيضل `lines: null`؛ قيمة غير `lines` ← 400. مفتاح الكاش فيه علم `lines`، والـ tags نفسها (`boms`، `products`، `stock`).
- **(الجزء 07) التكلفة صارت بالـ SQL:** `BomCosting.MaterialCostsAsync` = استعلام واحد (subquery بـ `JOIN` بين `bom_lines` و`inventory.stock_items` و`SUM(round(round(qty × (1 + waste/100), 4) × cost, 3))` لكل BOM، والـ BOM بلا بنود = 0)، وبنود كل القوائم (`include=lines`) بـ `JOIN` واحد؛ يعني القائمة بالكامل بحد أقصى 3 استعلامات مهما كان عدد القوائم. التقريب صار **نصف بعيداً عن الصفر** (`MidpointRounding.AwayFromZero`) بـ `BomLine.QtyWithWaste` وبسطر التكلفة ليطابق `round` بـ PostgreSQL (كان نصف لأقرب زوجي بالذاكرة)؛ `GET /boms/{id}` بالذاكرة والقائمة بالـ SQL بيعطوا نفس الأرقام (اختبار).
- **(الجزء 07) `costAvailable` بالرد بيضل (للتوافق) وبيرجع دائماً `true`:** الـ reader الحقيقي مسجّل `scoped` بالـ Application (`StockItemReader`) و`UnavailableStockItemReader` انحذف؛ اختبارات 03 صارت تنشئ أصنافاً حقيقية (`POST /stock`) بدل `FakeStockItemReader` (انحذف)، وبنود الـ BOM الوهمية بـ GUID عشوائي ما عادت تُقبل (FK + `Bom.UnknownStockItem`). بيانات التطوير: بنود الـ BOM (81 بند) بيزرعها `InventorySeeder` على رؤوس 03.
- **الـ seed:** `CatalogSeeder` (يشتغل بعد seed البيانات الأساسية): المنتجات العشرة إذا الجدول فاضي و`Seed:Catalog` مش false؛ ملفات التكلفة (مواد 42%، عمالة 16% مقرّبة لـ 3 خانات، 8%) ورؤوس الـ BOM (الدقائق) مع `Seed:Demo`، كلٌّ إذا جدوله فاضي. المنتجات بـ UUIDv7 جديد وslugs من الاسم الإنجليزي.
- **الـ ChangeMap:** `Product` ← `products` + (`public-catalog`، `reports`، `cost-profiles`، `boms`)؛ `CostProfile` ← `cost-profiles` + `reports`؛ `Bom` ← `boms` + (`cost-profiles`، `eta`). معرّف `CostProfile`/`Bom` هو معرّف المنتج (`Id` مربوط بعمود `product_id`).
