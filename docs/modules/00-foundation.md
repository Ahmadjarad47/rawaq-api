# الجزء 00: الأساس — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **مُعتمدة مسبقاً من صاحب المشروع (2026-12-06)**، البناء متواصل بدون توقف بين الأجزاء.
> المرجع: الخطة `now-we-need-to-dreamy-thimble.md`، المهارتين `clean-backend-dotnet` و`backend-module-pipeline`، والمرجع التنفيذي `D:\aboSobhy\erp101-backend`.
> الاختبارات: `tests/Rawaq.IntegrationTests/Foundation` (كيان تجريبي داخل مشروع الاختبارات فقط). الأمثلة: `docs/http/00-foundation.http`.

## 1. الهدف
بنية مشتركة لكل الأجزاء 01–10: طبقات Clean Architecture، سلسلة Mediator، كاش FusionCache بطبقتين مع إبطال بالـ tags بعد الـ commit،
صندوق صادر (outbox) دائم يغذّي Redis Stream، وبث SSE للتغييرات مع إعادة التشغيل بعد الانقطاع، الترقيم البشري، الصحة، تحديد المعدل،
الضغط، التزامن بـ ETag، الترقيم بالمؤشر (keyset)، وكتالوج الأخطاء. **ما في جداول عمل**؛ الجداول هون بنية تحتية فقط.
كل الأجزاء بتعتمد على هالجزء، وكل جزء بيضيف بس: جداوله، `ChangeMap` تبعه (topic + tags)، وروابطه.

## 2. هيكل الحل
| المسار | المحتوى |
|---|---|
| `src/Rawaq.Domain` | `Entity` (UUIDv7 + `Version`=xmin)، `AuditableEntity`، `Result`/`Error`، `IDomainEvent`، الكيانات حسب المجال `<Module>/` |
| `src/Rawaq.Application` | عقود CQRS، السلوكيات، `ICacheService`، `ICachedQuery`، `ITransactionalCommand`، `IUnitOfWork`، `IDbLocks`، `INumberAllocator`، `IAuditTrail`، `IEventPublisher`، `IClock`، `IUsageCounter<T>`، `PagedList<T>`، `CursorPage<T>`، `Features/<Module>/<Resource>/{Commands,Queries,Common}` |
| `src/Rawaq.Infrastructure` | `ApplicationDbContext` (scoped، مش pooled: انظر القرارات)، الإعدادات حسب المجال، الـ interceptors، FusionCache، Outbox، `EventStreamBroker`، Redis، الأمان، الـ seed، المهام الخلفية |
| `src/Rawaq.Api` | Minimal API (`IEndpoint` تحت `/api/v1`)، `Result`→problem+json عربي، ETag، Rate limiting، Brotli، Scalar على `/docs` |
| `tests/Rawaq.{Domain.UnitTests,ArchitectureTests,IntegrationTests}` | قواعد المجال، اتجاه الطبقات + اتفاقية المجلدات، تكامل على Testcontainers (Postgres 17، Redis 7) |
| `tests/perf` | سكربتات k6 (القراءات المكاشة، قائمة الطلبات، تفرّع SSE) |
| `docker-compose.yml` | `postgres:17` (55432)، `redis:7` (6379، `appendonly yes` حتى الـ stream يضل بعد إعادة التشغيل)، `seq` (5341/8081)، `api` (`5055:8080`) |

- المنفذ بالتطوير **`http://localhost:5055`** (مع `dotnet run` ومع compose) حتى `proxy.conf.json` بالواجهة يشتغل بدون تعديل.
- `Schemas.cs`: `identity`، `public` (audit_log)، `outbox`، `numbering`، `masterdata`، `catalog`، `crm`، `sales`، `inventory`، `operations`، `analytics`. أسماء snake_case (EFCore.NamingConventions).
- أول migration (`Foundation`) بينشئ: `public.audit_log`، `outbox.messages`، `numbering.counters`، والإضافة `pg_trgm` (بيستعملها الجزء 04).
- الوقت: `IClock` (Application، تطبيقه فوق `TimeProvider` المُحقن) فيه `UtcNow` (`DateTimeOffset`، للّحظات `timestamptz` بـ UTC) و`Today` (`DateOnly` **بتوقيت `Asia/Kuwait`**).
  كل تاريخ تجاري (`date`) و"اليوم" بكل الأجزاء بيجي من `IClock.Today`، وبينبعت لـ SQL كمعامل (`@today`)، مش `now()` جوّا الاستعلام. الاختبارات بتستعمل `FakeTimeProvider`.
- JSON: camelCase، الـ enums kebab-case، `DateOnly` = `yyyy-MM-dd`، اللحظات ISO-8601 بـ `Z`، المال `decimal` (`numeric(12,3)`، تقريب `AwayFromZero` لـ 3 خانات).

