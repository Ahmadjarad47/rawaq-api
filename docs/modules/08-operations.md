# الجزء 08: العمليات — الإنتاج والجودة والتوصيل والتركيب — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **مُسلَّم**.
> المرجع من الواجهة: `domain/production/production.ts`، `domain/quality/quality.ts`، `domain/delivery/delivery.ts`، `features/admin/{production,quality,delivery}/*`، `data/mock/{production,quality,delivery}.seed.ts`.

## 1. الهدف
تشغيل أرضية المصنع بعد الطلب: محطات الإنتاج وطاقتها، حمل المحطات وتقدير انتهاء كل طلب بالطابور (منقول حرفياً من `production.ts`
مع أيام العمل من الإعدادات)، فحوصات الجودة التي تنقل الطلب لمرحلته التالية (`stageAfter`)، وفرق التوصيل/التركيب ومهامها التي تنقل
الطلب عند الإنجاز (`stageForStatus`). **كل تغيير لمرحلة الطلب يمر بخدمة مراحل الطلب من الجزء 06 وبنفس المعاملة**.
يعتمد على: 00، 01، 02 (الإعدادات: أيام العمل؛ lookups `check-item`/`defect-category`/`door-type`)، 03 (نوع باب المنتج)، 04 (`IActivityLog`)، 06 (`IOrderStageService`، الطلبات).
يعتمد عليه: 09 (مؤشرات الجودة والتوصيل، طاقة المحطات في `eta-snapshot`).

## 2. الجداول (schema `operations`)

### `stations`
| العمود | النوع | قيود |
|---|---|---|
| `id` | uuid | PK |
| `name` | text | NOT NULL 1..80؛ `name_en` text NULL ≤80 |
| `kind` | text | `CHECK (kind IN ('cutting','assembly','finishing','packing'))` |
| `doors_per_day` | integer | `CHECK (doors_per_day BETWEEN 1 AND 1000)` |
| `active` | boolean | NOT NULL DEFAULT true |
| `sort_order` | smallint | NOT NULL (ترتيب العرض: قص ← تعبئة) |
| ختم + `xmin` | | |

### `inspections` + `inspection_results`
| `inspections` | النوع | قيود |
|---|---|---|
| `id` | uuid | PK |
| `order_id` | uuid | FK → `sales.orders` RESTRICT |
| `inspection_date` | date | NOT NULL |
| `inspector` | text | NOT NULL 1..80 (نص حر) |
| `outcome` | text | `CHECK (outcome IN ('pass','rework','reject'))` |
| `defects_count` | smallint | `CHECK (defects_count >= 0)` — يحسبه الـ aggregate = عدد النتائج الفاشلة |
| `stage_before`، `stage_after` | smallint | مرحلة الطلب قبل/بعد (للتتبع) |
| `notes` | text NULL | ≤500 |
| `created_at/by`، `xmin` | | |

`inspection_results(inspection_id FK CASCADE, item_code text, item_kind text, pass boolean NOT NULL, note text NULL ≤200, position smallint)` — PK `(inspection_id, item_code)`؛
`item_code` كود lookup نوع `check-item` بنمط العمود المثبّت (02): `item_kind text NOT NULL DEFAULT 'check-item' CHECK (item_kind = 'check-item')` + FK مركّب (`item_kind`,`item_code`) → `masterdata.lookups(kind, code)` RESTRICT.

### `teams` + `team_members`
| `teams` | النوع | قيود |
|---|---|---|
| `id` | uuid | PK |
| `name` / `name_en` | text / text NULL | 1..80 |
| `kind` | text | `CHECK (kind IN ('delivery','installation'))` |
| `active` | boolean | DEFAULT true |
| ختم + `xmin` | | |

`team_members(team_id FK CASCADE, position smallint, name text 1..80)` — PK `(team_id, position)`؛ أسماء حرة (ليست مستخدمين). تُستبدل كلها عند PUT الفريق.

### `jobs`
| العمود | النوع | قيود |
|---|---|---|
| `id` | uuid | PK |
| `order_id` | uuid | FK → `sales.orders` RESTRICT |
| `kind` | text | `CHECK (kind IN ('delivery','installation'))` = نوع الفريق |
| `team_id` | uuid | FK → `teams` RESTRICT |
| `job_date` | date | NOT NULL |
| `time_window` | text | `CHECK (time_window IN ('am','pm'))` (JSON: `window`) |
| `status` | text | `CHECK (status IN ('planned','on-the-way','done','failed'))` |
| `address` | text | NOT NULL 1..200 (افتراضياً `site` الطلب) |
| `notes` | text NULL | ≤300 |
| `completed_at` | timestamptz NULL | يُضبط عند `done` |
| ختم + `xmin` | | |

