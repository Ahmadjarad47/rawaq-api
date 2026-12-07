# الجزء 12: بيانات التخطيط الحقيقية لمحرك موعد التسليم — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **موافَق عليها من المالك (2026-12-07)**.
> المرجع من الواجهة: `domain/planning/eta-engine.ts`، `domain/planning/bom.ts`، `domain/shared/dates.ts`، `features/ai/snapshot.adapter.ts`، `data/http/insights.mapper.ts`،
> `features/admin/setup/*`، `features/admin/bom/*`، `features/admin/stock/item-form.ts`.

## 1. الهدف
محرك ETA في المتصفح (قواعد، بلا LLM) يقرأ اليوم من اللقطة العامة المخزون والحمل والطاقة ودقائق المراحل، لكن **مواد الباب** (`DEFAULT_BOM`) و**مدد التوريد**
(`DEFAULT_SUPPLIER_LEAD`) و**أيام الدوام وساعاته** والكفاءة والتجهيز والانتظار وإعادة التصنيع والتوصيل والحد الأدنى ثوابت في الكود.
هذا الجزء يجعل كل رقم بيانات قابلة للتعديل من الإدارة ويضيفها إلى `GET /public/eta-snapshot`، حتى تُعبّأ بيانات الفني الحقيقية دون تغيير كود.
يعتمد على: 02 (الإعدادات)، 03 (BOMs)، 07 (الأصناف)، 09 (اللقطة).

## 2. الجداول (تعديلات فقط)
| الجدول | التغيير |
|---|---|
| `masterdata.settings` | أعمدة قسم **التخطيط**: `efficiency_pct numeric(5,2)` (افتراضي 100)، `setup_minutes_per_order int` (0)، `wait_hours numeric(6,2)` (0)، `rework_pct numeric(5,2)` (0)، `delivery_days int` (1)، `big_order_doors int` (30)، `big_order_delivery_days int` (2)، `min_lead_days int` (0)، `default_supplier_lead_days int` (5) — مع CHECK لكل قاعدة |
| `inventory.stock_items` | `lead_days int NULL` (مدة توريد المادة بأيام العمل؛ NULL = الافتراضي من الإعدادات) + CHECK `0..365` |
| `catalog.bom_lines` | `color varchar(40) NULL` (السطر لهذا اللون فقط؛ NULL = كل الألوان)، `scales_with_area bool NOT NULL DEFAULT false`؛ الفريد يصبح `(product_id, stock_item_id, color) NULLS NOT DISTINCT` |

الـ seed: القيم الافتراضية أعلاه = ثوابت المحرك الحالية (`deliveryDays 1`، `bigOrder 30→2`، `defaultLead 5`)، و`lead_days` للأصناف ذات `material_key` = `DEFAULT_SUPPLIER_LEAD`
(profile 5، board_wpc 12، film_* 7، hinges 4، lock 4، handle 6، glass 5، edge 3) حتى لا يتغيّر أي تقدير قبل وصول بيانات الفني.

### الكاش
لا مفاتيح جديدة. `Settings` و`StockItem` و`Bom` تُبطل وسم `eta` أصلاً (README §2.2)، واللقطة `…:public:eta:{today}` تبقى 60 ث.

## 3. الصلاحيات
| الرابط | المفتاح |
|---|---|
| `PUT /settings/planning` | `setup.edit` |
| حقل `leadDays` في الأصناف | صلاحيات الأصناف الحالية (`stock.create` / `stock.edit`) |
| `color` و`scalesWithArea` في BOM | صلاحيات BOM الحالية (`bom.edit` / `bom.create`) |
| `eta-snapshot` | مجهول (كما في 09) |