## 3. الجداول
### `public.audit_log` (يكتبه الخادم فقط، ما بينعدّل ولا بينحذف)
| العمود | النوع | ملاحظات |
|---|---|---|
| `id` | uuid PK | UUIDv7 |
| `at` | timestamptz | |
| `category` | text CHECK (`security`,`data`) | `security` = أحداث صريحة (دخول، صلاحيات…)؛ `data` = من الـ interceptor لكل كيان `IAuditable` |
| `action` | text | مثل `user.create`، `login.failed`؛ لصفوف `data`: `<entity>.insert/update/delete` |
| `actor_id` | uuid NULL | بدون FK (المستخدم ممكن يتأرشف)؛ NULL للمجهول والنظام |
| `actor_name` | text NULL | لقطة الاسم وقت الحدث |
| `entity`، `entity_id` | text NULL، uuid NULL | الجدول مع الـ schema |
| `target`، `details` | text | نص للعرض (≤ 200 / ≤ 1000) |
| `before`، `after` | jsonb NULL | الحقول السرية مستثناة (`.ExcludeFromAudit()`) |
| `ip` | inet NULL | |
| `trace_id` | text NULL | |

### `outbox.messages`
| العمود | النوع | ملاحظات |
|---|---|---|
| `id` | uuid PK | UUIDv7، وهو `eventId` بالحمولة (للتكرار الآمن) |
| `type` | text CHECK (`change`,`activity`,`session-revoked`) | |
| `payload` | jsonb | `ChangeNotification {topic,id,action,version,at,actorId,targetUserId?,data?}`؛ `action` ∈ `created`\|`updated`\|`deleted` |
| `occurred_at` | timestamptz | |
| `processed_at` | timestamptz NULL | |
| `attempts` | int DEFAULT 0 | |
| `error` | text NULL | آخر خطأ نشر |

### `numbering.counters`
`scope text`، `year smallint` (0 = تسلسل غير سنوي)، `value bigint CHECK (value > 0)`، **PK (`scope`,`year`)**.
الصيغ (مسجّلة بالكود، كل جزء بيضيف صيغته): `order` → `ORD-YYYY-NNNNN` (سنوي)، `quote` → `Q-NNNN`، `purchase-order` → `PO-NNNN`، `voucher` → `ISS-NNNN`.

### الفهارس
| الجدول | الفهرس | السبب |
|---|---|---|
| `audit_log` | `(at DESC, id DESC)` | الترقيم بالمؤشر للسجل كله |
| `audit_log` | `(actor_id, at DESC)` | فلتر "مين عمل" |
| `audit_log` | `(category, at DESC)`، `(action, at DESC)` | فلتر النوع/الفئة (تبويب الأمان بيطلب `security` بس) |
| `audit_log` | `(entity, entity_id, at DESC) WHERE entity IS NOT NULL` | تاريخ سجل واحد |
| `outbox.messages` | جزئي `(occurred_at, id) WHERE processed_at IS NULL` | المعالج بيلقط الدفعة الجاية بدون مسح الجدول |
| `outbox.messages` | BRIN `(occurred_at)` | التنظيف الليلي للصفوف المعالجة الأقدم من 7 أيام |
| `numbering.counters` | PK فقط | قفل صف واحد لكل تسلسل |

## 4. البنية المشتركة (اللي لازم يلتزم فيها كل جزء)
### 4.1 سلسلة Mediator (من الخارج للداخل)
`Logging` → `Validation` (FluentValidation عربي، 400 مع خطأ لكل حقل) → **`Transaction`** (للأوامر `ITransactionalCommand` فقط: `IUnitOfWork.InTransactionAsync`
داخل `ExecutionStrategy` تبع Npgsql، ReadCommitted، فشل `Result` = rollback) → **`QueryCaching`** (للاستعلامات `ICachedQuery`).
- `IDbLocks.AcquireAsync(key)` = `pg_advisory_xact_lock(hashtext(key))` للقواعد اللي بدها تسلسل (مثل "آخر مالك نشط").
- **كل `SaveChanges` بيصير جوّا معاملة**: إذا ما في معاملة محيطة، الـ UnitOfWork بيفتح وحدة. هيك صفوف الـ outbox بتنكتب بعد حفظ الكيانات وقبل الـ commit، و`version` بالحدث هو الـ xmin الجديد.

### 4.2 الكاش (FusionCache)
- `ICacheService`: `GetOrSetAsync<T>(key, factory, tags, duration, ct)`، `RemoveByTagAsync(tag | tags)`، `RemoveAsync(key)`. بيحلّ محل `RedisCacheService` القديم.
- `ICachedQuery<T> { CacheKey; Tags; Duration }`. النتيجة الناجحة بس بتنكاش. **الاستعلامات اللي فيها بحث حر `q` ما بتنكاش** (نسبة إصابة واطية).
- المفاتيح: `rawaq:v1:{area}:{query}:{hash(params)}` (hash = xxHash64 لمعاملات الاستعلام المرتّبة). ما في بيانات خاصة بمستخدم إلا والمفتاح فيه `userId`.
- الخيارات الافتراضية: L1 ذاكرة بمدة أمان **≤ 60 ث** (`MemoryCacheDuration`)، L2 Redis، **backplane** على Redis pub/sub (قناة `rawaq`)،
  fail-safe (حد أقصى ساعتين، throttle 30 ث)، jitter ≤ 3 ث، **بدون** `FactorySoftTimeout`/`FactoryHardTimeout` وبدون eager refresh (كلهم بيكمّلوا الـ factory
  بالخلفية بعد ما يرجع الطلب، والـ factory بيستعمل الـ DbContext تبع الطلب: بعد الطلب بيكون انمسح، وقبلها بيصير استعمال متزامن لنفس الـ context)،
  timeouts الـ L2: soft 50 ms / hard 500 ms مع عمليات L2 بالخلفية. الحماية من التدافع (single-flight لكل مفتاح) مدمجة.
