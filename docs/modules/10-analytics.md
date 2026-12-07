# الجزء 10: تحليلات الموقع الحيّة — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **مسودة (موافَق عليها مسبقاً من المالك)**.
> المرجع: `domain/analytics/analytics.ts` (**العقد** والمخفّضات reducers)، `tools/analytics-sse-server.mjs` (الخادم المحاكي)، `data/analytics/sse-analytics-stream.ts` (العميل)،
> `features/admin/dashboard/{web-analytics,analytics-live}.ts`.

## 1. الهدف
استبدال المحاكي بخادم حقيقي **بنفس عقد SSE حرفياً** حتى لا تتغيّر لوحة التحليلات: زيارات الموقع العام تُرسَل بـ `sendBeacon` إلى رابط مجهول
محدود المعدل، تُحدِّث **حالة حيّة في Redis** فوراً (عدادات اليوم، الزوار الفريدون، النشطون الآن، تدفق آخر الزيارات)، وتُكتب للقاعدة **دفعات كل ثانية
بـ Npgsql binary COPY** في جدول مقسّم شهرياً، ثم تُلخَّص ليلياً. لا IP ولا User-Agent يُخزَّن.
يعتمد على: 00 (تذكرة SSE، حد المعدل، Redis، الوظائف الخلفية)، 01 (الصلاحيات). لا يعتمد عليه أحد.

### 1.1 العقد (لا يتغيّر — من `analytics.ts`)
**الرابط:** `GET /api/v1/analytics/stream?ticket=…` (تذكرة من `POST /api/v1/events/ticket` بـ `{scope:"analytics"}`، 00) — `content-type: text/event-stream; charset=utf-8`، `cache-control: no-cache, no-transform`، `connection: keep-alive`، `x-accel-buffering: no`.

**الإطارات بالترتيب:**
1. `retry: 3000\n\n` (أول ما يُكتب).
2. `event: snapshot\ndata: <AnalyticsState>\n\n` — مرة عند كل اتصال/إعادة اتصال.
3. `event: hit\ndata: <Hit>\n\n` — لكل زيارة فور حدوثها.
4. `event: pulse\ndata: <Pulse>\n\n` — كل `PULSE_MS = 2000` مللي ثانية.
5. `: keep-alive\n\n` (تعليق) كل 15 ث.
- لا أسطر `id:` (كل اتصال يبدأ بلقطة كاملة، فلا حاجة لـ `Last-Event-ID`). JSON بأسماء camelCase كما في الواجهة.

| النوع | الحقول |
|---|---|
| `Hit` | `id` (نص، UUIDv7)، `at` (epoch ms)، `page` ∈ PAGES، `source` ∈ SOURCES، `device` ∈ DEVICES، `region` ∈ REGIONS، `step` ∈ FUNNEL، `newSession` (bool) |
| `Pulse` | `at`، `active`، `avgSessionSec` (عدد صحيح)، `bounceRate` (منزلة واحدة) |
| `AnalyticsState` | `at`، `day` (`YYYY-MM-DD`)، `active`، `activeHistory` (≤40)، `avgSessionSec`، `bounceRate`، `views`، `sessions`، `live` (72 × `{t, v}`، دلاء 5 ث، الأقدم أولاً، `t` = بداية الدلو ms)، `hourlyViews[24]`، `hourlySessions[24]`، `sources`، `devices`، `regions`، `pages`، `funnel` (سجلات **بكل المفاتيح** ولو صفر)، `feed` (≤14، الأحدث أولاً) |

**القيم المسموحة:** SOURCES `google|instagram|direct|whatsapp|tiktok|referral`؛ DEVICES `mobile|desktop|tablet`؛
REGIONS `capital|hawalli|farwaniya|ahmadi|jahra|mubarak|`**`unknown`** (إضافة)؛ PAGES `home|doors|door|configurator|projects|about|contact|quote`؛ FUNNEL `visit|catalog|configurator|quote|order`.
**الثوابت:** `BUCKET_MS=5000`، `LIVE_BUCKETS=72`، `ACTIVE_HISTORY=40`، `FEED_MAX=14`، `PULSE_MS=2000`. "اليوم" والساعة بتوقيت الكويت (`Asia/Kuwait`).
- منطق التجميع مطابق لـ `applyHit`: `views` و`hourlyViews` و`pages` و`funnel` لكل زيارة؛ `sessions` و`hourlySessions` و`sources` و`devices` و`regions` **للزيارة الأولى في الجلسة فقط**.