### الفهارس
| الفهرس | لماذا |
|---|---|
| `ix_stations_active` على `(kind)` `WHERE active` | الطاقة (أبطأ محطة) وطاقة كل نوع لـ `eta-snapshot` |
| `ix_inspections_order_date` على `(order_id, inspection_date, id)` | سجل فحوصات الطلب، عدد الرفض للطلب، و**أول فحص لكل طلب** (`DISTINCT ON`) لمؤشر FPY في 09 |
| `ix_inspections_date` على `(inspection_date DESC, id DESC)` | السجل بالأحدث أولاً بالترقيم وفلتر الفترة |
| `ix_inspection_results_failed` على `(item_code)` `WHERE NOT pass` | باريتو العيوب (09) يقرأ الفاشل فقط |
| `ix_inspection_results_item` على `(item_kind, item_code)` | عدّاد `IUsageCounter<LookupRef>` لـ `check-item` وفحص RESTRICT قبل حذف البند (02) |
| `ix_jobs_date` على `(job_date)` | عرض الأسبوع ومؤشرات اليوم/الأسبوع |
| `ix_jobs_team_date` على `(team_id, job_date)` | شبكة الفريق × اليوم (`jobsFor`) + فحص RESTRICT عند حذف فريق |
| `ix_jobs_order_kind_status` على `(order_id, kind, status)` | `readyToSchedule` (anti-join) ومهام الطلب |
| `ux_jobs_live_per_order_kind` UNIQUE على `(order_id, kind)` `WHERE status <> 'failed'` | **يفرض القاعدة**: مهمة حيّة واحدة فقط لكل (طلب، نوع)؛ الفاشلة لا تحجز |
| `ix_jobs_open` على `(job_date)` `WHERE status IN ('planned','on-the-way')` | مؤشر "مفتوحة" وقائمة اليوم للفرق |

### الكاش والأحداث
| الكيان | الوسوم (`CacheTags`) | موضوع SSE |
|---|---|---|
| `Station` | `stations`، `stations:{id}`، `eta`، `reports` | `stations` |
| `Inspection` | `inspections`، `inspections:{id}`، `reports` | `inspections` |
| `Team` | `teams`، `teams:{id}` | `teams` |
| `Job` | `jobs`، `jobs:{id}`، `reports` | `jobs` |
| (أثر جانبي) `Order` | يبطله ChangeMap تبع 06 (لأن `IOrderStageService` بيعدّل كيان `Order` بنفس الحفظ): `orders`، `orders:{id}`، `customers`، `customers:{customerId}`، `reports`، `eta` | `orders` |

**عدّادات الاستعمال اللي بيسجّلها هالجزء (آلية 00 الوحيدة):** `IUsageCounter<Order>` بمصدرين `inspections` (`ix_inspections_order_date`) و`jobs` (`ix_jobs_order_kind_status`) لـ R15 بالجزء 06؛
`IUsageCounter<LookupRef>` لـ `check-item` (`ix_inspection_results_item`) لـ R6 بالجزء 02؛ `IUsageCounter<Team>` مصدر `jobs` (`ix_jobs_team_date`) لـ R13 هون.
- `production/load` و`production/queue`: `ICachedQuery`، مفتاح فيه تاريخ اليوم (الكويت) والمعاملات، وسوم `stations` + `orders` + `master-data`، TTL 60 ث.
- `quality/checklist`: وسوم `master-data` + `orders:{id}` + `public-catalog`؛ `quality/queue` و`jobs/ready-to-schedule`: `orders` + (`inspections` | `jobs`).

## 3. الصلاحيات
| المفتاح | يسمح بـ |
|---|---|
| `production.view` | المحطات، الحمل، الطابور |
| `production.create/edit/delete` | إدارة المحطات |
| `quality.view` | السجل، الطابور، قائمة الفحص |
| `quality.create` | تسجيل فحص (وما يتبعه من نقل مرحلة) |
| `delivery.view` | الفرق، المهام، جاهز للجدولة |
| `delivery.create` | إنشاء مهمة؛ إنشاء فريق |
| `delivery.edit` | تعديل مهمة وتغيير حالتها؛ تعديل فريق |
| `delivery.delete` | حذف مهمة/فريق |

