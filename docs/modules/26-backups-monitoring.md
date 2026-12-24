# الجزء 26: النسخ الاحتياطي والمراقبة — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **«مُسلَّم»**.
> جزء بنية تحتية: ما فيه جداول عمل. فيه جدول تشغيلي واحد صغير (`ops.backup_runs`) حتى الـ API يعرف حالة النسخ.
> المرجع: `docker-compose.yml` و`docker-compose.full.yml` (بهالمستودع)، `src/Rawaq.Api/Infrastructure/HealthEndpoints.cs`،
> `src/Rawaq.Infrastructure/Health/*`، إعدادات Serilog بـ `appsettings.json`، و`../rawaq-web/nginx.conf`.

## 1. الهدف
قبل ما نشغّل النظام على سيرفر حقيقي لازم نضمن شغلتين: **إذا خربت القاعدة منرجّعها**، و**إذا وقع شي منعرف قبل الزبون**.
اليوم ما في ولا نسخة احتياطية، والسجلات بتروح على Console وSeq بس، وما في حدا بيراقب الموقع من برّا.

هالجزء بيضيف:
1. **نسخ احتياطي تلقائي** لـ PostgreSQL كل ليلة، مع احتفاظ متدرّج ونسخة مشفّرة خارج السيرفر (اختياري).
2. **اختبار استرجاع تلقائي** كل أسبوع: بيرجّع آخر نسخة بقاعدة مؤقتة وبيتأكد إنها سليمة. النسخة اللي ما بتنرجّع متل ما في نسخة.
3. **فحوص صحة** واضحة (`/health/live` و`/health/ready`) ومراقبة خارجية مجانية للموقع.
4. **مراقبة أخطاء**: سجلات منظّمة مع تدوير، ومتتبّع أخطاء اختياري (Sentry)، وتنبيه إذا فشل النسخ أو الاسترجاع.
5. **دليل تشغيل** (runbook) قصير: شو منعمل وقت المصيبة.

بيعتمد على: 00 (الأساس، فحوص الصحة الموجودة، Serilog). بيستعمل إذا موجود: 18 (`INotifier` لتنبيه الموظفين).
بيلمس لاحقاً: 15 (الملفات المرفوعة لازم تنضاف للنسخ لما ينبني).

## 2. المكوّنات

### 2.1 حاوية النسخ `backup` (جديدة)
| البند | القيمة |
|---|---|
| المكان | `ops/backup/` بهالمستودع: `Dockerfile`، `crontab`، `backup.sh`، `prune.sh`، `offsite.sh`، `restore.sh`، `restore-test.sh`، `lib.sh` |
| الصورة | `FROM postgres:17-alpine` (نفس نسخة السيرفر، فـ `pg_dump` و`pg_restore` متطابقين) + `rclone` + `tzdata` + `gnupg` |
| الجدولة | `crond` تبع busybox، `TZ=Asia/Kuwait` |
| المجلد | volume اسمه `backups` مركّب على `/backups` (`daily/`، `weekly/`، `monthly/`، `logs/`) |
| الاتصال | جوّا شبكة compose على `postgres:5432` — ما بتفتح أي منفذ على الجهاز (فما بتتعارض مع `55432` أو مع erp101-postgres) |
| التعريف | بـ `docker-compose.full.yml` (الإنتاج والتجربة الكاملة)، مش بـ `docker-compose.yml` تبع التطوير |

**الجدول الزمني (توقيت الكويت):**
| المهمة | الوقت | شو بتعمل |
|---|---|---|
| `backup.sh` | كل يوم 03:00 | `pg_dump -Fc -Z 6` ← `daily/rawaq-YYYYMMDD-HHMM.dump` + `.sha256` + `.manifest.json`، بعدين `prune.sh`، بعدين `offsite.sh` |
| `restore-test.sh` | كل سبت 04:30 | بيرجّع آخر نسخة يومية بسيرفر Postgres مؤقت جوّا الحاوية وبيقارن |