## 2. الجداول (schema `analytics`)

### `page_hits` — **مقسّم `PARTITION BY RANGE (at)` شهرياً**
| العمود | النوع | قيود |
|---|---|---|
| `id` | uuid | v7 (بدون PK: الجدول للإضافة فقط ويُكتب بـ COPY؛ القيد الفريد على جدول مقسّم يتطلب مفتاح التقسيم ويكلّف كل إدراج) |
| `at` | timestamptz | NOT NULL، وقت الخادم |
| `day` | date | تاريخ الكويت (يسهّل التلخيص) |
| `session_id` | text | 16..64 `[A-Za-z0-9_-]`، عشوائي من العميل |
| `page`، `source`، `device`، `region`، `step` | text | CHECK على القوائم أعلاه |
| `new_session` | boolean | |
- الأقسام: `page_hits_YYYY_MM` `FOR VALUES FROM ('YYYY-MM-01 00:00+03') TO (الشهر التالي)` + قسم `page_hits_default` يلتقط الشاذ.
- EF: كيان `HasNoKey` للقراءة فقط؛ الجدول الأب والقسم الافتراضي بـ SQL خام في الـ migration (EF لا يمثّل التقسيم).

### `daily_stats`
`day date PK`، `views int`، `sessions int`، `uniques int`، `bounce_rate numeric(5,1)`، `avg_session_sec int`، `pages/sources/devices/regions/funnel jsonb`، `hourly_views int[24]`، `hourly_sessions int[24]`، `rolled_at timestamptz`.

### الفهارس
| الفهرس | لماذا |
|---|---|
| `brin_page_hits_at` BRIN على `(at)` (`pages_per_range = 32`)، مُعرَّف على الأب فيُنشأ لكل قسم | قراءات النطاق الزمني (التلخيص، قائمة يوم) على جدول ضخم يُدرَج بترتيب الوقت؛ حجم شبه معدوم ولا كلفة إدراج تُذكر مقارنة بـ B-tree |
| لا فهارس أخرى | الجدول للكتابة الكثيفة؛ كل القراءات بنطاق يوم تُقلَّم بالتقسيم + BRIN |
| `daily_stats` PK `(day)` | نطاق أيام للرسوم + `ON CONFLICT (day)` للتلخيص المتكرر |

### حالة Redis الحيّة (اليوم = `{day}` بتوقيت الكويت؛ كل مفاتيح اليوم `EXPIRE` 3 أيام)
| المفتاح | النوع | المحتوى |
|---|---|---|
| `an:{day}:views` | HASH | `n` = مشاهدات اليوم |
| `an:{day}:sessions` | HASH | `n` جلسات، `bounced` جلسات بمشاهدة واحدة، `durSum` مجموع ثواني الجلسات |
| `an:{day}:pages` / `:sources` / `:devices` / `:regions` / `:funnel` | HASH | قيمة → عدد |
| `an:{day}:hourly` | HASH | `v:HH` و`s:HH` (00..23) |
| `an:{day}:uv` | HyperLogLog | معرّفات الجلسات (زوار فريدون تقريباً، خطأ ~0.8%) |
| `an:s:{sessionId}` | HASH | `first`، `last` (ms)، `views`؛ `EXPIRE 1800` منزلق (30 د خمول = جلسة جديدة) |
| `an:active` | ZSET | `sessionId → lastSeen ms`؛ النشطون = `ZREMRANGEBYSCORE -inf (now−300000)` ثم `ZCARD` (نافذة 5 د) |
| `an:activeHistory` | LIST | آخر 40 قيمة `active` (`LPUSH` + `LTRIM 0 39`) |
| `rawaq:analytics` | STREAM | `XADD … MAXLEN ~ 1000 * h <Hit JSON>`: مصدر `feed` (`XREVRANGE + - COUNT 14`) ودلاء `live` (`XRANGE` آخر 360 ث مجمّعة لكل 5 ث) وبث الزيارات |
| `an:lock:sampler` | STRING | قفل القائد (`SET NX PX 5000`) |