## 4. قواعد العمل
| # | القاعدة | الخطأ (HTTP) |
|---|---|---|
| R1 | **التقويم:** أيام العمل من `settings.production.workingDays` (02، أرقام 0=الأحد…6=السبت؛ الافتراضي الأحد–الخميس). خدمة نطاق نقية `WorkCalendar` (`IsWorkDay`، `FirstWorkDay`، `AddWorkDays`، `WorkDays(from,n)`) يستخدمها الحمل والطابور. اليوم = تاريخ الكويت (`Asia/Kuwait`) | — |
| R2 | **الطاقة اليومية** = أصغر `doors_per_day` بين المحطات الفعّالة (أبطأ محطة)؛ لا محطات فعّالة ⇒ 0 | — |
| R3 | **طلبات على الأرضية** = `status IN ('pending','in-progress') AND stage IN (0,1)` (قياس/إنتاج)؛ التقدم `round(min(stage,5)/5·100)` | — |
| R4 | **الحمل** (`stationLoad`): أبواب كل طلب تُوزَّع بالتساوي على أيام العمل من أول يوم عمل حتى `due_date` (حد 120 يوم؛ المتأخر كله في اليوم الأول)؛ لكل محطة ويوم: `planned` (منزلة عشرية واحدة)، `capacity` (0 للمعطلة)، `over = planned > capacity`، `pct = min(100, round(planned/capacity·100))` (أو 100 إذا لا طاقة ويوجد حمل) | — |
| R5 | **الطابور** (`queueEta`): ترتيب `due_date` ثم `id`؛ تراكم الأبواب عبر الطاقة: `startDay = floor(cum/cap)`، `endDay = max(0, ceil((cum+doors)/cap) − 1)`، التواريخ = `AddWorkDays(first, n)`، `lateByDays = max(0, eta − due)` بالأيام التقويمية. طاقة 0 ⇒ كل التواريخ = أول يوم عمل | — |
| R6 | `doors_per_day` بين 1 و1000؛ حذف محطة مسموح (لا مراجع لها) | `Station.InvalidCapacity` (400) |
| R7 | **قائمة الفحص** (`checklistFor`): مفاتيح = أنواع أبواب منتجات الطلب ∪ مادة كل نوع (`door-type.material`)؛ البنود الفعّالة من lookup `check-item` التي `types` فارغة أو تتقاطع مع المفاتيح، بترتيب الـ lookup | — |
| R8 | تسجيل الفحص يتطلب طلباً فعّالاً في مرحلة الجودة (`stage = 2`) | `Inspection.OrderNotInQuality` (409) |
| R9 | النتائج: ≥1، بدون تكرار `itemCode`، كل رمز بند فحص موجود (FK) | `Inspection.NoResults` (400) / `Inspection.UnknownItem` (400) |
| R10 | `defects_count` = عدد `pass=false` (لا يُقبل من العميل)؛ `outcome` اختياري — غيابه ⇒ `suggestOutcome`: 0 ⇒ `pass`، 1–2 ⇒ `rework`، أكثر ⇒ `reject` | — |
| R11 | بعد الحفظ وبنفس المعاملة: `IOrderStageService` ينقل الطلب إلى `stageAfter(outcome)`: `pass`⇒3، `rework`⇒1، `reject`⇒2 (يبقى)؛ يُسجَّل `stage_before/after` وسطر نشاط `quality` | — |
| R12 | الفحص **غير قابل للتعديل أو الحذف** بعد التسجيل (التصحيح بفحص جديد) | — (لا روابط) |
| R13 | الفريق: ≥1 عضو؛ حذف فريق له مهام ⇒ ممنوع (يُعطَّل) عبر `IUsageCounter<Team>` مع `usage[{source:'jobs', n}]` | `Team.NoMembers` (400) / `Team.InUse` (409) |
| R14 | إنشاء مهمة: الفريق فعّال؛ `kind` = نوع الفريق (إن أُرسل مختلفاً ⇒ خطأ)؛ الطلب فعّال وفي مرحلة الجدولة `scheduleStage`: توصيل ⇒ 3، تركيب ⇒ 4 | `Job.KindMismatch` (400) / `Job.OrderNotReady` (409) |
| R15 | مهمة حيّة واحدة (غير `failed`) لكل (طلب، نوع) — يفرضها الفهرس الفريد؛ السباق ⇒ 409 | `Job.AlreadyScheduled` (409) |
| R16 | تاريخ المهمة ليس جمعة ولا سبت (عطلة الكويت) | `Job.Weekend` (422) |
| R17 | انتقالات الحالة: `planned⇄on-the-way`، `planned/on-the-way → done/failed`، `failed → planned` (إعادة جدولة، تخضع لـ R15)، `done` نهائية | `Job.InvalidTransition` (409) |
| R18 | عند `done` وبنفس المعاملة: `stageForStatus` — إذا `stage < completionStage` (توصيل ⇒ 4، تركيب ⇒ 5) يُنقل الطلب عبر `IOrderStageService` (المرحلة 5 تُكمل الطلب حسب `withStage`)؛ `completed_at = now`؛ نشاط `stage`. عند `failed` نشاط `delivery` فقط | — |
| R19 | لا تغيير حالة على مهمة طلبها ملغى (إلا `failed`) | `Job.OrderCancelled` (409) |
| R20 | تعديل المهمة (فريق، تاريخ، فترة، عنوان، ملاحظات) لغير `done` فقط؛ الحذف لـ `planned`/`failed` فقط | `Job.NotEditable` / `Job.NotDeletable` (409) |
| R21 | `RecordInspection` و`ChangeJobStatus` و`CreateJob` تنفّذ `ITransactionalCommand`؛ خدمة المراحل تقفل صف الطلب (مسؤولية 06) فلا يلزم `If-Match` على الطلب | — |