- المدد الافتراضية: قائمة 5 د، سجل واحد 10 د، حزمة البيانات الأساسية والكتالوج العام 1 س، التقارير 2 د.
- **الإبطال بعد الـ commit وبالـ tag فقط**: `CacheInvalidationInterceptor : AfterCommitInterceptor` بيقرا الـ ChangeTracker وقت `SavingChanges`،
  بيجمّع الـ tags عبر `ChangeMap` (تحت)، وبيستدعي `RemoveByTagAsync` بعد نجاح الـ commit فقط. الـ rollback بيمسح القائمة المعلّقة.
  الفشل بينسجّل تحذير وما بيفشّل الطلب. القائمة المعلّقة محفوظة بالـ DbContext نفسه وبتنمسح عند رجوعه للـ pool (`IResettableService`).
- قراءة ما كتبته (read-your-writes): النسخة الكاتبة بتمسح L1 فوراً، والنسخ التانية بيوصلها رسالة الـ backplane.
- الكتابة خارج الـ ChangeTracker (`ExecuteUpdate`، COPY) لازم تستدعي `IAfterCommit.InvalidateTags(...)` صراحة.
- قيد معروف ومقبول: إذا Postgres وقع مباشرة بعد إبطال، الـ fail-safe ممكن يرجّع القيمة القديمة لحد ما يرجع؛ بينسجّل تحذير.

### 4.3 `ChangeMap` و`CacheTags` (مصدر واحد للـ tags والـ topics)
**كل جزء بيملك `ChangeMap` تبعه** ومسجّل بـ DI (`IChangeMap`، تسجيلات متعددة بتنجمع عند الإقلاع؛ نوع كيان مسجّل مرتين = فشل إقلاع).
لكل نوع كيان → `topic`، دالة المعرّف (للكيان الابن: معرّف الأب، مثل `OrderPayment` → `orders:{orderId}`)، والـ tags المشتقة.
منه بينبني الإبطال **و**الحدث بالـ outbox. التغييرات على نفس (`topic`,`id`) بنفس الحفظ بتنطوي لحدث واحد (`deleted` > `created` > `updated`).
القاعدة: **تعديل جدول ابن بيلمس صف الأب** (`updated_at`) حتى يتغيّر الـ ETag ويظهر بالتدقيق. وكل سجل إله tag `<topic>:<id>`.
كل جزء بيكتب جدوله الكامل بقسم "الكاش والأحداث"؛ الجدولين تحت هم العقد اللي الأجزاء التانية بتعتمد عليه.

**الـ topics وصلاحية البث** (الـ broker بيحسب `perm` لكل حدث من هالجدول؛ topic مش موجود هون = فشل إقلاع):
| topic | الصلاحية للبث | الجزء |
|---|---|---|
| `users`، `roles`، `sessions` | `users.view` | 01 |
| `lookups`، `settings`، `site-projects` | أي مستخدم مسجّل | 02 |
| `products` | أي مستخدم مسجّل | 03 |
| `cost-profiles` | `accounting.view` | 03 |
| `boms` | `bom.view` | 03 |
| `customers` | `customers.view` | 04 |
| `contacts` | `contacts.view` | 04 |
| `activities` | `dashboard.view` | 04 |
| `quotes` | `quotes.view` | 05 |
| `orders` | `orders.view` | 06 |
| `stock`، `stock-moves` | `stock.view` | 07 |
| `vouchers` | `vouchers.view` | 07 |
| `purchase-orders` | `purchasing.view` | 07 |
| `stations` | `production.view` | 08 |
| `inspections` | `quality.view` | 08 |
| `teams`، `jobs` | `delivery.view` | 08 |

**الـ tags عبر الأجزاء** (اللي بتفترضها المواصفات التانية؛ الجزء المالك لازم يسجّلها بالـ ChangeMap تبعه):
| الكيان (المالك) | tags تُبطَل |
|---|---|
| `Order` + `OrderItem` + `OrderPayment` (06) | `orders`، `orders:{id}`، `customers`، `customers:{customerId}`، `reports`، `eta` |
| `StockItem` (07) | `stock`، `stock:{id}`، `boms`، `cost-profiles`، `eta`، `reports` |
| `Station` (08) | `stations`، `stations:{id}`، `eta`، `reports` |
| `Bom` + `BomLine` (03) | `boms`، `boms:{productId}`، `cost-profiles`، `eta` |
| `Settings` (02) | `settings`، `master-data`، `eta` |
| `Inspection` (08) | `inspections`، `inspections:{id}`، `reports`؛ و`orders`… عبر تغيير `Order` من `IOrderStageService` |
| `Job` (08) | `jobs`، `jobs:{id}`، `reports`؛ و`orders`… عبر `IOrderStageService` |
| `CostProfile` (03) | `cost-profiles`، `cost-profiles:{productId}`، `reports` |
| `Quote` (05) | `quotes`، `quotes:{id}` |
| `daily_stats` (10، كتابة خارج الـ ChangeTracker) | `analytics` (صريح بـ `IAfterCommit.InvalidateTags`/`RemoveByTagAsync`) |