## 3. الصلاحيات
| الرابط | المفتاح |
|---|---|
| `POST /api/v1/public/analytics/hits` | مجهول + حد معدل `analytics-ingest` |
| `GET /api/v1/analytics/stream` | `dashboard.view` (عبر تذكرة 00) |
| `GET /api/v1/analytics/daily`، `GET /api/v1/analytics/hits` | `dashboard.view` |

## 4. قواعد العمل
| # | القاعدة | الخطأ (HTTP) |
|---|---|---|
| R1 | جسم الزيارة يُقبل كـ `text/plain` (ما يرسله `sendBeacon` لنص) أو `application/json`، حد 2 KB، ويُحلَّل JSON يدوياً | `Analytics.InvalidBody` (400) |
| R2 | `sessionId` مطلوب (16..64 `[A-Za-z0-9_-]`)؛ `page`/`source`/`device`/`step` ضمن القوائم؛ `region` اختياري ⇒ `unknown`؛ أي `at` من العميل يُتجاهل (وقت الخادم) | `Analytics.InvalidHit` (400) |
| R3 | ترويسة `DNT: 1` أو `Sec-GPC: 1`، أو User-Agent يطابق نمط الروبوتات ⇒ `204` بدون تسجيل | — |
| R4 | حد المعدل `analytics-ingest`: نافذة ثابتة 60 طلب/دقيقة لكل IP (الـ IP يُستخدم في الذاكرة للمحدِّد فقط ولا يُخزَّن أبداً) ⇒ `429` | — |
| R5 | المعالجة في الطلب: سكربت Lua واحد `hit.lua` (`EVALSHA`، رحلة واحدة، ذرّي): `HSETNX an:s:{sid} first now` ⇒ `newSession`؛ تحديث `last`/`views`/`EXPIRE`؛ `durSum += now − last` للجلسة القائمة؛ `bounced +1` للجديدة و`−1` عندما تصل الجلسة لمشاهدتها الثانية؛ زيادات العدادات حسب R7؛ `PFADD`؛ `ZADD an:active`؛ `XADD rawaq:analytics` | — |
| R6 | بعد Redis تُدفع الزيارة إلى `Channel<PageHitRow>` محدود (10,000، `DropWrite` + عدّاد مُسقَط في السجلات) ويُرد `204` فوراً. تعطّل Redis لا يُفشل الطلب (يُسجَّل ويكمل للقناة) | — |
| R7 | التجميع مطابق لـ `applyHit` (القسم 1.1)؛ زيارة تصل بعد منتصف الليل تُحسب لليوم الجديد | — |
| R8 | **كاتب الدفعات** (`PageHitBatchWriter : BackgroundService`): يفرّغ القناة كل 1 ث أو عند 1000 صف عبر `BeginBinaryImport("COPY analytics.page_hits (…) FROM STDIN (FORMAT BINARY)")`؛ 3 محاولات بتراجع أسّي ثم إسقاط الدفعة مع تسجيل؛ يفرّغ الباقي عند الإيقاف (`StopAsync`) | — |
| R9 | **صيانة الأقسام** (`AnalyticsPartitionJob`): عند الإقلاع ويومياً 00:10 بتوقيت الكويت، تحت `pg_try_advisory_lock`: يضمن أقسام الشهر الحالي والشهرين التاليين (`CREATE TABLE IF NOT EXISTS … PARTITION OF`)، وينقل ما سقط في `default`، ويفصل ويحذف الأقسام الأقدم من 13 شهراً | — |
| R10 | **التلخيص الليلي** (`AnalyticsRollupJob`): 00:20 بتوقيت الكويت لليوم السابق (ويعيد آخر 3 أيام ليغطي أي تأخير)، تحت قفل استشاري: SQL `GROUP BY` على قسم اليوم ⇒ `INSERT … ON CONFLICT (day) DO UPDATE` (قابل للتكرار)؛ `uniques = count(DISTINCT session_id)` (دقيق من القاعدة)، الارتداد والمدة من تجميع لكل جلسة؛ ثم `RemoveByTagAsync("analytics")` | — |
| R11 | **النبض:** حلقة لكل نسخة API (تعمل فقط عند وجود عميل متصل بها) كل 2 ث: `ZREMRANGEBYSCORE` + `ZCARD` + `HMGET an:{day}:sessions` ⇒ `Pulse` (`avgSessionSec = round(durSum/n)`، `bounceRate = round(bounced/n·1000)/10`)، يُبث لعملاء النسخة | — |
| R12 | **عيّنات `activeHistory`:** نسخة **قائد** واحدة فقط (قفل Redis `an:lock:sampler` يُجدَّد كل 2 ث، ينتهي خلال 5 ث إذا ماتت النسخة) تدفع قيمة `active` كل 2 ث، فلا تتكرر العيّنات مع تعدد النسخ | — |
| R13 | **بث الزيارات:** `AnalyticsBroker` (singleton لكل نسخة) حلقة `XREAD BLOCK 5000 STREAMS rawaq:analytics $` واحدة ⇒ قناة محدودة لكل عميل (256، `DropOldest` حتى لا يعطّل عميل بطيء غيره) ⇒ `event: hit`. كل نسخة ترى زيارات كل النسخ لأن المصدر Redis | — |
| R14 | **اللقطة** تُبنى من Redis بأنبوب واحد (`HGETALL` × 7، `XREVRANGE`، `XRANGE` للنافذة، `ZCARD`، `LRANGE an:activeHistory`) مع تعبئة كل المفاتيح بأصفار؛ تُخزَّن في الذاكرة 1 ث لكل نسخة (عاصفة اتصالات بعد إعادة النشر) | — |
| R15 | الرابط يكتب الإطارات مباشرة على `Response.BodyWriter` (كاتب SSE صغير) ويـ flush بعد كل إطار — لأن العقد يتطلب `retry:` وتعليق keep-alive حرفياً؛ ينتهي بإلغاء `RequestAborted` ويُزال العميل من الوسيط | — |
| R16 | التذكرة أحادية الاستخدام (00) بـ `scope = analytics`: كل فتح/إعادة فتح للاتصال يحتاج تذكرة جديدة؛ تذكرة مفقودة/مستهلكة/منتهية أو بـ `scope = events` ⇒ 401 | `Sse.TicketInvalid` (401) |
| R17 | حد 3 اتصالات بث متزامنة لكل مستخدم (الأقدم يُغلق) | — |
| R18 | الخصوصية: لا IP، لا User-Agent خام (فئة الجهاز فقط)، لا مُحيل خام (المصدر فقط)، `sessionId` عشوائي يولّده العميل (`crypto.randomUUID` في `sessionStorage`) ولا يرتبط بمستخدم | — |

