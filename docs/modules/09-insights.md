# الجزء 09: المؤشرات والتقارير ولقطة التقدير العامة — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **مسودة (موافَق عليها مسبقاً من المالك)**.
> المرجع من الواجهة: `features/admin/dashboard/*` (`dashboard.page.ts`، `dashboard.charts.ts`)، `domain/accounting/accounting.ts`، `features/admin/accounting/*`،
> `domain/quality/quality.ts` (`qualityKpis`، `defectsByItem`)، `domain/delivery/delivery.ts` (`deliveryKpis`)، `features/ai/snapshot.adapter.ts`، `domain/planning/eta-engine.ts`.

## 1. الهدف
نقل كل التجميعات التي تحسبها الواجهة اليوم بحلقات على كل الطلبات إلى **SQL `GROUP BY`** على الخادم، بروابط **قراءة فقط** مخزّنة بالكاش
(`ICachedQuery`، وسم `reports` + وسوم محددة، TTL قصير)، ولقطة عامة مجهولة الهوية لمحرك تقدير موعد التسليم (`EtaSnapshot`) بحيث **لا يخرج المخزون
ولا الطلبات ولا الأسعار ولا العملاء للعموم**. المساعد الذكي (`assistant-engine`) ومحرك ETA يبقيان **في المتصفح** ويقرآن هذه الروابط.
لا جداول عمل جديدة. يعتمد على: 02 (الإعدادات/lookups)، 03 (المنتجات، `cost_profiles`، BOMs)، 04 (العملاء)، 06 (الطلبات والدفعات)، 07 (المخزون)، 08 (الفحوص، المهام، المحطات).

## 2. الجداول
لا جداول. الاستعلامات تقرأ: `sales.orders` (`total`، `paid`، `due`، `door_count`، `status`، `stage`، `due_date`، `order_date`)، `sales.order_items`، `sales.order_payments` (`paid_on`, `amount`)،
`catalog.products` (`type`)، `catalog.cost_profiles`، `catalog.boms`، `crm.customers`، `inventory.stock_items`، `operations.{inspections, inspection_results, jobs, stations}`، `masterdata.{lookups, settings}`.
**التاريخ المرجعي** دائماً تاريخ الكويت: `today = IClock.Today` (00) يُمرَّر كمعامل `@today` (لا `now()` داخل SQL، حتى تعمل الساعة الوهمية بالاختبارات)؛ "تاريخ الطلب" = عمود `order_date` التجاري من 06 (تاريخ الكويت، يضبطه الخادم عند الإنشاء)، لا `created_at`.

### الفهارس
لا فهارس جديدة إلا واحداً يضيفه migration هذا الجزء على جدول 06:

| الفهرس | لماذا |
|---|---|
| `ix_orders_receivable` على `sales.orders (order_date) INCLUDE (customer_id, due)` `WHERE status <> 'cancelled' AND due > 0` | أعمار الذمم تقرأ الطلبات غير المسددة فقط (index-only scan)، وهي أقلية متناقصة |

ويعتمد على فهارس الأجزاء الأخرى (مذكورة للمراجعة): `orders (status, due_date)` الجزئي (متأخر/قريب الاستحقاق)، `orders (status, stage)` (عدّ المراحل، حمل الطابور)،
`orders (order_date DESC, order_no DESC)` (المبيعات الشهرية والفترات)، `order_payments (paid_on)` (التحصيل الشهري)، `stock_items` الجزئي للمنخفض و`material_key`،
`inspections (order_id, inspection_date, id)` (أول فحص)، `inspection_results (item_code) WHERE NOT pass` (باريتو)، `jobs (job_date)` و`jobs_open` (مؤشرات التوصيل).

