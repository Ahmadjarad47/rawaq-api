# مواصفات أجزاء رواق (Rawaq backend) — الفهرس

> خط الإنتاج والمراحل: [`../MODULE-PIPELINE.md`](../MODULE-PIPELINE.md). كل جزء ملف مستقل؛ هالملف بيجمع **العقود المشتركة** اللي بتعتمد عليها أكتر من مواصفة.
> إذا تعارض شي هون مع مواصفة جزء، **مواصفة الجزء المالك** هي المرجع ولازم الاتنين يتصلّحوا سوا.

## 1. الأجزاء
| # | الجزء | الملف | schema | الحالة |
|---|---|---|---|---|
| 00 | الأساس | [00-foundation.md](00-foundation.md) | `public` (audit)، `outbox`، `numbering` | مُسلَّم |
| 01 | الهوية والدخول والصلاحيات | [01-identity.md](01-identity.md) | `identity` | مُسلَّم |
| 02 | البيانات الأساسية | [02-master-data.md](02-master-data.md) | `masterdata` | مُسلَّم |
| 03 | الكتالوج (منتجات، تكاليف، BOM) | [03-catalog.md](03-catalog.md) | `catalog` | مُسلَّم |
| 04 | العملاء وجهات الاتصال والنشاط | [04-crm.md](04-crm.md) | `crm` | مُسلَّم |
| 05 | عروض الأسعار | [05-quotes.md](05-quotes.md) | `sales` | مُسلَّم (مع التحويل لطلب `convert`) |
| 06 | الطلبات | [06-orders.md](06-orders.md) | `sales` | مُسلَّم |
| 07 | المخزون والسندات والمشتريات | [07-inventory.md](07-inventory.md) | `inventory` | مُسلَّم |
| 08 | العمليات (إنتاج، جودة، توصيل) | [08-operations.md](08-operations.md) | `operations` | مُسلَّم |
| 09 | المؤشرات والتقارير و`eta-snapshot` | [09-insights.md](09-insights.md) | — (قراءة فقط) | مُسلَّم |
| 10 | تحليلات الموقع الحيّة | [10-analytics.md](10-analytics.md) | `analytics` | مُسلَّم |
| 11 | مساعد الإدارة الذكي (Claude) | [11-assistant.md](11-assistant.md) | `assistant` | مبني — بانتظار التسليم (المفتاح لاحقاً) |
| 12 | بيانات التخطيط لمحرك موعد التسليم | [12-planning.md](12-planning.md) | — (تعديلات على `masterdata` و`inventory` و`catalog`) | مُسلَّم |
| 13 | المستندات المصمّمة (فاتورة وإيصال PDF، وExcel) | [13-documents.md](13-documents.md) | — (تعديلات على `sales` و`masterdata`) | مُسلَّم |
| 14 | البحث الشامل ولوحة الأوامر (Ctrl+K) | [14-search.md](14-search.md) | — (فهارس trigram وتطبيع البحث) | مُسلَّم |
| 15 | رفع الملفات والصور والتوقيعات | [15-files.md](15-files.md) | `files` (+ إعدادات `masterdata`) | مُسلَّم |
| 16 | شاشة الفرق، تقويم التوصيل والتركيب، وبطاقة الشغل QR | [16-teams-calendar.md](16-teams-calendar.md) | `operations` (`holidays` + أعمدة `teams`/`team_members`) | مُسلَّم |
| 17 | تطبيق الفني (PWA): مهامي وزياراتي، حالة المهمة، الملاحظات، القياس بدون نت | [17-technician-app.md](17-technician-app.md) | `operations` (`field_notes`، `tech_requests`) | مُسلَّم |
| 18 | التنبيهات والرسائل وملخص الصبح | [18-messaging.md](18-messaging.md) | `messaging` (+ إعدادات `masterdata`) | مُسلَّم |
| 19 | الضمان والصيانة وستيكر QR على كل باب | [19-aftersales.md](19-aftersales.md) | `aftersales` | مُسلَّم |
| 20 | حسابات المقاولين والمشاريع الكبيرة | [20-projects.md](20-projects.md) | `sales` | مُسلَّم |
| 21 | القياس الميداني (Site survey) | [21-site-survey.md](21-site-survey.md) | `operations` | مُسلَّم |
| 22 | متابعة عروض الأسعار (الصلاحية، التذكير، سبب الخسارة) | [22-quote-followup.md](22-quote-followup.md) | `sales` (تعديلات) | مُسلَّم |
| 23 | تنبيه الهامش (Margin watch) | [23-margin-watch.md](23-margin-watch.md) | `inventory` (`cost_changes`) + قراءة | مُسلَّم |
| 24 | أداء الفرق والعمولة | [24-team-performance.md](24-team-performance.md) | `operations` (أعمدة `jobs`) + قراءة | مُسلَّم |
| 25 | التقييم بعد التركيب وآراء العملاء بالموقع | [25-reviews.md](25-reviews.md) | `aftersales` | مُسلَّم |
| 26 | النسخ الاحتياطي والمراقبة | [26-backups-monitoring.md](26-backups-monitoring.md) | `ops` | مُسلَّم |
| 27 | صفحة تتبّع الطلب للعميل (رابط سري، بحث برقم الطلب والهاتف، رسائل المراحل) | [27-order-tracking.md](27-order-tracking.md) | `sales` (`orders.tracking_token`، `order_stage_events`) + إعدادات `masterdata` | مُسلَّم |
| 28 | صور موديلات الأبواب لكل لون ومجسّم 3D اختياري، والتخزين على MinIO | [28-product-media.md](28-product-media.md) | `catalog` (`product_media`) + نقل ملفات 15 لـ S3 | مُسلَّم |