**الاحتفاظ (GFS):**
- **يومي:** آخر 7.
- **أسبوعي:** نسخة يوم الجمعة بتنتسخ لـ `weekly/`، آخر 4.
- **شهري:** نسخة يوم 1 بالشهر بتنتسخ لـ `monthly/`، آخر 6.
- النسخ بـ hard link إذا نفس الـ volume (ما بياخد مساحة زيادة).

**ملف البيان `manifest.json`** (بيتولّد مع كل نسخة، حتى اختبار الاسترجاع يقارن عليه):
`{ file, sha256, sizeBytes, startedAt, finishedAt, pgVersion, lastMigration, counts: { "sales.orders": n, "crm.customers": n, "sales.quotes": n, "inventory.stock_items": n, "identity.users": n } }`
- `lastMigration` = آخر `MigrationId` من `public."__EFMigrationsHistory"`.

### 2.2 النسخة خارج السيرفر (اختيارية، مطفية افتراضياً)
- `offsite.sh` بيشتغل بس إذا `BACKUP_OFFSITE_REMOTE` مش فاضي.
- **قبل الرفع الملف بيتشفّر** بـ `gpg --symmetric --cipher-algo AES256` بكلمة سر `BACKUP_ENCRYPTION_PASSPHRASE`. إذا الكلمة فاضية الرفع **بيرفض** وبيسجّل فشل (بيانات زبائن وأرقام تلفونات ما بتطلع بدون تشفير).
- الرفع بـ `rclone copy` لـ `${BACKUP_OFFSITE_REMOTE}:${BACKUP_OFFSITE_PATH}/{daily,weekly,monthly}/`، وبعدها نفس قاعدة الاحتفاظ على الطرف التاني (`rclone delete --min-age` حسب المجلد).
- الطرف التاني أي شي بيدعمه rclone: Backblaze B2، أو أي S3-compatible (Cloudflare R2، Wasabi، AWS S3)، أو Google Drive. الإعداد كله من متغيرات بيئة `RCLONE_CONFIG_<NAME>_*` (ما في ملف إعداد بالمستودع).

### 2.3 الاسترجاع
**`restore.sh <file> [--target <db>] [--yes-overwrite-production]`**
- بيتحقق من الـ `sha256` قبل أي شي. إذا الملف مشفّر (`.gpg`) بيفك تشفيره بالكلمة.
- الهدف الافتراضي قاعدة جديدة `rawaq_restore_YYYYMMDD`. الكتابة فوق `rawaq` نفسها **ممنوعة** إلا مع `--yes-overwrite-production`، وقتها بيطبع تحذير وبيستنى 10 ثواني.
- `pg_restore --clean --if-exists --no-owner --exit-on-error -j 4`.

**`restore-test.sh`** (التلقائي):
1. بيختار آخر نسخة يومية، بيتحقق من الـ `sha256`.
2. بيعمل `initdb` بمجلد مؤقت داخل الحاوية وبيشغّل Postgres على `127.0.0.1:5433` (ما بيلمس سيرفر الإنتاج ولا مساحته).
3. `pg_restore` كامل.
4. فحوص سلامة: آخر migration = `manifest.lastMigration`؛ كل عدد بـ `manifest.counts` مطابق بالضبط؛ استعلام على جدول كبير (`sales.orders` مع join على `sales.order_items`) بيرجع بدون خطأ.
5. بيوقّف السيرفر المؤقت وبيمسح المجلد، وبيسجّل النتيجة.

### 2.4 تسجيل الحالة: `ops.backup_runs` (schema جديد `ops`)
| العمود | النوع |
|---|---|
| `id` | `bigint` identity PK |
| `kind` | `text` CHECK `IN ('backup','offsite','restore_test')` |
| `started_at` / `finished_at` | `timestamptz` |
| `ok` | `boolean NOT NULL` |
| `file` | `text NULL` |
| `size_bytes` | `bigint NULL` |
| `sha256` | `text NULL` |
| `message` | `text NULL` (سبب الفشل، أول 1000 حرف) |

- فهرس `(kind, started_at DESC)`.
- الجدول بتملكه migration الـ API (EF، schema `ops` بـ `Schemas.cs`). السكربتات بتكتب فيه بـ `psql` بنفس مستخدم القاعدة.
- **إذا القاعدة نفسها واقفة** السطر ما بينكتب، فالسكربت كمان بيكتب `logs/runs.jsonl` على الـ volume وبيبعت ping لخدمة "dead-man's switch" (2.6).
- تنظيف: السطور الأقدم من 180 يوم بتنمسح مع `prune.sh`.