## 5. الروابط
| الرابط | الصلاحية | الطلب | الرد | ملاحظات |
|---|---|---|---|---|
| `POST /api/v1/public/analytics/hits` | مجهول | `{ sessionId, page, source, device, step, region? }` (`text/plain` أو JSON) | `204` | R1–R6؛ CORS نفس الأصل؛ لا يُخزَّن بالكاش |
| `GET /api/v1/analytics/stream` | `dashboard.view` | `?ticket=` (scope `analytics`) | `text/event-stream` (القسم 1.1) | R11–R17؛ nginx: `proxy_buffering off` |
| `GET /api/v1/analytics/daily` | `dashboard.view` | `?from&to` (≤ 400 يوم) | `[DailyStats]` | `ICachedQuery` وسم `analytics` + `reports`، 10 د |
| `GET /api/v1/analytics/hits` | `dashboard.view` | `?day=YYYY-MM-DD&after&limit≤200` | `CursorPage<Hit + sessionId>` (00): `{ items, nextCursor, hasMore }` | keyset `(at DESC, id DESC)` داخل قسم اليوم |

### الكاش والأحداث
- لا FusionCache على الحالة الحيّة (Redis هو المصدر). `daily` تحت وسم `analytics` يُبطله التلخيص الليلي.
- البث مستقل عن outbox/`rawaq:events` (00) لأن الزيارات ليست تغييرات كيانات ولا تحتاج ضمان تسليم: المفقود يُصحَّح بلقطة عند إعادة الاتصال.