### الكاش والأحداث
| الاستعلام | المفتاح | الوسوم | TTL |
|---|---|---|---|
| ملخص اللوحة | `rawaq:v1:insights:dashboard:{today}` | `reports`، `orders`، `stock` | 60 ث |
| المبيعات والتحصيل الشهري | `…:monthly:{end}:{months}` | `reports`، `orders` | 5 د |
| الأرباح (إحصاء + نوع + عميل) | `…:profit:{period}:{today}` | `reports`، `orders`، `master-data`، `products`، `cost-profiles` (التكاليف في 03) | 2 د |
| أعمار الذمم | `…:aging:{today}` | `reports`، `orders` | 2 د |
| مؤشرات الجودة + باريتو | `…:quality:{from}:{to}` | `reports`، `inspections`، `master-data` | 2 د |
| مؤشرات التوصيل | `…:delivery:{date}` | `reports`، `jobs` | 60 ث |
| `eta-snapshot` | `…:public:eta:{today}` | `eta` | 60 ث |
- لا أحداث SSE خاصة بهذا الجزء: الواجهة تعيد الطلب عند أحداث المواضيع الأساسية (`orders`، `stock`، `inspections`، `jobs`) التي تلمس هذه التقارير.
- كل كيان يلمس تقريراً يجب أن يُبطل `reports` في `CacheTags` (طلب، دفعة، عنصر طلب، صنف، فحص، مهمة، ملف تكلفة)، وكل ما يلمس اللقطة يُبطل `eta`
  (`StockItem`، `Order`، `Station`، `Bom`، `Settings`).
- مفتاح التاريخ في المفاتيح يضمن أن "اليوم" لا يبقى قديماً بعد منتصف الليل.

## 3. الصلاحيات
| الرابط | المفتاح |
|---|---|
| ملخص اللوحة، المبيعات الشهرية | `dashboard.view` |
| الأرباح، أعمار الذمم | `accounting.view` |
| مؤشرات الجودة وباريتو | `quality.view` |
| مؤشرات التوصيل | `delivery.view` |
| `eta-snapshot` | مجهول (`AllowAnonymous`) + حد معدل |

## 4. قواعد العمل (تعريفات الحساب — منقولة من الواجهة)
| # | القاعدة | الخطأ |
|---|---|---|
| R1 | **فعّال** = `status IN ('pending','in-progress')`؛ **متأخر** = فعّال و`due_date < today`؛ عدّ الحالات **متنافٍ**: المتأخر يُحسب `overdue` بدل حالته (`statusKey`) + `all` | — |
| R2 | عدّ المراحل = الطلبات الفعّالة لكل `stage` 0..5 (مصفوفة بطول 6 دائماً) | — |
| R3 | قريب الاستحقاق = فعّال و`today ≤ due_date ≤ today+7`، بترتيب الاستحقاق | — |
| R4 | المبيعات = `Σ total` للطلبات غير الملغاة؛ المحصّل = `Σ paid`؛ المتبقي = الفرق؛ نسبة التحصيل `round(collected/sales·100)` | — |
| R5 | الشهري: آخر N شهر (افتراضي 12، 1..36) تنتهي بشهر `end`؛ المبيعات حسب **شهر `order_date`** (غير ملغى)، التحصيل حسب **شهر الدفعة** (`paid_on`) لطلبات غير ملغاة؛ الأشهر الفارغة أصفار (`generate_series`) | — |
| R6 | تكلفة الوحدة = `(material_cost + labor_cost) × (1 + overhead_pct/100)` من `cost_profiles` | — |
| R7 | إحصاء الربح (`profitStats`): طلب غير ملغى **كل** أسطره لها ملف تكلفة ⇒ يُحتسب (`revenue += total`، `cost += Σ qty·unitCost`)؛ وإلا يُعدّ في `ordersMissingCost`؛ `marginPct = profit/revenue·100` | — |
| R8 | الربح حسب نوع الباب/العميل (`groupProfit`): الأسطر التي لمنتجها ملف تكلفة فقط؛ `revenue = Σ qty·unitPrice`؛ بترتيب الإيراد تنازلياً؛ العملاء أعلى 8 (`limit` 1..50) | — |
| R9 | الفترات: `month` (من أول الشهر)، `d30` (اليوم − 30)، `year` (أول السنة)، `all`؛ على `order_date` | `Insights.InvalidPeriod` (400) |
| R10 | أعمار الذمم: طلبات غير ملغاة بـ `due > 0.0005`؛ العمر = `today − order_date` (أيام، ≥0)؛ `b30 ≤ 30 < b60 ≤ 60 < b90`؛ صف لكل عميل + المجاميع؛ ترتيب `total` تنازلياً | — |
| R11 | FPY = نسبة الطلبات التي **أول** فحص لها (`DISTINCT ON (order_id) … ORDER BY inspection_date, id`) نتيجته `pass`، مقربة لعدد صحيح؛ مع `total/passes/reworks/rejects` | — |
| R12 | باريتو = عدد النتائج الفاشلة لكل بند فحص (حتى المعطّل) + `pct = round(count/max·100)`، تنازلياً | — |
| R13 | التوصيل: `today` = مهام اليوم، `week` = مهام الأسبوع (الأحد..السبت الذي يحوي التاريخ)، `failed` = كل الفاشلة، `open` = `planned`+`on-the-way` | — |
| R14 | **اللقطة العامة** لا تحتوي أي سعر أو تكلفة أو اسم عميل أو رقم طلب أو اسم صنف — مفاتيح المواد وأرقام مجمّعة فقط | — |
| R15 | `openOrdersLoad = round(Σ door_count × w(stage))` للطلبات الفعّالة، `w(0)=1`، `w(1)=0.5`، غير ذلك 0 (`QUEUE_WEIGHT_BY_STAGE`) | — |
| R16 | طاقة اللقطة لكل نوع محطة = `Σ doors_per_day` للمحطات الفعّالة من ذلك النوع؛ النوع الغائب يأخذ `DEFAULT_STATIONS` (cutting 14، assembly 10، finishing 12، packing 20) | — |
| R17 | دقائق الباب لكل مرحلة = متوسط دقائق العملية الموجبة في BOMs المنتجات الفعّالة (03)، مقرّبة؛ الغائب يأخذ `DEFAULT_MINUTES` (18، 40، 30، 12) | — |
| R18 | المبالغ في الردود `numeric` مقربة لـ 3 منازل، النسب لمنزلة واحدة | — |