### 2.5 فحوص الصحة (تعديلات صغيرة على الموجود)
الموجود: `/health` (Postgres وRedis وتأخر الـ outbox) و`/health/live`.
| الرابط | التغيير |
|---|---|
| `GET /health/live` | بدون تغيير |
| `GET /health/ready` | **جديد**: بس الفحوص الموسومة `ready` (Postgres، Redis، outbox). 503 إذا Unhealthy، 200 إذا Degraded |
| `GET /health` | بيضل متل ما هو + فحص جديد `backup` (وسم `ops`، **مش** `ready`): Degraded إذا آخر نسخة ناجحة أقدم من 26 ساعة أو آخر اختبار استرجاع فشل أو أقدم من 8 أيام |

- فحص الـ backup **ما بيدخل بـ `ready`** عن قصد: نسخة متأخرة ما لازم توقّف الـ API ولا تخلّي Docker يعيد تشغيله.
- **nginx (rawaq-web):** `location = /health/ready` بيمرّر للـ API، حتى المراقبة الخارجية توصل من نفس الدومين. `/health` الكامل **ما بينكشف** للعموم (فيه تفاصيل داخلية).

### 2.6 المراقبة الخارجية (المالك بيجهّزها، مجانية)
**أ. UptimeRobot (أو Better Stack) — هل الموقع شغّال؟**
1. حساب مجاني على uptimerobot.com.
2. **Add New Monitor** ← النوع **HTTP(s)** ← الرابط `https://<الدومين>/health/ready` ← كل 5 دقائق.
3. **Add New Monitor** تاني ← `https://<الدومين>/` (الموقع نفسه).
4. **Alert Contacts**: إيميلك + تطبيق UptimeRobot على الموبايل (إشعار فوري).