## 6. البيانات الأولية
- **دائماً:** أقسام الشهر الحالي و+2 (تنشئها الوظيفة عند الإقلاع).
- **للتطوير فقط:** خيار `Analytics:DevTraffic=true` يشغّل مولّد زيارات خلفياً يمر **بنفس مسار الاستقبال** (منقول من `createSimulator`: الأوزان، منحنى الساعات، Poisson) حتى تعمل اللوحة بلا زوار حقيقيين؛ مطفأ في الإنتاج.

## 7. سيناريوهات القبول
- **S10.1** فتح البث بتذكرة صالحة ⇒ أول البايتات `retry: 3000\n\n` ثم `event: snapshot` يُحلَّل إلى `AnalyticsState` بكل المفاتيح (ومنها `regions.unknown`) و`live.length = 72`.
- **S10.2** بدون تذكرة أو بتذكرة مستهلكة ⇒ 401؛ مستخدم بلا `dashboard.view` ⇒ 403.
- **S10.3** `POST hits` بـ `text/plain` ⇒ 204، ويصل للعميل المتصل `event: hit` بنفس الحقول خلال < 1 ث.
- **S10.4** زيارتان بنفس `sessionId` ⇒ الأولى `newSession=true` والثانية `false`؛ `sessions` زاد 1 و`views` زاد 2؛ `sources` زاد 1 فقط.
- **S10.5** `page=admin` أو `device=tv` ⇒ 400؛ بدون `region` ⇒ مخزَّن `unknown`.
- **S10.6** 61 طلباً من نفس الـ IP خلال دقيقة ⇒ الأخير 429.
- **S10.7** `DNT: 1` ⇒ 204 ولا شيء في Redis ولا القاعدة.
- **S10.8** نبضات كل ~2 ث (±300 مللي) بحقول `Pulse` فقط؛ جلسة بلا نشاط 5 د تخرج من `active`.
- **S10.9** 500 زيارة بسرعة ⇒ خلال 2 ث كلها في `page_hits` (عدّ)، بدفعات COPY (≤ 3 عمليات كتابة)، وفي القسم الصحيح للشهر.
- **S10.10** إيقاف التطبيق بعد زيارات بالقناة ⇒ تُكتب قبل الخروج.
- **S10.11** وظيفة الأقسام تُنشئ قسم الشهر القادم، وتشغيلها مرتين لا يفشل؛ زيارة بتاريخ خارج الأقسام تقع في `default` ثم تُنقل.
- **S10.12** التلخيص ليوم مع 3 جلسات (واحدة بمشاهدة واحدة) ⇒ `bounce_rate = 33.3`، وتشغيله مرتين يعطي نفس الصف.
- **S10.13** نسختا API على نفس Redis: زيارة على الأولى ⇒ عميل متصل بالثانية يستلم `hit`؛ `activeHistory` لا يتضاعف (قائد واحد).
- **S10.14** عميل بطيء لا يقرأ ⇒ لا يؤخر عملاء آخرين (قناة `DropOldest`)، ولا تتسرب ذاكرة.
- **S10.15** Redis متوقف ⇒ `POST hits` يبقى 204 والصف يُكتب في القاعدة.
- **S10.16** لا عمود ولا سجل يحتوي IP أو User-Agent (فحص المخطط والسجلات).