## 5. الروابط
| الرابط | الصلاحية | الطلب | الرد | ملاحظات |
|---|---|---|---|---|
| `GET /api/v1/stations` | `production.view` | — | `[StationResponse]` (+`version`) مرتبة بـ `sort_order` | |
| `GET /api/v1/stations/{id}` | `production.view` | — | + `ETag` | |
| `POST /api/v1/stations` | `production.create` | `{ name, nameEn?, kind, doorsPerDay, active, sortOrder? }` | 201 | |
| `PUT /api/v1/stations/{id}` | `production.edit` | نفسه | 200 | `If-Match` |
| `DELETE /api/v1/stations/{id}` | `production.delete` | — | 204 | `If-Match` |
| `GET /api/v1/production/load` | `production.view` | `?from=اليوم&days=14` (1..60) | `{ capacity, days:[date], stations:[{ station, days:[{date, planned, capacity, over, pct}] }] }` | R1–R4 |
| `GET /api/v1/production/queue` | `production.view` | — | `{ capacity, firstWorkDay, rows:[{orderId, orderNo, customerName, doors, dueDate, startDate, etaDate, lateByDays, progress, stage}] }` | R5 |
| `GET /api/v1/quality/queue` | `quality.view` | — | `[{orderId, orderNo, customerName, doors, dueDate, rejects}]` | طلبات فعّالة `stage=2` بترتيب الاستحقاق |
| `GET /api/v1/quality/checklist` | `quality.view` | `?orderId=` | `[{code, ar, en, category}]` | R7 |
| `GET /api/v1/inspections` | `quality.view` | `?orderId&outcome&from&to&include=results&page` | `PagedList<InspectionListItem>` | الأحدث أولاً |
| `GET /api/v1/inspections/{id}` | `quality.view` | — | `InspectionResponse` (نتائج مع تسميات البنود حتى المعطّلة) + `ETag` | |
| `POST /api/v1/inspections` | `quality.create` | `{ orderId, date?, inspector, outcome?, notes?, results:[{itemCode, pass, note?}] }` | 201 `{ inspection, order:{id, stage, status, version} }` | R8–R11 |
| `GET /api/v1/teams` | `delivery.view` | `?kind&active` | `[TeamResponse]` (`members: string[]`) | |
| `POST /api/v1/teams` / `PUT …/{id}` / `DELETE …/{id}` | `delivery.create` / `edit` / `delete` | `{ name, nameEn?, kind, members[], active }` | 201/200/204 | `If-Match` للتعديل والحذف، R13 |
| `GET /api/v1/jobs` | `delivery.view` | `?week=YYYY-MM-DD` (أي يوم ⇒ الأحد..السبت) أو `?from&to` (≤62 يوم)، `&teamId&status&orderId` | `[JobResponse]` (+`orderNo`, `customerName`, `version`) مرتبة بالتاريخ ثم الفترة | الأسبوع يبدأ الأحد |
| `GET /api/v1/jobs/{id}` | `delivery.view` | — | + `ETag` | |
| `GET /api/v1/jobs/ready-to-schedule` | `delivery.view` | — | `[{orderId, orderNo, customerName, site, dueDate, stage, kind}]` | `readyToSchedule`: فعّال، stage 3⇒`delivery` / 4⇒`installation`، بلا مهمة حيّة من نفس النوع (anti-join على الفهرس الفريد)، بترتيب الاستحقاق |
| `POST /api/v1/jobs` | `delivery.create` | `{ orderId, teamId, kind?, date, window, address?, notes? }` | 201 | R14–R16، الحالة `planned` |
| `PUT /api/v1/jobs/{id}` | `delivery.edit` | `{ teamId, date, window, address, notes? }` | 200 | `If-Match`، R16، R20 |
| `POST /api/v1/jobs/{id}/status` | `delivery.edit` | `{ status }` | 200 `{ job, order?:{id, stage, status, version} }` | `If-Match`، R17–R19 |
| `DELETE /api/v1/jobs/{id}` | `delivery.delete` | — | 204 | `If-Match`، R20 |