## 4. قواعد العمل
| # | القاعدة | الخطأ |
|---|---|---|
| R1 | `efficiencyPct` 50..100 (منزلتان)؛ `reworkPct` 0..50 (منزلتان)؛ `waitHours` 0..240 (منزلتان)؛ `setupMinutesPerOrder` 0..1440؛ `deliveryDays` 0..30؛ `bigOrderDoors` 1..10000؛ `bigOrderDeliveryDays` ≥ `deliveryDays` و≤ 30؛ `minLeadDays` 0..120؛ `defaultSupplierLeadDays` 0..365 | `Settings.PlanningInvalid` (400، `failedRules`) |
| R2 | `leadDays` إن وُجد 0..365 | `StockItem.Invalid` (400) |
| R3 | `color` في سطر BOM إن وُجد يجب أن يكون من ألوان المنتج (`product_colors`)؛ لا يتكرر نفس (الصنف، اللون) في BOM واحد | `Bom.Invalid` (400) / `Bom.UnknownColor` (422، `colors`) |
| R4 | مفتاح المادة في اللقطة = `material_key` إن وُجد، وإلا `stock_items.id` (نص) — حتى تُحتسب أي مادة جديدة يضيفها الفني دون توسيع قائمة المفاتيح | — |
| R5 | `stock`/`minStock` في اللقطة = كل صنف فعّال له `material_key` **أو** يظهر في سطر BOM لمنتج فعّال (بالمفتاح R4) | — |
| R6 | `boms` في اللقطة = لكل منتج فعّال له BOM: `refWidth/refHeight` = مقاس المنتج، `minutes` = دقائق مراحله، `lines` = `{key, qty: QtyWithWaste, color, scalesWithArea}` للأصناف الفعّالة فقط | — |
| R7 | اللقطة تبقى خاضعة لـ R14 من 09: **لا** أسعار ولا تكاليف ولا أسماء أصناف أو عملاء ولا أرقام طلبات — مفاتيح وأرقام فقط | — |
| R8 | `workingDays` و`hoursPerDay` في اللقطة = قسم الإنتاج الحالي من الإعدادات (02) | — |

## 5. الروابط
| الرابط | الصلاحية | الطلب | الرد |
|---|---|---|---|
| `PUT /api/v1/settings/planning` | `setup.edit` + `If-Match` | `{ efficiencyPct, setupMinutesPerOrder, waitHours, reworkPct, deliveryDays, bigOrderDoors, bigOrderDeliveryDays, minLeadDays, defaultSupplierLeadDays }` | `SettingsResponse` (يضاف إليه `planning:{…}`) + `ETag` |
| `GET /api/v1/settings` | مسجّل | — | يضاف `planning:{…}` |
| `POST/PUT /api/v1/stock/items…` | كما في 07 | يضاف `leadDays?: int` | يضاف `leadDays` |
| `PUT /api/v1/boms/{productId}` | كما في 03 | كل سطر يضاف `color?: string`، `scalesWithArea?: bool` (افتراضي false) | الأسطر تحمل الحقلين |
| `GET /api/v1/public/eta-snapshot` | مجهول | — | الحقول الحالية **كما هي** + `workingDays:[short]`، `hoursPerDay`، `planning:{…R1}`، `leadDays:{key: days}`، `boms:{productId:{refWidth, refHeight, minutes:{cutting, assembly, finishing, packing}, lines:[{key, qty, color, scalesWithArea}]}}` |

## 6. البيانات الأولية
انظر §2. `scales_with_area` = true للمواد الصفائحية: `profile_*`، `board_wpc`، `film_*`، `edge`، `glass`.
**تعديل (بعد الموافقة، طلب المنسّق):** أسطر BOM المزروعة صارت بألوان على قاعدة `materialUsage` في الواجهة (`domain/planning/bom.ts`) كي لا تظهر كل ألوان المنتج «نافدة»:
- **الفيلم:** سطر الفيلم (مخزون 4/5/6) يُستبدل بسطر لكل لون فيلم يعرضه المنتج، مع كمية المنتج وهدره: walnut ← مخزون 4 (`film_walnut`)، oak ← 5، black ← 6؛ و`white` و`lightgrey` و`beige` بلا فيلم.
- **البروفايل (منتجات PVC فقط، الفهارس 0–2):** سطر البروفايل يُستبدل بـ `profile_grey` (مخزون 2) للون `lightgrey` وبـ `profile_white` (مخزون 1) لكل لون آخر يعرضه المنتج، بالكمية والهدر نفسيهما.
- باقي الأسطر `color = NULL`. كل لون في الـ seed هو من ألوان المنتج (R3). عدد الأسطر المزروعة صار 96 (كان 81).