## 8. قرارات
**قرّرها المالك:** نفس العقد بالضبط؛ beacon مجهول محدود المعدل؛ قناة + COPY كل 1 ث؛ Redis للحالة الحيّة (hashes، HLL، ZSET، Stream بحد ~1000)؛ تلخيص ليلي؛ REGIONS تكسب `unknown` (لا geo-IP).

**أخذتها أنا (صحّحني):**
- **النبض لكل نسخة** (حساب رخيص من Redis المشترك فالأرقام متطابقة)، و**قائد بقفل Redis** فقط لعيّنات `activeHistory` التي يجب ألا تتكرر.
- `avgSessionSec` و`bounceRate` الحيّة محسوبة **ليوم اليوم** تراكمياً (O(1) لكل زيارة) لا لنافذة النشطين.
- الجلسة تنتهي بعد 30 د خمول، و"نشط الآن" = آخر 5 د.
- `MAXLEN ~ 1000` يكفي لدلاء `live` بدقة حتى ~2.7 زيارة/ث؛ فوق ذلك تنقص الدلاء الأقدم — الحد قابل للضبط `Analytics:StreamMaxLen`.
- `page_hits` بلا PK ولا B-tree (إضافة فقط، COPY)؛ الاستبقاء 13 شهراً للخام، و`daily_stats` للأبد.
- كاتب SSE مخصص بدل `TypedResults.ServerSentEvents` لإخراج `retry:` والتعليقات حرفياً.
- احترام `DNT`/`Sec-GPC`.
- زيارة واحدة لكل طلب beacon (لا دفعات من العميل).

## 9. خارج النطاق
geo-IP، الحملات وUTM التفصيلية، خرائط الحرارة، تتبع الأحداث غير الصفحات (عدا خطوة القمع)، لوحات تقارير تاريخية في الواجهة (الرابط `daily` جاهز لها)، نقل المحاكي (يبقى بديلاً بلا خادم).