**ب. Healthchecks.io — هل النسخ عم ينعمل؟ (dead-man's switch)**
1. حساب مجاني على healthchecks.io ← **Add Check** اسمه `rawaq-backup`، Period = 1 day، Grace = 2 hours.
2. انسخ رابط الـ ping وحطه بـ `BACKUP_HEALTHCHECK_URL`.
3. كرّرها لـ `rawaq-restore-test` (Period = 7 days، Grace = 6 hours) ← `RESTORE_TEST_HEALTHCHECK_URL`.
4. السكربت بيبعت `/start` بالبداية، والرابط عادي عند النجاح، و`/fail` مع آخر 10 KB من السجل عند الفشل. إذا السيرفر كله وقع، الخدمة بتبعتلك إيميل لأنه ما وصلها ping.

### 2.7 السجلات ومتتبّع الأخطاء
- **Seq** بيضل مخزن السجلات الرئيسي (موجود بالـ compose). بالإنتاج: `SEQ_FIRSTRUN_ADMINPASSWORD` إلزامي، والمنفذ ما بينفتح للعموم، وحد احتفاظ 30 يوم (إعداد Retention بـ Seq).
- **ملف محلي مع تدوير:** `Serilog.Sinks.File` على `/app/logs/rawaq-.log`، يومي، آخر 14 ملف، حد 50 MB للملف، بصيغة JSON مضغوطة (`CompactJsonFormatter`)، بس مستوى `Warning` وفوق. هاد احتياطي إذا Seq واقف. volume `apilogs`.
- **سجلات Docker نفسها:** كل الخدمات بـ `logging: { driver: json-file, options: { max-size: "20m", max-file: "5" } }` حتى ما يمتلي القرص.
- **Sentry (اختياري، مطفي افتراضياً):** `Sentry.AspNetCore` + `Sentry.Serilog`. بيشتغل بس إذا `Sentry__Dsn` مش فاضي. أي DSN متوافق مع Sentry بيمشي (sentry.io المجاني، أو GlitchTip المستضاف ذاتياً). بيبعت `Error` وفوق فقط، `SendDefaultPii = false`، وبيشيل الـ headers `Authorization` و`Cookie` وجسم الطلب. `TracesSampleRate = 0`.
- **اختياري للواجهة:** نفس الـ DSN بـ `@sentry/angular` لأخطاء المتصفح — **خارج هالجزء** (بند بالواجهة لاحقاً).

### 2.8 التنبيهات
| الحدث | القناة 1 (دايماً) | القناة 2 (إذا موجودة) |
|---|---|---|
| فشل نسخة / رفع / اختبار استرجاع | سطر بـ `ops.backup_runs` + `logs/runs.jsonl` + ping `/fail` لـ Healthchecks.io (إيميل للمالك من الخدمة) | إشعار داخل النظام عبر `INotifier` (الجزء 18) |
| ما في نسخة ناجحة من 26 ساعة | فحص `backup` بـ `/health` بيصير Degraded + Healthchecks.io بينبّه لحاله | إشعار `INotifier` |
| الموقع واقع | UptimeRobot | — |
| خطأ 500 بالـ API | Seq + الملف | Sentry إذا مفعّل |

- **خدمة `BackupWatchService`** (BackgroundService بالـ API): كل ساعة بتقرأ آخر سطور `ops.backup_runs`. إذا في فشل جديد ما انبلّغ عنه (أو تأخر أكتر من 26 ساعة)، بتنادي `INotifier.Notify(permission: "setup.edit", kind: "ops.backup-failed", ...)` مرة وحدة لكل فشل (`dedupeKey = "backup-run:{id}"`).
- **إذا الجزء 18 مش مبني لسا:** الخدمة بتسجّل `Error` بـ Serilog بس (بيوصل Seq وSentry). ما في إيميل من السيرفر بهالجزء (ما في SMTP بالنظام). التنبيه بالإيميل مضمون من Healthchecks.io.

### 2.9 رابط إداري صغير
| الرابط | الصلاحية | الرد |
|---|---|---|
| `GET /api/v1/ops/backups?take=20` | `setup.view` | `{ lastBackup: {at, ok, sizeBytes, file} , lastOffsite: {...}\|null, lastRestoreTest: {...}\|null, status: "ok"\|"stale"\|"failing", runs: [...] }` |

قراءة فقط. ما في زر "اعمل نسخة هلق" من الواجهة (2.10 R9).

## 3. الإعدادات (متغيرات البيئة)
| المتغير | الافتراضي | الملاحظة |
|---|---|---|
| `BACKUP_SCHEDULE` | `0 3 * * *` | توقيت الكويت |
| `RESTORE_TEST_SCHEDULE` | `30 4 * * 6` | السبت |
| `BACKUP_KEEP_DAILY` / `_WEEKLY` / `_MONTHLY` | `7` / `4` / `6` | |
| `BACKUP_MIN_FREE_MB` | `2048` | إذا المساحة الفاضية أقل، النسخة ما بتبلّش (R4) |
| `BACKUP_ENCRYPTION_PASSPHRASE` | فاضي | إلزامي إذا الرفع مفعّل. **ينحفظ بمكانين برّا السيرفر** (مدير كلمات سر + ورقة) |
| `BACKUP_OFFSITE_REMOTE` | فاضي = محلي فقط | اسم remote بـ rclone، مثلاً `b2` |
| `BACKUP_OFFSITE_PATH` | `rawaq-backups` | |
| `RCLONE_CONFIG_<NAME>_TYPE` + مفاتيحه | — | مثلاً B2: `RCLONE_CONFIG_B2_TYPE=b2`، `_ACCOUNT`، `_KEY` |
| `BACKUP_HEALTHCHECK_URL` / `RESTORE_TEST_HEALTHCHECK_URL` | فاضي | Healthchecks.io |
| `PGHOST` `PGDATABASE` `PGUSER` `PGPASSWORD` | من الـ compose | نفس بيانات القاعدة |
| `Sentry__Dsn` (API) | فاضي = مطفي | |
| `Sentry__Environment` | `production` | |
| `Ops__BackupStaleHours` (API) | `26` | |
| `Ops__RestoreTestStaleDays` (API) | `8` | |

ولا سر بينكتب بالمستودع؛ كلهم من `.env` على السيرفر (فيه `.env.example` بأسماء المتغيرات بس).

## 4. قواعد السلوك وحالات الفشل
| # | القاعدة | السلوك |
|---|---|---|
| R1 | النسخة ما بتنعتبر ناجحة إلا إذا `pg_dump` رجع 0، و`pg_restore --list` قرأ الملف، والـ `sha256` انكتب | غير هيك: الملف بينمسح، `ok=false`، ping `/fail` |
| R2 | الملف بيتكتب باسم مؤقت `.partial` وبيتغيّر اسمه بس بعد النجاح | ما في نسخة نص كاملة بتبيّن كأنها سليمة |
| R3 | ما في نسختين بنفس الوقت | قفل `flock /backups/.lock`؛ التانية بتطلع بـ `ok=false` "already running" |
| R4 | مساحة فاضية أقل من `BACKUP_MIN_FREE_MB` | ما بتبلّش، فشل مسجّل. الاحتفاظ ما بيمسح نسخ زيادة عن العادة ليفضّي مكان |
| R5 | الاحتفاظ ما بيمسح أبداً **آخر نسخة ناجحة** حتى لو أقدم من الحد. والحدود بتنعدّ **بالأيام مو بالملفات**: آخر نسخة من كل يوم، واليوم الأحدث بيحتفظ بكل نسخه (كل نشر للـ API بياخد نسخة) | |
| R6 | الرفع بدون كلمة تشفير | مرفوض، `kind=offsite ok=false` |
| R7 | فشل الرفع ما بيلغي النسخة المحلية | بيتسجّل لحاله؛ المحاولة الجاية بترفع كل اللي ناقص (`rclone copy` ما بيعيد الموجود) |
| R8 | `restore.sh` على `rawaq` بدون `--yes-overwrite-production` | بيرفض وبيطلع بكود 2 |
| R9 | ما في تشغيل نسخة أو استرجاع من الـ API أو الواجهة | السكربتات بس من السيرفر (`docker compose exec backup backup.sh`)؛ أقل سطح هجوم |
| R10 | اختبار الاسترجاع ما بيلمس سيرفر الإنتاج | Postgres مؤقت جوّا حاوية الـ backup على `127.0.0.1:5433` |
| R11 | فحص الـ backup بـ `/health` ما بيأثر على `/health/ready` | Degraded بس |
| R12 | Sentry ما بيستلم بيانات شخصية | `SendDefaultPii=false` + فلترة headers وجسم الطلب |

## 5. سيناريوهات القبول
الـ CI على GitHub واقف حالياً (حد الدفع)، فالسيناريوهات 1–9 بتنفحص بسكربت محلي `ops/backup/test/run-all.sh` بيشغّل الـ stack الكامل بـ compose project منفصل (`-p rawaq-ops-test`) وبدون منافذ على الجهاز. 10–13 اختبارات تكامل عادية بـ Testcontainers.
1. **S26.1** `backup.sh` على قاعدة فيها بيانات التجربة ← ملف `.dump` + `.sha256` + `.manifest.json`، و`pg_restore --list` بيقرأه، وسطر `ok=true` بـ `ops.backup_runs`.
2. **S26.2** إيقاف `postgres` ثم `backup.sh` ← ما في ملف `.dump` ولا `.partial` باقي، وسطر بـ `logs/runs.jsonl` بـ `ok=false` (R1، R2).
3. **S26.3** تشغيل `backup.sh` مرتين سوا ← وحدة بتنجح والتانية "already running" (R3).
4. **S26.4** 10 نسخ يومية وهمية بتواريخ مختلفة (فيها جمعتين وأول شهر) ثم `prune.sh` ← 7 يومي، والأسبوعي والشهري مطابقين للقاعدة (R5).
5. **S26.5** `restore-test.sh` ← نجاح، وكل الأعداد مطابقة للبيان، وسطر `restore_test ok=true`.
6. **S26.6** تخريب بايت بالنسخة ← `restore-test.sh` بيفشل عند فحص الـ `sha256` قبل الاسترجاع.
7. **S26.7** `restore.sh <file>` بدون هدف ← قاعدة `rawaq_restore_YYYYMMDD` جديدة؛ `restore.sh <file> --target rawaq` ← كود 2 وما تغيّر شي (R8).
8. **S26.8** `BACKUP_OFFSITE_REMOTE=local-test` (remote من نوع `local` لمجلد تاني) بدون كلمة تشفير ← رفض (R6)؛ مع كلمة ← ملف `.gpg` بالطرف التاني، وفكّه بنفس الكلمة بيرجّع نفس الـ `sha256`.
9. **S26.9** `BACKUP_HEALTHCHECK_URL` على سيرفر HTTP وهمي ← بيوصله `/start` ثم ping النجاح؛ وبالفشل `/fail`.
10. **S26.10** `GET /health/ready` مع Postgres وRedis شغّالين ← 200؛ مع Redis واقف ← 503.
11. **S26.11** آخر نسخة ناجحة من 30 ساعة ← `/health` بيرجّع 200 مع `backup: Degraded`، و`/health/ready` 200 (R11).
12. **S26.12** `GET /ops/backups` بدون `setup.view` ← 403؛ معها ← آخر النتائج والـ `status` صح (`ok` / `stale` / `failing`).
13. **S26.13** `BackupWatchService` مع سطر فشل جديد ← `INotifier` انطلب مرة وحدة بس حتى لو الخدمة دارت مرتين (إذا 18 مبني؛ غير هيك سطر `Error` بالسجل).
14. **S26.14** `Sentry__Dsn` فاضي ← ما في أي اتصال برّا؛ مليان بـ DSN وهمي ← خطأ 500 مقصود بيوصل بدون header `Authorization`.

## 6. دليل التشغيل (runbook) — بينكتب كملف `docs/RUNBOOK.md`
بيتضمن بالحرف الأوامر لكل حالة:
- **"بدي نسخة هلق"** (قبل تحديث كبير): `docker compose -f docker-compose.yml -f docker-compose.full.yml exec backup backup.sh`.
- **"انمسحت بيانات بالغلط"**: رجّع آخر نسخة لقاعدة جانبية (`restore.sh <file>`)، استخرج السطور الناقصة منها، ولا تكتب فوق الإنتاج.
- **"القاعدة خربت كلها"**: وقّف `api` و`web` ← `restore.sh <file> --target rawaq --yes-overwrite-production` ← شغّل `api` (الـ migrations بتكمل لحالها) ← افحص `/health/ready` ← افتح الإدارة وتأكد من آخر طلب.
- **"السيرفر راح كله"**: سيرفر جديد + Docker ← استنسخ المستودعين ← `.env` من مدير كلمات السر ← `rclone copy` آخر نسخة من الطرف التاني ← فكّ التشفير ← نفس خطوات الاسترجاع.
- **تمرين استرجاع يدوي كل 3 شهور** (غير التلقائي): استرجاع كامل على جهاز تاني بالخطوات فوق، وتسجيل الوقت اللي أخده (الهدف: أقل من ساعة).
- **مشاكل معروفة بجهاز التطوير:** منفذ `55432` بيتعارض مع `erp101-postgres`؛ والـ redis القديم المثبّت على `6379` ما فيه Streams، فالـ API لازم يستعمل حاوية Redis 7 على منفذ تاني (`ConnectionStrings__Cache=127.0.0.1:6390`). حاوية الـ backup ما بتتأثر لأنها ما بتفتح منافذ.
- **أهداف الاسترجاع:** RPO = 24 ساعة (أكتر شي منخسر يوم شغل)؛ RTO = ساعة.

## 7. قرارات
**من المالك:** النسخ الاحتياطي والمراقبة إلزاميين قبل الإطلاق (الفكرة 10 من قائمة الاقتراحات).

**قرارات أخدتها (صحّحني):**
1. **`pg_dump` يومي** وليس نسخ مستمر (WAL archiving / PITR بـ pgBackRest أو WAL-G). يعني RPO = 24 ساعة. لحجم مصنع واحد هاد كافي وأبسط بكتير؛ إذا بدك خسارة أقل من يوم منضيف WAL-G لاحقاً.
2. **حاوية مبنية من `postgres:17-alpine`** وليس صورة جاهزة متل `prodrigestivill/postgres-backup-local`: منضمن تطابق نسخة `pg_dump`، ومنقدر نعمل اختبار الاسترجاع جوّاها بنفس الصورة.
3. **التشفير بـ gpg متماثل** قبل الرفع، وليس rclone crypt: الملف المشفّر بيفتح بأي جهاز عليه gpg بدون إعداد rclone.
4. الأسبوعي **يوم الجمعة** (عطلة نهاية الأسبوع بالكويت، أقل تعديلات) واختبار الاسترجاع **السبت** الصبح.
5. حالة النسخ بجدول **`ops.backup_runs`** بالقاعدة (مش ملف مشترك ولا HTTP بين الحاويات): الـ API بيقرأه بسهولة، والسكربت عنده بيانات الدخول أصلاً. ونسخة احتياطية منه بملف `runs.jsonl` لما تكون القاعدة نفسها المشكلة.
6. **تنبيه الإيميل من Healthchecks.io** وليس من سيرفرنا: بيشتغل حتى لو السيرفر كله وقع، وما بيحتاج SMTP.
7. **Seq بيضل** مخزن السجلات، و**Sentry اختياري** (مطفي). ما ضفنا Grafana/Loki/Prometheus — كتير على مصنع واحد.
8. `/health` الكامل ما بينكشف عبر nginx؛ بس `/health/ready`.
9. ما في صلاحيات جديدة؛ القراءة بـ `setup.view` والتنبيه لأصحاب `setup.edit`.
10. Redis **ما بينسخ**: الكاش بيرجع يتعبّى، وتيار الأحداث مؤقت (وعليه AOF أصلاً). سجلات Seq ما بتنسخ كمان.

## 8. خارج النطاق
النسخ المستمر وPITR؛ نسخ الملفات المرفوعة (بينضاف مع الجزء 15: `rclone sync` لمجلد الملفات بنفس الحاوية)؛ صفحة إعدادات لتغيير الجدولة من الواجهة؛ تشغيل نسخة أو استرجاع من الواجهة؛ مراقبة أداء (APM / traces)؛ Sentry للواجهة؛ إيميل من السيرفر (SMTP)؛ تجهيز السيرفر نفسه (الدومين، HTTPS، الجدار الناري) — بيحتاج مواصفة نشر لحالها.

## 9. الواجهة (rawaq-web) — بعد الباك
- **`nginx.conf`:** `location = /health/ready { proxy_pass $api_upstream/health/ready; }` بدون كاش.
- **صفحة الإعدادات:** بطاقة صغيرة «النسخ الاحتياطي» بصفحة `setup` (صلاحية `setup.view`): آخر نسخة (الوقت والحجم)، آخر رفع خارجي، آخر اختبار استرجاع، ونقطة حالة خضرا/صفرا/حمرا. بدون أزرار.
- إذا الجزء 18 مبني: إشعار «فشل النسخ الاحتياطي» بيوصل لأصحاب `setup.edit` بجرس الإشعارات.

## 10. اللي لازم يجهّزه المالك
| الشي | ليش | إلزامي؟ |
|---|---|---|
| حساب **Healthchecks.io** (مجاني) + رابطين ping | تنبيه بالإيميل إذا النسخ ما انعمل | منصوح فيه بقوة |
| حساب **UptimeRobot** (مجاني) | تنبيه إذا الموقع وقع | منصوح فيه بقوة |
| حساب تخزين خارجي: **Backblaze B2** (أول 10 GB مجاني) أو Cloudflare R2 أو Google Drive + مفاتيح الوصول | نسخة برّا السيرفر | منصوح فيه (بدونه النسخ على نفس السيرفر بس) |
| **كلمة سر التشفير** محفوظة بمكانين برّا السيرفر | بدونها النسخة الخارجية ما بتنفتح أبداً | إلزامي إذا في رفع خارجي |
| حساب **Sentry** (المجاني بيكفي) أو GlitchTip | تتبّع الأخطاء | اختياري |
| كلمة سر أدمن Seq للإنتاج | حماية السجلات | إلزامي بالإنتاج |

## 12. انحرافات أثناء التنفيذ
- **جدول سجل الـ migrations:** بالكود الفعلي اسمه `public.__ef_migrations_history` وعموده `migration_id` (مش `__EFMigrationsHistory`/`MigrationId`)؛ السكربتات بتستعمل الاسم الفعلي.
- **الصورة:** `rclone` بيننسخ من الصورة الرسمية `rclone/rclone:1.68` (multi-stage) بدل حزمة alpine، لأنّ حزمة alpine فشلت بالفك (I/O error) على Docker المحلي. والسكربتات بتشتغل بـ bash (مش sh) وبتستعمل `gosu` (موجود بالصورة) لتشغيل Postgres المؤقت.
- **التوافق مع الـ snapshot:** الأعداد بالـ manifest بتتاخد بنفس جلسة `REPEATABLE READ` اللي بياخد منها `pg_dump --snapshot`، فبتطابق النسخة للسطر حتى لو انكتب شي وقت النسخ.
- **الجداول بالـ manifest:** اسمها `sales.orders`... كما بالمواصفة؛ وفحص الـ join على `sales.order_items.order_id`.
- **ملف الـ sha256:** `rawaq-X.sha256` (مش `.dump.sha256`)، والرفع الخارجي بيرفع معه الـ `.sha256` (غير مشفّر) حتى `restore.sh` يتحقق من النسخة المفكوكة؛ `restore.sh` بيرفض ملف بلا `.sha256`.
- **الحالة بدون سجل:** إذا ما انسجّل أي تشغيل (مثلاً التطوير بدون حاوية backup) فحص `backup` بـ `/health` بيرجّع Healthy ("No backup run was recorded yet") حتى ما يتعطّل `/health` الموجود؛ بينما `GET /ops/backups` بيرجّع `status: "stale"`. وأي رفع خارجي أو اختبار استرجاع فاشل بيعطي `failing` (مش بس النسخة).
- **اختبارات S26.1–S26.9:** `ops/backup/test/run-all.sh` بيشغّل الصورة الحقيقية على Postgres مؤقت بشبكة Docker خاصة (بدون منافذ) مع مخطط مصغّر (`fixtures.sql`) بدل الـ stack الكامل بـ compose (45 فحص، كلها ناجحة). وجرّبنا النسخ والاسترجاع كمان على مخطط الـ API الحقيقي (migrations) بقاعدة مؤقتة.
- **INotifier (الجزء 18) مش مبني:** (تم بالجزء 23: `NotifyingBackupAlerts`، انظر 23 §12) `BackupWatchService` بينادي `IBackupAlerts` والتنفيذ الحالي `LoggingBackupAlerts` (سطر `Error`)؛ TODO بالكود لاستبداله بـ `INotifier`. التكرار بيتمنع بالذاكرة (`backup-run:{id}`)؛ التنبيه "قديم" مرة لكل فترة.
- **Seq:** `SEQ_FIRSTRUN_ADMINPASSWORD` بيتقرأ من `.env` بس مش إلزامي بالـ compose حتى ما تتعطّل تجربة الـ stack الكامل؛ الإلزام مكتوب بالـ runbook وبـ `.env.example`.
- **ملف السجل:** `logs/rawaq-.log` نسبي لمجلد التشغيل (`/app/logs` بالحاوية، مع `chown` للمستخدم غير الجذر).
- **تحديث حزمة:** `Microsoft.Bcl.Cryptography` (انتقالية من JwtBearer) رُفعت لـ 10.0.16 بـ `CentralPackageTransitivePinningEnabled` لأنّ التنبيه NU1903 (ثغرة معروفة) كان بيكسر البناء أصلاً.
- **الواجهة:** بطاقة النسخ الاحتياطي صفحة `setup/backups` جديدة (نفس نمط صفحات الإعدادات)، و`nginx.conf` بيمرّر `/health/ready` فقط؛ الجرس (إشعار داخل النظام) لما ينبني الجزء 18.
- **ما انعمل:** اختبار Sentry على سيرفر Sentry حقيقي (بس transport وهمي)، وrclone مع B2 فعلي.