**تنفيذ الحمل والطابور:** استعلام واحد مُسقَط (`id, order_no, customer_name, due_date, door_count, stage` من `sales.orders` على الفهرس الجزئي لـ 06) + المحطات + الإعدادات، ثم خدمة نطاق نقية `ProductionPlanner` (منقولة من `production.ts` مع اختبارات وحدة مطابقة لحالات الواجهة). الحساب تسلسلي فلا يُكتب بـ SQL.

## 6. البيانات الأولية
- **دائماً:** المحطات الأربع من `seedStations()` (القص 18، التجميع 14، التشطيب 12، التعبئة 20) — خط الإنتاج لازم للتقديرات، وتُعدَّل من الواجهة.
- **للتطوير فقط:** الفرق `tm1..tm4` بأعضائها؛ المهام `j1..j10` (تواريخ نسبية لليوم مع تخطي الجمعة/السبت، ومربوطة بطلبات 06 حسب `order_no`، و`on_the_way` ⇒ `on-the-way`)؛
  الفحوصات `qi1..qi12` بنتائجها من `quality.seed.ts` (رموز بنود 02).
  البذرة تُدخَل مباشرة بدون تطبيق آثار المراحل (مراحل الطلبات تأتي من بذرة 06).

## 7. سيناريوهات القبول
- **S8.1** تعطيل محطة التشطيب (12) ⇒ `capacity` في `load` و`queue` = 14.
- **S8.2** الطابور على البذرة يطابق `queueEta` في الواجهة لنفس اليوم (اختبار مقارنة بالقيم المتوقعة).
- **S8.3** تغيير `workingDays` في الإعدادات إلى الأحد–الأربعاء ⇒ `load` لا يعرض الخميس، والكاش أُبطل (`master-data`).
- **S8.4** طلب متأخر ⇒ كل أبوابه في اليوم الأول من `load`.
- **S8.5** `POST /stations` بـ `doorsPerDay=0` ⇒ 400.
- **S8.6** `quality/checklist` لطلب كله PVC ⇒ البنود العامة + `pvc-*` فقط؛ تعطيل بند ⇒ يختفي.
- **S8.7** فحص بلا `outcome` و3 نتائج فاشلة ⇒ `reject`، `defectsCount=3`، الطلب يبقى في المرحلة 2.
- **S8.8** فحص `pass` ⇒ الطلب إلى المرحلة 3 بنفس المعاملة، أحداث SSE `inspections` و`orders`، وسطر نشاط.
- **S8.9** فحص `rework` ⇒ الطلب إلى المرحلة 1 و`status` يبقى `in-progress`.
- **S8.10** فحص لطلب في المرحلة 0 ⇒ 409 ولا فحص محفوظ.
- **S8.11** فشل خدمة المراحل (مثلاً طلب ملغى) ⇒ لا فحص محفوظ (تراجع المعاملة كاملة).
- **S8.12** `ready-to-schedule` على البذرة: لا يظهر طلب له مهمة حيّة؛ يظهر طلب في المرحلة 3 فشلت مهمته الوحيدة.
- **S8.13** مهمتا توصيل لنفس الطلب ⇒ الثانية 409 `Job.AlreadyScheduled` (حتى لو متزامنتين).
- **S8.14** مهمة يوم جمعة ⇒ 422؛ فريق تركيب لمهمة `delivery` ⇒ 400.
- **S8.15** `done` لمهمة توصيل طلب في المرحلة 3 ⇒ الطلب 4؛ `done` تركيب ⇒ 5 و`status=completed`.
- **S8.16** `done` لمهمة توصيل طلب في المرحلة 4 ⇒ لا تغيير مرحلة (`stageForStatus = null`).
- **S8.17** `done → planned` ⇒ 409؛ `failed → planned` ⇒ 200 إذا لا مهمة حيّة أخرى.
- **S8.18** `jobs?week=2026-12-09` (أربعاء) ⇒ النطاق 2026-12-06 (أحد) .. 2026-12-12.
- **S8.19** حذف فريق له مهام ⇒ 409؛ حذف مهمة `done` ⇒ 409.
- **S8.20** GET `production/queue` مخزّن ← تغيير مرحلة طلب في 06 ← GET يعكس التغيير.