> الأجزاء 14–17 محجوزة للخارطة السابقة (البحث، الرفع والتوقيع، الفرق وتقويم التركيب وبطاقة الشغل QR، وPWA الفني) وما انكتبت مواصفاتها لسا. ملاحظة صلاحيات: الوحدة الجديدة الوحيدة بالأجزاء 18–26 هي `aftersales` (19 و25)، والباقي بيمشي على مفاتيح موجودة (ميزانية البتات).

ترتيب البناء 00 → 10. استثناءين مقصودين: **تحويل العرض لطلب** (`POST /quotes/{id}/convert` وFK `quotes.order_id`) بينبنى بآخر 06؛
و**FK `bom_lines.stock_item_id`** + `IStockItemReader` الحقيقي + بنود BOM التجريبية بينبنوا مع 07.

## 2. عقود مشتركة / Cross-part contracts

### 2.1 خدمات التطبيق المشتركة
| العقد | المالك | مين بيستعمله | الملخص |
|---|---|---|---|
| `IClock` | 00 | الكل | `UtcNow` (لحظة UTC) و`Today` (`DateOnly` بتوقيت `Asia/Kuwait`). "اليوم" بأي قاعدة أو SQL بيجي منه كمعامل `@today` |
| `IActivityLog` | 04 | 05، 06، 07، 08 | `Write(kind, text, subject?)` بيضيف سطر نشاط بنفس معاملة المستدعي (بدون `SaveChanges`). الأنواع: `order`، `stage`، `payment`، `quote`، `customer`، `stock`، `production`، `quality`، `delivery` |
| `IUsageCounter<T>` | 00 (العقد)، أول استعمال 02 | الكل | **الآلية الوحيدة للحذف المحمي** (ما في `I*DeleteGuard`). عدّادات متعددة؛ المجموع > 0 → `<X>.InUse` 409 + `usage[{source,n}]` + اقتراح التعطيل؛ FK `RESTRICT` بيحمي من السباق |
| `IOrderStageService` | 06 | 08 (وأي جزء بيحرّك مرحلة) | `MoveAsync(orderId, targetStage)` → `StageMove`؛ بيقفل صف الطلب، بيطبّق `withStage`، بيكتب نشاط `stage`، **بدون `SaveChanges`** (المستدعي `ITransactionalCommand`) |
| `ICustomerOrderStats` | 04 (العقد + أصفار)، 06 (التطبيق) | قائمة العملاء وإحصائياتهم | مزوّد إحصائيات (مش حارس): `IQueryable<CustomerOrderTotals(CustomerId, Orders, Total, Paid)>` |
| `IStockItemReader` | 03 (العقد + `UnavailableStockItemReader`)، 07 (`StockItemReader` الحقيقي) | 03 (R13، تكلفة الـ BOM) | `IsAvailable`، `GetAsync(ids) → {id,name,unit,cost,active}[]` |
| `IMasterDataReader` | 02 | 05، 08، 09 | قراءة مكاشة للإعدادات والـ lookups (tag `master-data`) |
| `INotifier` | 18 | 19، 22، 23، 25 | `NotifyAsync(NotificationDraft)` بيضيف تنبيه داخلي (موجّه لصلاحية أو مستخدم) بمعاملة المستدعي بدون `SaveChanges`؛ نفس `DedupeKey` ← ما بيضيف شي |
| `ICustomerMessenger` | 18 | 19، 22، 25 | `QueueAsync(CustomerMessageDraft)` بيرندر قالب ويضيف رسالة صادرة لعميل بمعاملة المستدعي؛ القناة الافتراضية يدوية (رابط `wa.me`) |
| `IMessageTemplateSource` | 18 | 19، 22، 23، 25 | كل جزء بيسجّل قوالبه (`TemplateDefinition`)؛ عند الإقلاع بينضاف الناقص بس |
| `IDailyTask` | 18 | 19، 22، 23، 25 | مهمة يومية idempotent بيشغّلها `DailyTaskRunner` مرة باليوم (`RunAsync(day, ct)`) |
| `IDigestSection` | 18 | 22 (بيبدّل قسم «عروض جديدة») | قسم من ملخص الصبح (`BuildAsync(day, ct)` ← `DigestBlock?`) |
| `IOrderStageObserver` | 06 (أدخله 19) | 19، 25، 27 | `OnStageChangedAsync(Order, StageMove, ct)` بعد تغيّر المرحلة فعلاً، بنفس معاملة `IOrderStageService`، بدون `SaveChanges` |
| `IServiceTicketStats` | 19 | 24 | `ForTeamsAsync(from, to, ct)` ← `TeamServiceStats(TeamId, InstalledUnits, Tickets, InWarrantyTickets)` |
| `IReviewStats` | 25 | 24 | `ForTeamsAsync(from, to, ct)` ← `TeamReviewStats(TeamId, Count, Average)`: متوسط التقييم لكل فريق تركيب |
| `IOrderCreatedObserver` | 27 | 27 (رسالة رابط التتبّع) | `OnOrderCreatedAsync(Order, ct)` بيناديه إنشاء الطلب وتحويل العرض (05) بعد `db.Orders.Add`، بنفس المعاملة وبدون `SaveChanges`؛ العميل ممكن يكون جديد بنفس المعاملة (اقرأ `Local` أول) |
| `IJobScheduleObserver` | 27 | 27 (رسالة موعد التوصيل/التركيب) | `OnJobScheduledAsync(Job, ct)` بيناديه إنشاء وتعديل المهمة (08) قبل الحفظ، بنفس المعاملة وبدون `SaveChanges`؛ بينادى مع كل تعديل فلازم يكون idempotent (dedupe) |
| `IPublicSiteLinks.Track` | 27 | 27 | `{BaseUrl}/track/{token}` (إضافة على عقد 19) |
| `ITechnicianTeams` | 16 | 17 | `TeamIdsAsync(userId, ct)` ← معرّفات الفرق **الفعّالة** اللي المستخدم عضو فيها (`team_members.user_id`). مهام الفني = `jobs.team_id` منها، وزياراته = `service_tickets` (`scheduled`/`done`) `team_id` منها |
| `IPublicSiteLinks.TechJob(jobId)` | 16 (على عقد 19) | 16، 17 | `{PublicSite:BaseUrl}/tech/jobs/{jobId}`: رابط QR بطاقة الشغل؛ 17 بيخدم المسار بعد الدخول |
| `ISearchSource` | 14 | 14 (وأي جزء بيضيف مجموعة للبحث الشامل) | مجموعة وحدة من `GET /search`: `Type` (اسم المجموعة)، `Permission` (مفتاح العرض)، `Order`، `FindAsync(SearchTerms, take, ct)` ← `SearchHit[]` مرتّبة (مطابق، يبدأ، يحتوي)؛ تسجيلات متعددة `Scoped` |
| `IAttachments` | 15 | 17 (وأي جزء بيرفق ملف) | `ListAsync(owner)`، `CountAsync(owner, kind?)`، `HasSignatureAsync(owner, role)`، `AttachAsync(AttachmentUpload)` ← `AttachmentInfo`. `AttachmentOwner(Type, Id)`؛ **بدون فحص صلاحية** (المستدعي بيفحص صلاحية الصاحب)؛ `AttachAsync` بيفحص النوع والحجم والعدد وبيعالج الصورة وبيكتب الملف وبيعمل `SaveChanges` لحاله |
| `IFileStore` | 15 | 15 (وأي ملف تاني) | `SaveAsync(key, bytes, type)`، `OpenReadAsync(key)`، `DeleteAsync(key)`؛ قرص محلي افتراضياً (`Files:Local:Root`)، S3 بـ `Files:Provider = s3`؛ المفاتيح من السيرفر بس |
| `IJobCompletionCheck` | 15 (العقد بـ 08) | 08 (`ChangeJobStatus`)، 17 (عبره) | `CheckAsync(Job, ct)` ← `Result`: كل المسجّلين بينسألوا قبل ما المهمة تصير `done` بنفس المعاملة؛ 15 بيسجّل شرط توقيع العميل (`Job.SignatureRequired` 409) |
| ترويسة `Idempotency-Key` (`TechKeys`) | 17 | 17 (كتابات `/tech/*`) | uuid اختياري على كل كتابة بتطبيق الفني: نفس المفتاح لنفس المستخدم والعملية والهدف ← 200 بالحالة الحالية + `Idempotent-Replay: true` بدون تكرار؛ لشي تاني ← 409 `Tech.KeyReused`؛ بينحفظ بـ `operations.tech_requests` بنفس معاملة الكتابة 30 يوم (`tech-requests-cleanup`) |