**الـ tags المشتقة** (مش topics، ما إلها أحداث SSE): `master-data` (الحزمة العامة وقارئ البيانات الأساسية)، `public-catalog` (القراءة العامة للمنتجات)،
`reports` (تقارير 09)، `eta` (`eta-snapshot` 09 وحمل/طابور 08)، `analytics` (قراءات `daily_stats` بالجزء 10).

### 4.4 الصندوق الصادر → Redis Stream
- `DomainEventsInterceptor` بيكتب صفوف `outbox.messages` **بنفس المعاملة**: `change` من الـ ChangeMap، و`activity`/`session-revoked` عبر `IEventPublisher`.
  بعد الـ commit (ومش قبله) بيصحّي معالج نفس النسخة بإشارة بالذاكرة (`OutboxSignal`). **ما في `pg_notify` بالمعاملة**: الـ NOTIFY بياخد قفل عام على قاعدة البيانات
  وقت الـ commit وبيمسكه لحد ما ينكتب الـ WAL على القرص، فكل الكتابات المتزامنة بتصير تعمل commit وحدة ورا التانية، وأي fsync بطيء بيوقّفها كلها.
- `OutboxProcessor : BackgroundService`: بيصحى على `OutboxSignal` (commit على نفس النسخة) أو كل 1 ث (صفوف نسخة تانية أو بعد انهيار). بمعاملة:
  `SELECT … WHERE processed_at IS NULL ORDER BY occurred_at, id LIMIT 200 FOR UPDATE SKIP LOCKED` → لكل صف `XADD rawaq:events MAXLEN ~ 20000 * …`
  (pipeline) → `UPDATE processed_at = now()` → commit. فشل Redis: `attempts+1`، `error`، تراجع أسّي لحد 30 ث، **ما بينرمى شي**.
- التسليم **مرة على الأقل**: انهيار بين XADD والـ commit بيكرر الحدث؛ العميل بيتجاهل `eventId` مكرر، وكل الأحداث "أعد الجلب" فما في ضرر.
  الترتيب مضمون لكل نسخة، مش عالمياً بين النسخ (مقبول: الأحداث إشعارات مش بيانات).
- حقول مدخل الـ stream: `t` (النوع)، `topic`، `id`، `action`، `v`، `at`، `perm` (الصلاحية المطلوبة، بتنحسب عند النشر من الجدول فوق)، `uid` (مستخدم مستهدف، اختياري)، `data` (json اختياري)، `eid`.
- تنظيف ليلي (03:00 الكويت، advisory lock حتى يشتغل مرة وحدة بين النسخ): حذف المعالج الأقدم من 7 أيام على دفعات.

### 4.5 `EventStreamBroker` وبث SSE
- Singleton بكل نسخة: حلقة وحدة `XREAD BLOCK 2000 COUNT 500 STREAMS rawaq:events <lastId>` على **`ConnectionMultiplexer` مخصص للحلقة**
  (StackExchange.Redis ما بيدعم الأوامر الحاجبة على الاتصال المشترك؛ `asyncTimeout` لهالاتصال 10 ث > مدة الـ BLOCK).
- لكل عميل `Channel<StreamEvent>` محدود (256، `DropOldest`)، فالعميل البطيء ما بيوقّف غيره. حد 10 اتصالات لكل مستخدم (الأقدم بيتسكّر) و2000 لكل نسخة.
- الفلترة لكل حدث: `uid` موجود → بس اتصالات هالمستخدم؛ وإلا لازم المستخدم يملك `perm` (من كاش الصلاحيات، فتغيير الصلاحية بيسري فوراً).
  مستخدم موقوف أو جلسته ملغاة → الاتصال بيتسكّر بعد إرسال `session-revoked`.
- `GET /api/v1/events/stream?ticket=…[&lastEventId=…]` بيرجّع `TypedResults.ServerSentEvents(IAsyncEnumerable<SseItem<T>>)`:
  - `SseItem.EventId` = معرّف مدخل الـ stream؛ أول رسالة فيها `retry: 3000`؛ الترويسات `Cache-Control: no-cache` و`X-Accel-Buffering: no`.
  - أنواع الأحداث: `change` `{eventId,topic,id,action,version,at}`، `activity` `{…,data}`، `session-revoked` `{sessionId|null}`، `reset` `{}`، `ping` `{}` كل 15 ث.
  - إعادة التشغيل: `Last-Event-ID` (ترويسة) أو `lastEventId` (معامل، لأن العميل بيفتح EventSource جديد بتذكرة جديدة).
    الترتيب: تسجيل القناة أولاً (تخزين الحي) → `XRANGE rawaq:events (lastId + COUNT 1001` → تصريف القناة مع تخطي `id ≤` آخر معاد.
  - إذا المعرّف أقدم من أول مدخل موجود (انقصّ بالـ MAXLEN)، أو فاتو أكتر من 1000 حدث، أو المعرّف مشوّه → `event: reset` وبعدها حي؛ العميل بيعيد جلب كل شي.