## 8. قرارات
**قرّرها المالك:** آثار مراحل الطلب من الفحص والمهام بنفس المعاملة عبر خدمة 06؛ أيام العمل من الإعدادات (02)؛ المفتش وأعضاء الفرق نص حر؛ الأسبوع يبدأ الأحد والعطلة جمعة/سبت.

**أخذتها أنا (صحّحني):**
- **الفحص غير قابل للتعديل/الحذف** حتى تبقى المؤشرات وتاريخ المراحل صادقة.
- الفحص يُقبل فقط في المرحلة 2 (الواجهة تعرض طابور المرحلة 2 فقط).
- النتائج لا تُلزم بتغطية كامل القائمة (القائمة قد تتغير بين الفتح والحفظ)؛ تُرفض الرموز غير الموجودة فقط.
- **فهرس فريد جزئي** يفرض "مهمة حيّة واحدة لكل طلب ونوع" بدل فحص تطبيقي فقط.
- `done` نهائية (منع إرجاع المرحلة تلقائياً)؛ التصحيح بتغيير مرحلة الطلب يدوياً في 06.
- منع الجمعة/السبت للمهام بشكل صارم (R16)؛ أيام العمل للمصنع (R1) قابلة للضبط، بينما عطلة التوصيل ثابتة كما في الواجهة.
- قيم الحالة kebab: `on_the_way` في الواجهة ⇒ `on-the-way` في الـ API (تحويل في طبقة الربط بالواجهة). حقل JSON `window` يبقى كما هو (العمود `time_window`).
- إدارة الفرق بصلاحيات `delivery.*` (لا شاشة لها بعد في الواجهة).
- `stage` عدد صحيح 0..5 كما في 06 (measure…installed).

## 9. خارج النطاق
مؤشرات الجودة والتوصيل وباريتو (الجزء 09)، جدولة تلقائية للفرق، تتبع موقع الفريق، توقيع العميل وصور الإنجاز، ساعات العمل لكل محطة (نستخدم أبواب/يوم فقط)، العطل الرسمية.