**عدّادات الاستعمال المسجّلة:**
| الهدف | المصدر (الجزء) |
|---|---|
| `IUsageCounter<LookupRef>` (`LookupRef = (kind, code)`) | `check-items` و`site-projects` (02)، `products` (03: نوع، عائلة، ألوان)، `customers` (04)، `orders` (06: لون البند)، `stock-items` (07)، `inspections` (08: بند فحص) |
| `IUsageCounter<Product>` | `orders` (06، `order_items.product_id`) |
| `IUsageCounter<Customer>` | `orders` (06)، `attachments` (15) |
| `IUsageCounter<Order>` | `vouchers` (07)، `inspections`، `jobs` (08)، `attachments` (15) |
| `IUsageCounter<StockItem>` | `stock-moves`، `voucher-lines`، `po-lines`، `bom-lines` (07؛ الأخير على فهرس 03 `bom_lines(stock_item_id)`) |
| `IUsageCounter<Team>` | `jobs` (08) |
| `IUsageCounter<ContractProject>` | `orders` (20)، `attachments` (15) |

### 2.2 الكاش: `ChangeMap` / `CacheTags`
- **كل جزء بيملك `ChangeMap` تبعه** (`IChangeMap`، تسجيلات متعددة). كل سجل إله tag `<topic>:<id>`؛ تعديل الابن بيلمس الأب.
- الإبطال بعد الـ commit فقط؛ الكتابة خارج الـ ChangeTracker (`ExecuteUpdate`/COPY/التلخيص) بتبطّل صراحة.
- الخرائط عبر الأجزاء (الجدول الكامل بـ 00 §4.3):