## 5. الروابط
| الرابط | الصلاحية | الطلب | الرد |
|---|---|---|---|
| `GET /api/v1/insights/dashboard` | `dashboard.view` | — | `{ statusCounts:{all,pending,inProgress,completed,cancelled,overdue}, stageCounts:[6], revenue:{sales, collected, outstanding, collectedPct}, revenueMonth:{sales, collected}, salesByType:[{type, value, pct}], profit:ProfitStats, overdue:{count, top:[{orderId, orderNo, customerName, dueDate, lateDays, due, stage}]}, dueSoon:{count, top:[…]}, lowStock:{count, out, top:[{id, name, qty, minQty, unit, level}]}, nextDue:{orderId, orderNo}\|null }` |
| `GET /api/v1/insights/revenue/monthly` | `dashboard.view` | `?months=12&end=YYYY-MM` | `[{ month:"YYYY-MM", sales, collected }]` الأقدم أولاً |
| `GET /api/v1/insights/profit` | `accounting.view` | `?period=month\|d30\|year\|all&customerLimit=8` | `{ period, from, stats:{revenue, cost, profit, marginPct, ordersCosted, ordersMissingCost}, byType:[ProfitRow], byCustomer:[ProfitRow + customerName] }`؛ `ProfitRow = {key, qty, revenue, cost, profit, marginPct}` |
| `GET /api/v1/insights/receivables-aging` | `accounting.view` | — | `{ rows:[{customerId, customerName, b30, b60, b90, total}], totals:{b30, b60, b90, total} }` |
| `GET /api/v1/insights/quality` | `quality.view` | `?from&to` (اختياري، على `inspection_date`) | `{ kpis:{total, firstPassYield, rejects, reworks, passes}, pareto:[{itemCode, ar, en, category, count, pct}] }` |
| `GET /api/v1/insights/delivery` | `delivery.view` | `?date=today` | `{ today, week, failed, open, weekStart }` |
| `GET /api/v1/public/eta-snapshot` | مجهول | — | `{ today, stock:{materialKey: qty}, minStock:{materialKey: min}, openOrdersLoad, stations:{cutting, assembly, finishing, packing}, minutesPerDoor:{cutting, assembly, finishing, packing} }` |