- `POST /api/v1/events/ticket` (Bearer، أي مستخدم): تذكرة 32 بايت عشوائي base64url، بتنحفظ `rawaq:v1:sse-ticket:{t}` → `{userId, sessionId, scope}` لمدة 60 ث،
  وبتنستهلك بـ `GETDEL` (استعمال واحد). `scope` = `events` (افتراضي، لـ `/events/stream`) أو `analytics` (لـ `/analytics/stream` بالجزء 10).
  البثّين بياخدوا التذكرة بـ `?ticket=`؛ تذكرة مفقودة/منتهية/مستعملة **أو scope ما بيطابق البث** → `Sse.TicketInvalid` 401.

### 4.6 القراءة والأداء
- `AddDbContext` (scoped، مش pool)، الـ interceptors scoped (فيها حالة لكل حفظ)، `IUserContext` عبر `IHttpContextAccessor`. `NpgsqlDataSource` بحد 100 اتصال.
- الاستعلامات `AsNoTracking` + `Select` لـ DTO مباشرة؛ `AsSplitQuery` للمجموعات؛ `EF.CompileAsyncQuery` للمسارات الساخنة.
- **الترقيم بالصفحات** `PagedList<T> {items,page,pageSize,total}`: `page` من 1، `pageSize` افتراضي 50 ومقصوص لـ 200، `sort=field,-field` من قائمة بيضاء لكل استعلام.
- **الترقيم بالمؤشر** `CursorPage<T> {items, nextCursor, hasMore}` للسجلات المتزايدة: `?after=<cursor>&limit=` (50، حد 200).
  المؤشر base64url لـ `(at, id)`؛ الاستعلام `WHERE (at,id) < (@at,@id) ORDER BY at DESC, id DESC LIMIT limit+1`؛ مؤشر تالف → 400.
- **ETag**: `Version` = xmin. كل عنصر بأي قائمة فيه `version` (رقم، للقراءة فقط)؛ GET لسجل واحد بيبعت `ETag: "123"`.
  PUT/PATCH/DELETE/POST-حالة بتطلب `If-Match` (`"123"` أو `W/"123"`). الروابط العامة بتبعت ETag من hash المحتوى (`"h-…"`) ومع `If-None-Match` → **304**،
  و`Cache-Control: public, max-age=60, stale-while-revalidate=600`.
- **الضغط**: Brotli ثم Gzip (`Fastest`) لـ JSON وproblem+json وCSV. **مستثنى**: `text/event-stream` (الضغط بيخزّن البث) و`/api/v1/auth/*` (رموز سرية، BREACH).
- **تحديد المعدل** (مقسّم حسب IP الحقيقي بعد `ForwardedHeaders` من شبكة الـ compose بس؛ القيم من `RateLimiting:*`):
  | السياسة | النوع | الافتراضي | لمين |
  |---|---|---|---|
  | `login` | fixed window | 10/د لكل IP | `/auth/login`، `/auth/change-password` |
  | `public-write` | token bucket | 10 رموز، +10/د لكل IP | `POST /public/*` (ما عدا `/public/analytics/hits`) |
  | `public-read` | sliding window | 300/د لكل IP | `GET /public/*`، `/auth/refresh`، `/events/ticket` |
  | `analytics-ingest` | fixed window | 60/د لكل IP | `POST /public/analytics/hits` (الجزء 10؛ الـ IP بالذاكرة للمحدِّد بس) |
  الرفض: **429** problem+json عربي مع `Retry-After`. `/health` مستثنى.
- **الصحة**: `GET /health` (Postgres، Redis، وتأخر الـ outbox: أقدم صف غير معالج > 60 ث → `Degraded` 200)؛ `GET /health/live` دايماً 200. JSON، مجهول.

## 5. الصلاحيات
- كل شي تحت `/api/v1` بدو Bearer افتراضياً؛ `.AllowAnonymous()` صريح لـ `/public/*` و`/auth/login|refresh` و`/health*` و`/docs`.
- `/events/stream` مجهول على مستوى المصادقة لكن **التذكرة إلزامية** (EventSource ما بيبعت ترويسات).
- مفاتيح الصلاحيات `<module>.<action>` بالضبط مثل `PERM_MODULES`×`PERM_ACTIONS` بالواجهة (17×6 = 102)، تفاصيلها بالجزء 01.