| الكيان | tags |
|---|---|
| `Order` (+ `OrderItem`، `OrderPayment`) | `orders`، `orders:{id}`، `customers`، `customers:{customerId}`، `reports`، `eta` |
| `StockItem` | `stock`، `stock:{id}`، `boms`، `cost-profiles`، `eta`، `reports` |
| `Station` | `stations`، `eta`، `reports` |
| `Bom` | `boms`، `cost-profiles`، `eta` |
| `Settings` | `settings`، `master-data`، `eta` |
| `Inspection` | `inspections`، `reports` (+ `orders`… عبر `IOrderStageService`) |
| `Job` | `jobs`، `reports` (+ `orders`… عبر `IOrderStageService`) |
| `CostProfile` | `cost-profiles`، `reports` |
| `Quote` | `quotes` |
| `daily_stats` | `analytics` (صريح) |

- **tags مشتقة** (بدون أحداث SSE): `master-data`، `public-catalog`، `reports`، `eta`، `analytics`.
- مفاتيح الكاش: `rawaq:v1:{area}:{query}:{hash(params)}`؛ الاستعلام اللي بيعتمد على "اليوم" بيحط `{today}` بالمفتاح.

### 2.3 الأحداث (outbox → `rawaq:events` → SSE)
- **شكل `ChangeNotification`** (حمولة `outbox.messages`): `{topic, id, action: created|updated|deleted, version, at, actorId, targetUserId?, data?}`؛ `outbox.messages.id` (UUIDv7) = `eventId`.
- **أنواع أحداث SSE** على `GET /api/v1/events/stream`:
  `change` `{eventId,topic,id,action,version,at}`، `activity` `{…,data}`، `session-revoked` `{sessionId|null}`، `reset` `{}`، `ping` `{}` (كل 15 ث). أول رسالة `retry: 3000`.