ملاحظات:
- كل الروابط `GET` فقط، تعيد `ETag` (تجزئة الرد) وتدعم `If-None-Match` ⇒ `304`.
- `eta-snapshot`: حد المعدل العام لـ 00 (`public-read`)، ضغط Brotli، `Cache-Control: public, max-age=30`. الحقول الغائبة عن `EtaSnapshot` (`bomPerDoor`، `supplierLeadDays`، `defaultLeadDays`) تبقى ثوابت الواجهة (`defaultSnapshot(today, overrides)`).
  `stock` يأتي من `stock_items` الفعّالة ذات `material_key` (07)؛ المادة غير الموجودة لا تظهر = غير متتبَّعة (نفس معنى المحرك).
- `salesByType` يجمع `Σ qty·unitPrice` حسب `products.type` للطلبات غير الملغاة، ويرجع كل أنواع الأبواب الفعّالة (حتى الصفرية) بترتيب الـ lookup.
- `nextDue` = الطلب الفعّال الأقرب استحقاقاً (اللوحة تجلب تفاصيله من `GET /orders/{id}` لعارض 3D).
- آخر النشاطات في اللوحة تأتي من رابط النشاط في 04، لا من هنا.

**أشكال SQL (توجيه للتنفيذ، كلها `AsNoTracking`/SQL خام مُسقَط عبر `Database.SqlQuery<T>`):**
- عدّ الحالات: `SELECT CASE WHEN status IN ('pending','in-progress') AND due_date < @today THEN 'overdue' ELSE status END k, count(*) … GROUP BY 1`.
- الشهري: `generate_series(@start, @end, '1 month')` LEFT JOIN على تجميعَي `date_trunc('month', order_date)` و`date_trunc('month', paid_on)`.
- الأرباح: CTE `uc` لتكلفة الوحدة، CTE `lines` (طلب × عنصر × منتج LEFT JOIN `uc`)، ثم `bool_and(unit_cost IS NOT NULL)` لكل طلب للإحصاء و`GROUP BY type` / `GROUP BY customer_id` للتجميعات.
- الأعمار: `SUM(due) FILTER (WHERE age <= 30)` … على `ix_orders_receivable`.
- FPY: `DISTINCT ON (order_id)` على `ix_inspections_order_date`؛ باريتو: `GROUP BY item_code` على الفهرس الجزئي + JOIN lookups للتسميات.

## 6. البيانات الأولية
لا شيء — كل الأرقام مشتقة من بذور الأجزاء 03–08.

## 7. سيناريوهات القبول
- **S9.1** على بذرة التطوير، `insights/dashboard` يطابق نتائج دوال الواجهة (`statusCounts`، `stageCounts`، `dueWithin(7)`، `overdueOrders`، `profitStats`) على نفس البيانات (اختبار مقارنة بقيم متوقعة مثبّتة).
- **S9.2** طلب ملغى لا يدخل المبيعات ولا الشهري ولا الأرباح ولا الذمم، ودفعاته لا تدخل التحصيل.
- **S9.3** الشهري يعيد 12 نقطة بالضبط حتى للأشهر الفارغة، وآخر نقطة شهر `end`.
- **S9.4** دفعة بتاريخ (`paid_on`) شهر لاحق لطلب `order_date` تبعه الشهر الماضي ⇒ المبيعات في شهر `order_date` والتحصيل في شهر الدفعة.
- **S9.5** طلب فيه منتج بلا ملف تكلفة ⇒ `ordersMissingCost` يزيد، والطلب خارج الإحصاء، لكن أسطره المكلفة تدخل `byType`.
- **S9.6** `period=foo` ⇒ 400.
- **S9.7** طلب عمره 45 يوماً ومتبقي 100 ⇒ في `b60` لعميله، ومسدد بالكامل ⇒ غير ظاهر.
- **S9.8** FPY على بذرة الجودة: الطلب 5 (أول فحص rework) والطلب 9 (أول فحص reject) والطلب 12 (أول فحص rework) و16 (rework) يخفضون النسبة: `5/9 = 56%`.
- **S9.9** باريتو: `surf-clean` و`hw-hinges` على رأس القائمة (عدد 2 لكل منهما) و`pct=100`.
- **S9.10** `insights/delivery` يعدّ الأسبوع من الأحد، و`open` يشمل `on-the-way`.
- **S9.11** `eta-snapshot` بدون توكن ⇒ 200؛ الرد لا يحتوي أي من: `cost`، `price`، `name`، `customer`، `ORD-` (فحص نصي).
- **S9.12** `eta-snapshot`: `stock.film_walnut = 0`، `minStock.profile_grey = 500` على البذرة؛ k11–k13 غائبة.
- **S9.13** `openOrdersLoad` = مجموع أبواب المرحلة 0 + نصف أبواب المرحلة 1 مقرّباً.
- **S9.14** تعطيل محطة التجميع ⇒ `stations.assembly = 10` (الافتراضي).
- **S9.15** طلبان `If-None-Match` بنفس الـ ETag ⇒ `304`.
- **S9.16** كاش: GET اللوحة ← إضافة دفعة (06) ← GET يعيد `collected` الجديد؛ ترحيل حركة مخزون ← `eta-snapshot` يتغيّر (إبطال `eta`).
- **S9.17** إبطال عبر نسختين: نسختا API على نفس Redis، تغيير على الأولى ⇒ الثانية تعيد القيمة الجديدة (backplane).
- **S9.18** ستون طلباً متزامناً على `eta-snapshot` عند انتهاء الكاش ⇒ استعلام قاعدة واحد (single-flight).