## 10. انحرافات/تفاصيل أثناء التنفيذ (المسلَّم، 2026-12-07)
- **اللقطة بسكربت Lua واحد ذرّي** (`snapshot.lua` عبر `EVALSHA`) بدل أنبوب أوامر: بيرجّع العدادات و`feed` (الأحدث أولاً) ودلاء `live` (من نفس مرور `XREVRANGE`) **مع آخر معرّف بالـ stream**؛ الاتصال بيتسجّل عند الوسيط **قبل** بناء اللقطة، وأي `hit` معرّفه ≤ ذاك المعرّف بيُتجاهل (ما بيتعدّ مرتين بالمخفّض) من غير أسطر `id:` (المعرّف داخلي). كاش اللقطة 1 ث لكل نسخة (`Analytics:SnapshotCacheMilliseconds`، 0 بالاختبارات).
- **سكربت الزيارة** `hit.lua` بيرجّع `newSession`؛ بيبني JSON الـ `hit` بنفسه ويكتب بالـ stream الحقلين `h` (الـ JSON) و`at` (ms)؛ معرّف الـ stream من وقت Redis (`*`). `durSum` بيتراكم **ثواني عشرية** (`HINCRBYFLOAT`) فمتوسط الجلسة بيتقرّب مرة وحدة. مفاتيح اليوم بتاخد `EXPIRE` 3 أيام لما بتنشأ (فحص `TTL` لكل مفتاح). `an:{day}:uv` (HyperLogLog) بيتحدّث حسب المواصفة لكنه مش جزء من العقد: الزوار الفريدون الدقيقين بـ `daily_stats.uniques` من القاعدة.
- **القناة المحدودة:** `FullMode=Wait` مع `TryWrite` ⇒ الامتلاء بيرفض الزيارة فوراً (بتنعدّ بـ `PageHitChannel.Dropped` وبتنكتب بالسجل) — نفس أثر `DropWrite`. الكاتب `PageHitBatchWriter` بيفرّغ عند 1000 صف أو بعد ثانية من أول صف، 3 محاولات (200 ث م، 400) ثم إسقاط الدفعة، وعند الإيقاف بيكتب الباقي بدون مهلة.
- **الأقسام:** `AnalyticsPartitionJob` بيشتغل **دايماً عند الإقلاع** (حتى لو `Events:ProcessorEnabled=false`) وحلقاته اليومية (أقسام 00:10، تلخيص 00:20) بتتعطّل بـ `Events:ProcessorEnabled=false` أو `Analytics:JobsEnabled=false`. نقل صفوف `default` بنفس معاملة إنشاء القسم (جدول مؤقت ← `DELETE … RETURNING` ← `CREATE … PARTITION OF` ← إعادة إدراج). الخدمات `AnalyticsPartitions` و`AnalyticsRollup` عامة لتُستدعى بالاختبارات.
- **التلخيص:** `sessions` = عدد الزيارات `new_session` (متل العدّاد الحيّ)، `uniques` = جلسات مميزة، الارتداد والمدة من تجميع لكل جلسة؛ الأيام بلا زيارات ما بتنكتب؛ الساعات بتوقيت الكويت؛ `daily_stats` بـ SQL خام بالـ migration (والكيان `PageHit` فقط للقراءة بـ `ExcludeFromMigrations`)؛ الرد `daily` بيكمّل كل المفاتيح بأصفار.
- **الصلاحية:** `dashboard.view` بتتفحص **عند فتح البث** (403 `Auth.Forbidden`) مش عند إصدار التذكرة (تذكرة `analytics` بتنصدر لأي مسجّل متل بقية النطاقات)؛ التذكرة بتنستهلك قبل الفحص. تجاوز سعة النسخة (`Analytics:MaxConnectionsPerInstance` 1000) ⇒ 503 `Sse.Capacity`.
- **النبض:** `AnalyticsPulseService` لكل نسخة بيشتغل فقط وفي عميل متصل؛ `: keep-alive` كل 15 ث مع النبضات. قائد العيّنات بقفل Redis `an:lock:sampler` (سكربت `sample.lua`: تجديد أو أخذ القفل ثم دفع `active`)، ينتهي بعد 5 ث. وصل `AnalyticsStreamConnection` اتصال Redis مخصّص (RESP2) لـ `XREAD BLOCK 5000`.
- **الاستقبال:** `Content-Type` ما بيتفحص (text/plain أو JSON أو غيره)؛ الحد 2048 بايت بيتقرأ بالـ endpoint (أكبر ⇒ `Analytics.InvalidBody`)؛ `region` غير نصي ⇒ `Analytics.InvalidHit`؛ الروبوت = User-Agent فيه bot/crawl/spider/slurp/headless/facebookexternalhit/bingpreview/lighthouse/pingdom/uptimerobot/monitor. زيارة جلسة قديمة عبر منتصف الليل بتتعدّ لليوم الجديد بدون `newSession`.
- **الردود الإدارية:** `analytics/hits` الـ `at` بالـ ms (متل حدث `hit`) + `sessionId`، المؤشر `(at,id)`، والـ `limit` يُقصّ على 200؛ `analytics/daily` الافتراضي آخر 30 يوماً، حد 400 يوم، `ETag` من المحتوى.
- **الإعدادات** (`Analytics:*`): `StreamMaxLen` 1000، `ChannelCapacity` 10000، `BatchSize` 1000، `FlushMilliseconds` 1000، `SnapshotCacheMilliseconds` 1000، `MaxConnectionsPerUser` 3، `MaxConnectionsPerInstance` 1000، `ClientBuffer` 256، `DevTraffic` (false؛ true بـ `appsettings.Development.json`)، `JobsEnabled`.
- **الاختبارات:** مخفّض `analytics.ts` منقول لـ C# (`AnalyticsReducerOracle`) ويقارن اللقطة بعد تسلسل ثابت من 9 زيارات بساعة وهمية (المشاهدات، الجلسات، الساعات، المصادر…، الدلاء، `feed`، الجلسات النشطة، متوسط الجلسة والارتداد).