- إعادة التشغيل: ترويسة `Last-Event-ID` أو معامل `lastEventId`. معرّف مقصوص/مشوّه أو فوات > 1000 حدث → `reset`.
- **topic → صلاحية البث:** `users`/`roles`/`sessions` → `users.view`؛ `lookups`/`settings`/`site-projects`/`products` → أي مسجّل؛ `cost-profiles` → `accounting.view`؛
  `boms` → `bom.view`؛ `customers` → `customers.view`؛ `contacts` → `contacts.view`؛ `activities` → `dashboard.view`؛ `quotes` → `quotes.view`؛ `orders` → `orders.view`؛
  `stock`/`stock-moves` → `stock.view`؛ `vouchers` → `vouchers.view`؛ `purchase-orders` → `purchasing.view`؛ `stations` → `production.view`؛ `inspections` → `quality.view`؛ `teams`/`jobs`/`holidays` (16) → `delivery.view`؛ `files` (15) → أي مسجّل، و`id` الحدث = **صاحب** المرفقات (طلب، مهمة…) مش المرفق.
- بث تحليلات الموقع (`GET /api/v1/analytics/stream`، الجزء 10) **مستقل** عن الـ outbox وبعقده الخاص (`snapshot`، `hit`، `pulse`).

### 2.4 تذاكر SSE
- `POST /api/v1/events/ticket` (Bearer) بجسم اختياري `{scope}` → `{ticket, expiresIn: 60}`؛ استعمال واحد (`GETDEL`).
- `scope`: `events` (افتراضي) لـ `/events/stream`، `analytics` لـ `/analytics/stream` (بيحتاج كمان `dashboard.view`).
- البثّين بياخدوا `?ticket=`. مفقودة/منتهية/مستعملة/scope غلط → **`Sse.TicketInvalid` 401**. العميل بيجيب تذكرة جديدة لكل إعادة اتصال.

### 2.5 الترقيم البشري (`numbering.counters(scope, year, value)`)
| scope | year | الصيغة | الجزء |
|---|---|---|---|
| `quote` | 0 | `Q-NNNN` | 05 |
| `order` | سنة `order_date` | `ORD-YYYY-NNNNN` | 06 |
| `voucher` | 0 | `ISS-NNNN` | 07 |
| `purchase-order` | 0 | `PO-NNNN` | 07 |
بنفس معاملة الإنشاء، بدون فجوات عند rollback؛ الأرقام بتكبر بعد الحد (`Q-10000`).