## 8. قرارات
**قرّرها المالك:** التجميعات SQL على الخادم ومخزّنة تحت `reports`؛ `eta-snapshot` عامة ومعقّمة بحيث المخزون والطلبات لا تخرج للعموم؛ المساعد يبقى في المتصفح.

**أخذتها أنا (صحّحني):**
- **أعمار الذمم حسب عمر الطلب منذ `order_date`** (تاريخ الطلب التجاري، كما في الواجهة)، لا حسب تاريخ الاستحقاق.
- طاقة اللقطة لكل نوع = **مجموع** المحطات المتوازية من النوع نفسه، بينما الحمل في 08 يأخذ أبطأ محطة منفردة — تعريفان كما في المصدرين.
- `minutesPerDoor` من متوسط BOMs بدل الثوابت؛ `bomPerDoor` ومهل الموردين تبقى ثوابت الواجهة (لا مصدر لها في الخادم بعد).
- الأرباح والذمم تحت `accounting.view`، بينما ربح اللوحة يظهر لـ `dashboard.view` (كما اليوم في الواجهة).
- الفهرس `ix_orders_receivable` يُضاف بـ migration هذا الجزء على جدول 06.
- TTL قصير (60 ث–5 د) فوق الإبطال بالوسوم، لأن "اليوم" والعمر يتغيران مع الوقت دون كتابة.

## 9. خارج النطاق
قائمة الأرباح والخسائر المحاسبية الكاملة (قيود، مصاريف عامة)، تصدير التقارير PDF/Excel، المقارنة بين فترات، تنبؤات، منطق المساعد الذكي ومحرك ETA (في المتصفح)، تقارير تحليلات الموقع (الجزء 10).