## 6. قواعد العمل وكتالوج الأخطاء
| # | القاعدة | الكود + HTTP |
|---|---|---|
| R1 | تعديل بدون `If-Match` | `Concurrency.PreconditionRequired` 428 |
| R2 | `If-Match` مشوّه (أو `*` بغير مكان مسموح) | `Concurrency.InvalidIfMatch` 400 |
| R3 | النسخة قديمة | `Concurrency.Stale` 412 |
| R4 | سباق على قيد فريد (23505) | `Conflict.Duplicate` 409 |
| R5 | سباق على FK (23503) | `Conflict.Reference` 409 |
| R6 | تذكرة SSE مفقودة/منتهية/مستعملة أو `scope` غلط (البثّين: 00 و10) | `Sse.TicketInvalid` 401 |
| R7 | مؤشر ترقيم تالف | `Paging.InvalidCursor` 400 |
| R8 | تجاوز المعدل | `RateLimit.Exceeded` 429 |
| R9 | فشل تحقق | `Validation` 400 (+ `errors{field:[…]}`) |
| R10 | غير مسجّل / بلا صلاحية | `Auth.Unauthorized` 401 / `Auth.Forbidden` 403 |
| R11 | رابط غير موجود / سجل غير موجود | `General.NotFound` / `<X>.NotFound` 404 |
| R12 | خطأ غير متوقع | `General.Unexpected` 500 (بدون تفاصيل داخلية) |
| R13 | `INumberAllocator` خارج معاملة | استثناء برمجي (خطأ مطوّر، 500) |
كل خطأ `application/problem+json`: `title` و`detail` بالعربي، `code` ثابت، `traceId`، و`status`. الأخطاء بـ `static class <X>Errors` مع `/// <summary>R#.</summary>`.

**الحذف المحمي (آلية وحدة لكل الأجزاء):** `IUsageCounter<T>` (العقد هون، أول استعمال بالجزء 02): `string Source; Task<int> CountAsync(key, ct)`،
تسجيلات متعددة بتضيفها الأجزاء اللاحقة (مثلاً 06 بيعدّ بنود الطلبات لـ `IUsageCounter<Product>`، و07/08 بيعدّوا السندات والمهام والفحوصات لـ `IUsageCounter<Order>`).
أمر الحذف بيجمع كل العدادات المسجّلة: المجموع أكبر من صفر → `<X>.InUse` 409 مع `usage[{source,n}]` والاقتراح "عطّل بدل ما تحذف".
كل عدّاد استعلام واحد على عمود مفهرس. الـ FK `RESTRICT` بيحمي من السباق (R5). **ما في "guards" تانية** (`I*DeleteGuard` ممنوعة)؛ القواعد الداخلية للمجمّع (مثل "طلب عليه دفعات") بتضل بالدومين.

## 7. الروابط
| الرابط | الصلاحية | الرد | ملاحظات |
|---|---|---|---|
| `GET /health`، `GET /health/live` | مجهول | 200/503 JSON | |
| `GET /openapi/v1.json`، `GET /docs` | مجهول (تطوير) | | `OpenApi:Enabled` |
| `POST /api/v1/events/ticket` | أي مستخدم | `{ticket, expiresIn: 60}` | body اختياري `{scope}`؛ `public-read` |
| `GET /api/v1/events/stream` | تذكرة | `text/event-stream` | `ticket`، `lastEventId`/`Last-Event-ID`؛ أحداث 4.5 |

## 8. البيانات الأولية
ما في. الـ migration بينشئ الجداول والإضافة فقط. `Database:MigrateOnStartup` مفعّل بالتطوير والـ compose.