## 10. انحرافات/تفاصيل أثناء التنفيذ (المسلَّم، 2026-12-07)
- **تقويم العمل:** `WorkCalendar.AddWorkDays` و`WorkDays` بيستعملوا أيام العمل من الإعدادات (R1) بكل مكان، بينما `addWorkDays` بالواجهة بيتخطّى الجمعة والسبت دايماً. الأيام الافتراضية (أحد–خميس) بتعطي نفس الأرقام؛ وبـ S8.3 (أحد–أربعاء) بالتحديد الواجهة القديمة كانت بتعرض الخميس بالتقدير.
- **ترتيب الطابور عند تساوي الاستحقاق:** برقم الطلب (`order_no`) مش بـ `id` (uuid)، لأن `id` الطلب بالواجهة هو الرقم نفسه، فالنتيجة بتطابق `queueEta`.
- **R8 والطلب الملغى:** الطلب الملغى مش فعّال، فالفحص عليه `409 Inspection.OrderNotInQuality` (مش فشل خدمة المراحل)؛ S8.11 بيتحقق بحالة الملغى: ما بينحفظ فحص ولا حدث ولا نشاط. رفض خدمة المراحل اللي بعده (طلب اختفى) بيرجّع الخطأ وبيتراجع كل شي لأن الأمر `ITransactionalCommand`.
- **القفل:** `RecordInspection` و`CreateJob` و`ChangeJobStatus` بتاخد قفل الطلب (`IDbLocks`، مفتاح `order:{id}` نفسه اللي بياخده `OrderStageService`) قبل ما تقرا المرحلة، فطلبين متزامنين لنفس الطلب بيتسلسلوا (S8.13 والفحصين المتزامنين: واحد 201 والتاني 409). الفهرس الفريد الجزئي `ux_jobs_live_per_order_kind` بيضل الحارس الأخير (وبالسباق الشاذ بيطلع `Conflict.Duplicate` 409 العام).
- **ردود التعديل:** `POST /inspections` ← 201 `{ inspection, order:{id, stage, status, version} }` مع `ETag` الفحص و`Location`. `POST /jobs/{id}/status` ← 200 `{ job, order }` حيث `order` فقط لما تتغير مرحلة الطلب (وإلا `null`)؛ `ETag` المهمة.
- **إضافات للواجهة:** `GET /teams/{id}` (لـ `Location` الإنشاء)؛ `GET /inspections?include=results` (نتائج كل فحص بنفس شكل التفاصيل باستعلام واحد إضافي للصفحة، بدون قراءة لكل فحص، لأن الواجهة بتحسب باريتو العيوب من النتائج لحد ما يجي 09)؛ قيمة غير معروفة لـ `include` ← 400 على الحقل `include`. `sortOrder` للمحطة من 0 إلى 1000.
- **أخطاء زيادة عن الجدول:** `Station.NameInvalid` و`KindInvalid` و`SortOrderInvalid` (400)؛ `Team.NameInvalid` و`KindInvalid` و`MemberInvalid` (400) و`Team.KindLocked` (409: فريق له مهام ما بيغيّر نوعه)؛ `Inspection.DuplicateItem` و`InspectorInvalid` و`NotesInvalid` و`DateInvalid` و`OutcomeInvalid` (400) و`Inspection.OrderNotFound` (422)؛ `Job.TeamNotFound` و`TeamInactive` و`OrderNotFound` (422) و`Job.DateInvalid` و`WindowInvalid` و`StatusInvalid` و`AddressInvalid` و`NotesInvalid` (400). تاريخ الفحص الافتراضي اليوم ولا يتجاوزه.
- **التحقق:** كل أخطاء الجسم ذات الرمز الخاص (`Station.InvalidCapacity`، `Inspection.NoResults`، `Job.Weekend`…) بتطلع من الدومين؛ الـ FluentValidation بس لغياب الحقول المطلوبة (`orderId`، `teamId`، `date`، `window`، `status`) والفلاتر.
- **المهام:** `GET /jobs` بدون `week` ولا `from/to` ← الأسبوع الحالي (الكويت)؛ `week` مع `from/to` أو أحدهما فقط أو فترة أطول من 62 يوماً (شاملة الطرفين) ← 400. التخزين المؤقت للقوائم 5 دقائق (المحطات، الفرق، الفحوصات، المهام، جاهز للجدولة، طابور الجودة) بوسوم المواصفة، والحمل والطابور 60 ثانية.
- **البذرة:** المحطات الأربع بكل بيئة (لما الجدول فاضي، فحذف كل المحطات بيرجعها عند إعادة التشغيل)؛ الفرق والمهام والفحوصات للتطوير فقط، كل مجموعة لما جدولها فاضي. أيام المهام اللي بتقع جمعة/سبت بتنتقل لأقرب يوم عمل (أمام لليوم وما بعده، وخلف للماضي)؛ المهام `done` بتاخد `completed_at` ولا تُطبَّق آثار المراحل (مراحل الطلبات من بذرة 06).
- **الأدوار:** `production.*` و`quality.*` و`delivery.*` مفاتيح الصلاحيات موجودة من 01؛ هالجزء بس سمّاها بثوابت `Permissions`.
- **تنظيف الاختبارات:** حذف طلب بالاختبارات القديمة (`DELETE FROM sales.orders`) صار يمسح `operations.jobs` و`operations.inspections` أولاً (فهي RESTRICT)؛ `ResetOrdersAsync` و`ResetCrmAsync` و`ResetMasterDataAsync` بيعيدوا بذرة العمليات، و`ReseedOperationsAsync` بيعيدها كاملة.