### 2.6 سياسات تحديد المعدل (لكل IP حقيقي)
| السياسة | النوع | الافتراضي | لمين |
|---|---|---|---|
| `login` | fixed window | 10/د | `/auth/login`، `/auth/change-password` |
| `public-write` | token bucket | 10 رموز، +10/د | `POST /public/*` (ما عدا الزيارات) |
| `public-read` | sliding window | 300/د | `GET /public/*`، `/auth/refresh`، `/events/ticket` |
| `analytics-ingest` | fixed window | 60/د | `POST /public/analytics/hits` |
الرفض 429 problem+json عربي مع `Retry-After` (`RateLimit.Exceeded`).

### 2.7 ملاحظات ربط الواجهة (SPA mapping)
- **الـ enums بالـ API kebab-case**، الواجهة بتحوّل بطبقة الربط:
  - حالة الطلب `in_progress` → `in-progress`؛ حالة المهمة `on_the_way` → `on-the-way`؛ نوع النشاط `pay` → `payment`.
  - **أنواع الـ lookups** (`kind`، ومفاتيح الحزمة العامة): `door-type`، `door-family`، `door-color`، `accessory`، `customer-type`، `stock-category`، `defect-category`، `check-item`، `sector`
    ⇄ `LookupKind` بالواجهة (`doorType`، `doorFamily`، `doorColor`، `accessory`، `customerType`، `stockCategory`، `defectCategory`، `checkItem`، `sector`).
  - قيم بتضل حرفية: `material` (`PVC`/`WPVC`)، `material_key` (`profile_white`…)، ومفاتيح عقد التحليلات.
- الإشارة للـ lookup بالـ **code** (مش uuid)؛ بالقاعدة نمط العمود المثبّت `<x>_kind` + FK مركّب (02).
- الأدوار بـ uuid + `code`؛ الواجهة بتعتمد `role.system`/`code==='owner'` بدل `id==='owner'` (01).
- الطلب بيرجّع `orderDate` (تاريخ تجاري) بدل `createdAt` القديم؛ `createdAt` بباقي الكيانات لحظة UTC.
- `version` (xmin) بكل عنصر قائمة؛ التعديل بـ `If-Match`.

### 2.8 اتفاقيات الروابط
- كل شي تحت `/api/v1`، Bearer افتراضياً؛ المجهول صريح تحت `/api/v1/public/*` و`/auth/login|refresh` و`/health*`.
- أسماء الموارد kebab-case جمع (`/purchase-orders`، `/cost-profiles`، `/stock-moves`)؛ الـ JSON camelCase؛ التواريخ `yyyy-MM-dd`، اللحظات ISO-8601 `Z`، المال `numeric(12,3)`.
- الأفعال على الحالة `POST /{resource}/{id}/{verb}` (`cancel`، `reopen`، `issue`، `send`، `receive`، `convert`، `suspend`…) أو `PATCH /{id}/{field}` لحقل واحد (`stage`، `status`).
- القوائم: `PagedList<T> {items,page,pageSize,total}`، `page` من 1، `pageSize` 50 (≤200، الأكبر بينقص)، `sort=field` و`-field` للتنازلي من قائمة بيضاء.
- السجلات المتزايدة: `CursorPage<T> {items,nextCursor,hasMore}` بـ `?after=&limit=` على `(at DESC, id DESC)` (التدقيق، النشاط، حركات المخزون، الزيارات).
- التزامن: `ETag: "xmin"`؛ بدون `If-Match` → 428، مشوّه → 400، قديم → 412. العامة: ETag من hash المحتوى و304.
- الأخطاء: problem+json عربي `{title, detail, code, traceId, status}`؛ الأكواد `<Area>.<Reason>` (`Order.Cancelled`، `Sse.TicketInvalid`…)؛ الحذف المحمي `<X>.InUse` + `usage`.
- التصدير: `GET /{resource}/export` → `text/csv` UTF-8 مع BOM، بصلاحية `<module>.export`.
> خط الإنتاج والمراحل: [`../MODULE-PIPELINE.md`](../MODULE-PIPELINE.md). كل جزء ملف مستقل؛ هالملف بيجمع **العقود المشتركة** اللي بتعتمد عليها أكتر من مواصفة.
# مواصفات أجزاء رواق (Rawaq backend) — الفهرس