## 9. سيناريوهات القبول
1. **S00.1** `docker compose up -d` على جهاز نظيف ← Postgres وRedis وSeq والـ API شغالين، و`GET http://localhost:5055/health` = 200.
2. **S00.2** وقّف Redis ← `/health` = 503، و`/health/live` = 200.
3. **S00.3** رابط غير موجود ← 404 problem+json بعنوان عربي و`traceId`.
4. **S00.4** خطأ غير متوقع ← 500 عربي بدون stack trace.
5. **S00.5** أمر فشل بالتحقق ← 400 مع خطأ عربي لكل حقل.
6. **S00.6** حفظ الكيان التجريبي ← صف `audit_log` فئة `data` فيه `before/after`، والحقل المعلّم `ExcludeFromAudit` غايب.
7. **S00.7** تعديلين بنفس الـ ETag ← التاني 412؛ تعديل بدون `If-Match` ← 428؛ `If-Match: abc` ← 400.
8. **S00.8** (كاش) GET قائمة مرتين (التانية من الكاش، بدون استعلام SQL) → PUT → GET ← القيمة الجديدة فوراً على نفس النسخة.
9. **S00.9** (backplane) نسختين `ApiFactory` على نفس Redis: GET على A وB (مكاش) → PUT على A ← GET على B بيرجّع الجديد خلال ≤ 1 ث.
10. **S00.10** أمر `ITransactionalCommand` بيفشل بعد الحفظ (rollback) ← ما في إبطال كاش ولا صف outbox، والقراءة المكاشة بتضل صحيحة.
11. **S00.11** Redis واقف: القراءات بتشتغل من Postgres/L1 (fail-safe) والكتابات بتنجح؛ صفوف الـ outbox بتتراكم وبتنشر لما يرجع Redis.
12. **S00.12** (ديمومة) commit ثم قتل المعالج قبل XADD (حقن فشل) → إعادة تشغيل ← الحدث بيوصل لمشترك SSE مرة على الأقل، و`processed_at` مضبوط.
13. **S00.13** معالجين بنفس الوقت على 1000 صف ← كل صف بينشر، وما في صف بينلقط من الاتنين بنفس الدفعة (SKIP LOCKED).
14. **S00.14** تغيير كيان ← مشترك SSE عنده الصلاحية بيستلم `change` بـ topic والمعرّف و`version` الجديد؛ مشترك بلا الصلاحية ما بيستلم.
15. **S00.15** انقطاع، 5 تغييرات، إعادة اتصال بـ `Last-Event-ID` ← الخمسة بالترتيب بدون تكرار ثم الحي.
16. **S00.16** إعادة اتصال بمعرّف أقدم من أول مدخل (stream مقصوص بـ MAXLEN صغير بالاختبار) ← `event: reset`.
17. **S00.17** التذكرة: بتنجح مرة؛ إعادة استعمالها ← 401؛ بعد 60 ث ← 401؛ بدون تذكرة ← 401.
18. **S00.18** اتصال ساكت 16 ث ← وصل `ping` واحد على الأقل؛ الترويسات `no-cache` و`X-Accel-Buffering: no`؛ الرد غير مضغوط.
19. **S00.19** عميل ما بيقرا (قناة ممتلية) ← عميل تاني بيستلم الأحداث بدون تأخير، والبطيء بيخسر الأقدم فقط.
20. **S00.20** 50 طلب متوازي على `INumberAllocator("quote")` ← 50 رقم فريد ومتتالي بدون فجوات؛ rollback لواحد ما بيترك فجوة.
21. **S00.21** 11 محاولة دخول بدقيقة من نفس IP ← الـ 11 = 429 عربي مع `Retry-After`.
22. **S00.22** GET عام مع `Accept-Encoding: br` ← `Content-Encoding: br`؛ تكرار مع `If-None-Match` ← 304 بدون جسم.
23. **S00.23** مؤشر keyset: صفحتين متتاليتين مع إدخال صفوف جديدة بينهم ← ما في تكرار ولا ضياع؛ مؤشر تالف ← 400.
24. **S00.24** `dotnet test` ناجح بالكامل (وحدات + بنية + تكامل على Postgres وRedis حقيقيين)، و`dotnet build` بدون تحذيرات.

## 10. قرارات
**من صاحب المشروع:** FusionCache L1+L2+backplane+tags؛ outbox + Redis Streams + SSE؛ UUIDv7؛ xmin/ETag؛ المال `numeric(12,3)`؛ الـ enums kebab-case؛
المنفذ 5055؛ كل المواصفات مرة وحدة وبناء متواصل؛ بدون سطر نسبة لـ Claude بالـ commits.

**قرارات أخدتها (صحّحني):**
- **كل `SaveChanges` بمعاملة** حتى يكون `version` بالحدث هو القيمة بعد الحفظ؛ التكلفة رحلة إضافية واحدة، مقبولة.
- **`XREAD BLOCK` على اتصال Redis مخصص** للحلقة (قيد StackExchange.Redis). البديل إذا طلع غير مستقر: XREAD بدون BLOCK كل 100 ms.
- **التذكرة بتنستهلك**، فإعادة الاتصال التلقائية بـ EventSource بتفشل بـ 401؛ العميل (`live-events.service`) لازم يجيب تذكرة جديدة ويفتح EventSource جديد مع `lastEventId`.
- **الحمولة معرّفات بس**، ما في بيانات عمل بالـ stream؛ فلتر الصلاحيات دفاع إضافي.
- **الترقيم بدون فجوات** لأنه بنفس معاملة الإنشاء (قفل صف بيسلسل الإنشاءات المتزامنة لنفس النوع، الحجم صغير).
- **البحث الحر ما بينكاش.** **page size فوق 200 بينقص** بدل ما يرجع 400.
- `/auth/*` و SSE مستثنين من الضغط. `actor_name` لقطة بالتدقيق حتى يضل السجل مقروء بعد أرشفة مستخدم.
- `docs/MODULE-PIPELINE.md` صار بجدول أجزاء رواق 00–10، والفهرس والعقود المشتركة بـ `docs/modules/README.md`.

**انحرافات/تفاصيل أثناء التنفيذ (المسلَّم، 2026-12-07):**
- **`ApplicationDbContext` scoped وليس pooled.** الـ interceptors بتحمل حالة لكل حفظ (قائمة الـ tags المعلّقة، تغييرات الـ outbox، صفوف التدقيق)؛ مع الـ pool لازم تكون singleton بلا حالة والحالة تنتقل لـ `IResettableService`.
  الـ scoped أبسط وأضمن، وكلفة إنشاء الـ context صغيرة قدام رحلات Redis/Postgres. `NpgsqlDataSource` واحد مشترك (حد 100 اتصال) للـ EF والـ outbox والصحة.