## 7. سيناريوهات القبول
| # | السيناريو |
|---|---|
| S12.1 | `PUT /settings/planning` صحيح ⇒ 200 + ETag جديد؛ بلا `If-Match` ⇒ 428؛ نسخة قديمة ⇒ 412؛ قيمة خارج R1 ⇒ 400 مع `failedRules` |
| S12.2 | مستخدم بلا `setup.edit` ⇒ 403 |
| S12.3 | صنف بـ `leadDays = 400` ⇒ 400؛ `leadDays = 12` ⇒ يظهر في `leadDays` باللقطة بمفتاحه |
| S12.4 | BOM بسطرين لنفس الصنف بلونين مختلفين ⇒ 200؛ بنفس اللون ⇒ 400؛ بلون ليس من ألوان المنتج ⇒ 422 |
| S12.5 | صنف بلا `material_key` في BOM منتج فعّال ⇒ مفتاحه في اللقطة = id، ويظهر في `stock` و`boms` |
| S12.6 | اللقطة لا تحتوي أي اسم صنف أو سعر أو تكلفة (فحص نصي على الرد) |
| S12.7 | تعديل الإعدادات أو صنف أو BOM ⇒ اللقطة التالية تعكس التعديل (إبطال `eta`) |
| S12.8 | اللقطة بالقيم المزروعة تعطي نفس الحقول القديمة بنفس القيم (توافق للخلف) |

## 8. قرارات
- لا كيان مورّدين: مدة التوريد على الصنف نفسه (الأبسط، والفني يعطي المدة لكل مادة).
- لا وحدة صلاحيات جديدة: إضافة وحدة تغيّر تخطيط البتات (`Permissions.cs`).
- المحرك يبقى في المتصفح؛ الخادم يعطي البيانات فقط.

## 9. خارج النطاق
- تعلّم آلي من الطلبات المنتهية (المعايرة تتم بأداة `rawaq-web/tools/factory-data/backtest.ts` يدوياً).
- جدول تاريخ مراحل الطلب.

## 10. انحرافات أثناء التنفيذ
- **اسم الخطأ (R2):** `StockItem.LeadDaysInvalid` (400) بدل `StockItem.Invalid`، على نمط أخطاء الصنف الأخرى (لكل حقل رمز).
- **اسم الخطأ (R3):** تكرار (الصنف، اللون) يرجع `Bom.DuplicateItem` (400، موجود أصلاً وتغيّرت رسالته) بدل `Bom.Invalid`؛ ولون بطول غير صالح `Bom.ColorInvalid` (400).
- **أسماء `failedRules` في `Settings.PlanningInvalid`:** `efficiency`, `setup`, `wait`, `rework`, `delivery`, `bigOrderDoors`, `bigOrderDelivery`, `minLead`, `supplierLead`.
- **الكلمة `supplier` في اللقطة:** المفتاح `planning.defaultSupplierLeadDays` (من R1) يحتوي الكلمة، فحُذفت `supplier` من قائمة الكلمات الممنوعة نصّياً في اختبار S9.11 (ما زالت أسماء الأصناف والموردين الفعلية ممنوعة وتُفحص في S12.6).
- **R5 على بيانات الـ seed:** الأصناف 11 و12 و13 (حشوة، غراء، كرتون) بلا `material_key` لكنها في أسطر BOM فتظهر الآن في `stock`/`minStock` بمفتاح id (اختبار S9.12 القديم تحدّث).
- **`leadDays` في اللقطة** يحتوي الأصناف المتتبَّعة التي لها `lead_days` فقط (غير المحددة تأخذ `planning.defaultSupplierLeadDays` في المحرك).
- **ترحيل `Planning`:** يملأ `lead_days` للأصناف ذات `material_key` و`scales_with_area` للأسطر الصفائحية في قواعد البيانات الموجودة (لا تتغيّر تقديراتها).
- **تكلفة المواد في BOM (متوسط الألوان):** سطر له لون يُوزن بـ `1 / عدد ألوان المنتج` (`product_colors`) وسطر بلا لون بوزن 1، فتكلفة المواد = متوسط التكلفة على ألوان المنتج (سطرا لونين بكمية متساوية يكلفان كسطر واحد بلا لون). يُطبَّق في `BomCosting.ToResponse` و`MaterialCostsAsync` (قائمة الـ BOM و`bomMaterialCost` في ملفات التكلفة). `lineCost` لكل سطر يبقى غير موزون (تكلفة السطر للونه). مقترحات إعادة الطلب (`ReorderSuggester`) تعدّ أسطر لون الصنف المطلوب مع الأسطر بلا لون فقط، وللصنف بلا لون توزّع أسطر الألوان بـ `1 / عدد الألوان`. تكلفة PVC سادة في الـ seed: 27.05 قبل الألوان، 56.167 مع الألوان بلا وزن، 27.544 بعد الوزن (الفرق عن 27.05 أن `lightgrey` يأخذ البروفايل الرمادي الأغلى).
- `PlanningSettings` غير مُضافة إلى `GET /public/master-data` (خاصة بالإدارة واللقطة فقط).