## 10. انحرافات/تفاصيل أثناء التنفيذ (المسلَّم، 2026-12-07)
- **SQL الخام:** عقد `IRawSql` بالتطبيق (`QueryAsync<T>(sql, parameters)`) والتنفيذ بالبنية التحتية فوق `Database.SqlQueryRaw` (فبيمر على خط أوامر EF، و`SqlCounter` بيشوفه). بسبب اتفاقية الأسماء snake_case لازم **أسماء الأعمدة المستعارة بالـ SQL تكون snake_case للخاصية** (`AS orders_missing_cost` ⇒ `OrdersMissingCost`)؛ المعاملات موضعية `{0}` `{1}`.
- **«اليوم» بمفتاح الكاش:** سجلات الاستعلام (`GetDashboardQuery(Today)` …) بتاخد `Today` من `IClock` بالـ endpoint، فمفتاح `ICachedQuery` ثابت بالسجل نفسه وبيتغيّر مع تاريخ الكويت. `insights/delivery?date=` بيحط التاريخ المطلوب مكان اليوم (ويحسب الأسبوع منه).
- **وسوم إضافية:** اللوحة بتاخد `master-data` كمان (ترتيب وتفعيل أنواع الأبواب)، والجودة `master-data` (تسميات بنود الفحص). **`Product` صار بيبطّل `eta`** (متوسط دقائق الـ BOM بيحسب المنتجات الفعّالة فقط).
- **تعريفات حسمتها:** `revenueMonth` = مبيعات شهر الكويت الحالي حسب `order_date` وتحصيل نفس الشهر حسب `paid_on` (آخر نقطة بالرسم الشهري)؛ `salesByType.pct` نسبة صحيحة من مجموع الأنواع **الفعّالة** فقط؛ `overdue.top` و`dueSoon.top` خمسة طلبات (حسب الاستحقاق ثم الرقم)، و`lateDays` بالقريب = 0؛ `lowStock.top` ستة أصناف (الناقد `out` أولاً ثم الاسم)؛ `nextDue` متل `nextDeliveryOrders` بالواجهة: طلب فعّال **قبل التسليم** (مرحلة < 4)، الأقرب استحقاقاً من اليوم وطالع، وإلا أحدث متأخر؛ التعادل برقم الطلب.
- **الأرباح:** `from` بالرد = أول يوم محسوب (`null` لـ `all`)؛ لوحة الربح بالـ dashboard دايماً `all`؛ `byCustomer[].key` معرّف العميل uuid والاسم بـ `customerName`؛ `qty` عدد صحيح طويل. مفتاح الكاش فيه `period` و`customerLimit` و`today`.
- **الجودة:** الفترة بتضيّق «أول فحص لكل طلب» كمان (الفحص الأول **ضمن الفترة**)؛ `from > to` ⇒ 400 على الحقل `to` (التحقق)؛ تسميات باريتو من بند الفحص المكاش (`IMasterDataReader`) مش من JOIN، والبند المحذوف من القائمة يظهر برمزه. بدون فترة باريتو بيقرأ الفهرس الجزئي `ix_inspection_results_failed` بدون JOIN.
- **الأخطاء:** `Insights.InvalidPeriod` (400) بس؛ باقي الفلاتر (`months`، `end`، `customerLimit`، `from/to`) بالتحقق العادي ⇒ 400 على الحقل.
- **الردود:** كل تقرير `ETag` من تجزئة المحتوى (`"h-…"`) و`304` مع `If-None-Match`، و`Cache-Control: private, no-cache` (لقطة التقدير `public, max-age=30`). `stock`/`minStock` بالقيم كما هي (`numeric(14,3)`)، و`stations` بمجموع الفعّالة، و`minutesPerDoor` بمتوسط الدقائق الموجبة مقرّباً.
- **الفهرس:** `ix_orders_receivable` على `sales.orders (order_date) INCLUDE (customer_id, due) WHERE status <> 'cancelled' AND due > 0` بـ migration `Insights`؛ اختبار EXPLAIN بـ 60,000 طلب بيثبت إنو أعمار الذمم بتقرأه.
- **الاختبارات:** المتوقع بكل سيناريو بيجي من نسخة C# مستقلة من دوال الواجهة (`InsightsApi`: `profitStats`، `groupProfit`، `receivablesAging`، `monthlyRevenue`، `statusCounts`…) على صفوف مقروءة مباشرة من القاعدة؛ واختبار إنو عدد جمل SQL لكل تقرير ثابت مهما كبر عدد الطلبات (لا حلقات على الصفوف).
- **إضافة من الجزء 11 (2026-12-07):** المساعد الذكي انتقل للخادم (Claude، [11-assistant.md](11-assistant.md)) بدل «المساعد بالمتصفح»؛ محرك ETA بيضل بالمتصفح. وانضاف لهالجزء رابطين قراءة: `GET /insights/sales?from&to&groupBy&limit` (`GetSalesQuery`، `dashboard.view`) و`from`/`to` على `GET /insights/profit` (`period=custom`، حتى 731 يوماً، وإلا 400 `Insights.InvalidRange`).