- **الاسم `INumberAllocator`** (`NextAsync(scope, year = 0)`) بدل `INumberSequence`، و**`IDbLocks.AcquireAsync(key)`** (`pg_advisory_xact_lock(hashtext(key))`). كلاهما بيرمي استثناء برمجي خارج معاملة (R13).
- **`ITransactionalCommand`** علامة (marker) على الأمر؛ `TransactionBehavior` بيمرّره عبر `IUnitOfWork.InTransactionAsync` (ExecutionStrategy، لو في معاملة محيطة بينضم إليها).
  `SaveChangesAsync` المباشر بيفتح معاملته لو ما في (فالـ outbox دايماً بنفس معاملة الحفظ)، و`SaveChanges` المتزامن غير مدعوم.
- **كاش الاستعلام الفاشل:** `QueryCachingBehavior` بيخزّن `QueryOutcome<T>`؛ النتيجة الفاشلة بترجع للمستدعي وما بتنحفظ (`CacheResult.Store = false` → تخطّي الكتابة على L1/L2)،
  حتى ما يرجّع الـ fail-safe قيمة قديمة بعد حذف السجل.
- **`IEventPublisher`** (`PublishActivityAsync`، `PublishSessionRevokedAsync`) بيكتب صف الـ outbox فوراً على المعاملة المفتوحة (لازم تكون `ITransactionalCommand`)، مش بقائمة معلّقة.
- **الحزم:** FusionCache 2.10.0 بتتطلب `StackExchange.Redis` ≥ 3.4.35 فالمشروع على 3.5.0. اتصال الـ broker بيشتغل بـ RESP2 (رد `XREAD` الخام مصفوفات متداخلة؛ RESP3 بيرجّع map).
  L2 والـ backplane كل واحد باتصاله الخاص.
- **صور Docker:** `postgres:17` و`redis:7` (مش alpine) عشان تتطابق مع اللي عند المطوّر ومع Testcontainers.
- **SSE:** أول رسالة دايماً `ping` فيها `retry: 3000` (بتفتح الترويسات فوراً). `lastEventId` مشوّه أو الـ stream فاضي أو المعرّف أقدم من أول مدخل → `reset`.
  `IPermissionResolver` الافتراضي بيرفض كل صلاحية (الجزء 01 بيسجّل الحقيقي)؛ topic بلا صلاحية (أي مسجّل) ما بيسأل المحلّل. حد الاتصالات لكل مستخدم/نسخة والبافر قابلين للضبط بـ `Events:*`.
- **المصادقة بالجزء 00 مصغّرة:** JWT Bearer مبني على `Jwt:Issuer|Audience|SigningKey` (مطالبات `sub`، `sid`، `name`، بدون ربط المطالبات الواردة)؛ تسجيل الدخول والجلسات بالجزء 01.
- **تحديد المعدل:** السياسات الأربع معرّفة (`RateLimitPolicies`) وبتتركّب على الروابط من الأجزاء اللاحقة؛ `/events/ticket` على `public-read`. القيم من `RateLimiting:*`.
- **تغطية الاختبارات:** الكيان التجريبي والروابط (`/api/v1/probe/*`) داخل مشروع الاختبارات فقط. المضيف الرئيسي بالاختبارات بدون `OutboxProcessor` (النشر بـ `DrainOutboxAsync` حتى تكون حتمية)؛ المعالج نفسه
  (الاستطلاع كل ثانية + إعادة التشغيل) بيتجرّب على مضيف ثاني. انقطاع Redis (S00.2 و S00.11) بيتغطى بفحص صحة على اتصال مغلق وبناشر قابل للإيقاف بدل إيقاف حاوية Redis المشتركة.

- **تعديلات من الجزء 01 على الأساس:** `ICacheService.GetOrSetStrictAsync` (قراءة أمان بدون fail-safe/soft-timeout/eager refresh)؛ `Error.Extensions` + `WithExtension` (حقول إضافية بـ problem+json)؛ `AuditLogEntry` انتقل لـ `Rawaq.Domain.Auditing`؛ `IApplicationDbContext` صار فيه `Users` و`Roles` و`Sessions` و`RefreshTokens` و`AuditLog`؛ `DenyAllPermissionResolver` انحذف (الحقيقي `AccessPermissionResolver`)؛ المصادقة المصغّرة استُبدلت بالكاملة (جلسة + حالة المستخدم بكل طلب)؛ `ApiFactory.ClientFor`/`Permissions.Grant` بتكتب مستخدماً حقيقياً بدل رمز مفبرك؛ S00.21 على مضيف خاص بالحد 10.

## 11. خارج النطاق
الدخول والصلاحيات (01)، أي جدول عمل، CI والنشر على سيرفر، تقسيم `audit_log` (partitioning)، SignalR (مستبدل بـ SSE)، OutputCache (FusionCache بيكفي).
