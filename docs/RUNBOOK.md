# دليل التشغيل (Runbook): شو منعمل وقت المصيبة

> الجزء 26 ([المواصفة](modules/26-backups-monitoring.md))، والجزء 28 لملفات MinIO ([المواصفة](modules/28-product-media.md)). كل الأوامر من مجلد المستودع على السيرفر.
> اختصار الأمر المتكرر: `DC="docker compose -f docker-compose.yml -f docker-compose.full.yml"`

**أهداف الاسترجاع:** RPO = 24 ساعة (أكتر شي منخسر يوم شغل)، RTO = ساعة.

## نظرة سريعة: شو بيشتغل لحاله
| الشي | متى | وين النتيجة |
|---|---|---|
| نسخة `pg_dump` | كل يوم 03:00 توقيت الكويت | volume `backups` ← `daily/` ثم `weekly/` (الجمعة) و`monthly/` (يوم 1) |
| اختبار استرجاع | كل سبت 04:30 | سطر `restore_test` بالجدول، وبيرجّع آخر نسخة بقاعدة مؤقتة جوّا الحاوية |
| رفع خارجي مشفّر (اختياري) | بعد كل نسخة | `BACKUP_OFFSITE_REMOTE` ليس فاضي |
| نسخة ملفات الـ bucket `rawaq-files` (الجزء 28: المرفقات وصور المنتجات ومجسّماتها) | بعد كل نسخة (`files.sh`) | `rclone sync` بمستخدم القراءة `MINIO_BACKUP_KEY`: مشفّرة على `$BACKUP_OFFSITE_REMOTE:$BACKUP_OFFSITE_PATH/files/` (`mirror` والمنشال منها بـ `deleted/<تاريخ>` 30 يوم)، أو بدون remote خارجي على `/backups/files/` (والمنشال بـ `/backups/files-deleted/<تاريخ>`). bucket فاضي والنسخة مليانة ← مرفوض؛ أكتر من 10% (100 بالأقل) بتشغيلة وحدة ← بتوقف |
| حالة النسخ | بأي وقت | `GET /api/v1/ops/backups` (صلاحية `setup.view`) وبطاقة «النسخ الاحتياطي» بصفحة الإعدادات |

الاحتفاظ: 7 يومي، 4 أسبوعي، 6 شهري. آخر نسخة ناجحة ما بتنمسح أبداً.

## 1) «بدي نسخة هلق» (قبل تحديث كبير)
```bash
$DC exec backup backup.sh
```
بيطلع سطر `backup ok: rawaq-YYYYMMDD-HHMM.dump`. الملف بـ `/backups/daily/`. إذا طلع `FAILED` اقرأ السبب بنفس السطر (أو `$DC exec backup tail -n 50 /backups/logs/backup.log`).

شوف النسخ الموجودة:
```bash
$DC exec backup ls -lh /backups/daily /backups/weekly /backups/monthly
```

## 2) «انمسحت بيانات بالغلط»
لا تكتب فوق الإنتاج. رجّع آخر نسخة لقاعدة جانبية، وطلّع منها السطور الناقصة، ورجّعها بالنظام:
```bash
$DC exec backup restore.sh rawaq-20261210-0300.dump           # بيعمل قاعدة rawaq_restore_YYYYMMDD
$DC exec postgres psql -U rawaq -d rawaq_restore_20261211      # استعلم وانسخ السطور المطلوبة
```
بعد ما تخلص: `$DC exec postgres dropdb -U rawaq rawaq_restore_20261211`.

## 3) «القاعدة خربت كلها»
1. وقّف الـ API والواجهة: `$DC stop api web`
2. اختار آخر نسخة سليمة: `$DC exec backup ls -t /backups/daily`
3. الاسترجاع فوق الإنتاج (بيستنى 10 ثواني ويطبع تحذير):
   ```bash
   $DC exec backup restore.sh rawaq-20261210-0300.dump --target rawaq --yes-overwrite-production
   ```
   بدون `--yes-overwrite-production` السكربت بيرفض (كود 2) وما بيتغيّر شي.
4. شغّل الـ API: `$DC start api web` (الـ migrations الأحدث بتكمل لحالها).
5. افحص `curl -fsS http://localhost:8080/health/ready` (لازم 200).
6. افتح الإدارة وتأكد من آخر طلب وآخر عرض سعر. اللي انعمل بعد وقت النسخة ضايع (RPO 24 ساعة).

## 4) «السيرفر راح كله»
1. سيرفر جديد + Docker.
2. استنسخ المستودعين (`rawaq-api` و`rawaq-web`) جنب بعض.
3. `.env` من مدير كلمات السر (فيه `BACKUP_ENCRYPTION_PASSPHRASE` وإعدادات rclone ومفاتيح MinIO الستة).
4. شغّل القاعدة والـ backup فقط: `$DC up -d postgres backup`.
5. حمّل آخر نسخة من الطرف التاني (الملف المشفّر `.dump.gpg` ومعه `.sha256`) لجوّا الـ volume:
   ```bash
   $DC exec backup bash -c 'rclone copy "$BACKUP_OFFSITE_REMOTE:$BACKUP_OFFSITE_PATH/daily/" /backups/restore-from-offsite/ --include "rawaq-20261210-*"'
   ```
   (شوف الأسماء بـ `rclone lsf "$BACKUP_OFFSITE_REMOTE:$BACKUP_OFFSITE_PATH/daily/"` من نفس الحاوية.)
6. الاسترجاع بيفك التشفير بالكلمة بنفسه (بيطلب `.sha256` جنب الملف):
   ```bash
   $DC exec backup restore.sh /backups/restore-from-offsite/rawaq-20261210-0300.dump.gpg --target rawaq --yes-overwrite-production
   ```
   حتى بدون الحاوية: `gpg --decrypt rawaq-X.dump.gpg > rawaq-X.dump` على أي جهاز عليه gpg، ثم `pg_restore`.
7. الملفات (الجزء 28): MinIO فاضي، فرجّع نسخة الـ bucket المشفّرة من الطرف التاني (بنفس الكلمة)، وبعدين ارفعها بمستخدم الـ root.
   **وقّف حاوية الـ backup لحد ما يخلص الـ mirror**: نسخة الليل (03:00) على bucket نصّه راجع كانت بتنقل نص النسخة لـ `deleted/`.
   (`files.sh` بيرفض لحاله bucket فاضي وبينقل 10% بالكتير بالتشغيلة، بس لا تعتمد عليه هون.) الأوامر بحاويات لمرة وحدة (`run --rm`)، مش `exec`:
   ```bash
   $DC stop backup                               # ما في cron لحد ما يخلص الـ mirror
   $DC up -d minio minio-init
   $DC run --rm --no-deps --entrypoint bash backup -c 'export RCLONE_CONFIG_FILESCRYPT_TYPE=crypt RCLONE_CONFIG_FILESCRYPT_REMOTE="$BACKUP_OFFSITE_REMOTE:${BACKUP_OFFSITE_PATH%/}/files" RCLONE_CONFIG_FILESCRYPT_PASSWORD="$(printf %s "$BACKUP_ENCRYPTION_PASSPHRASE" | rclone obscure -)"; rclone copy filescrypt:mirror /backups/files-restore/'
   $DC run --rm --no-deps -v rawaq-api_backups:/backups:ro --entrypoint sh minio-init -c 'mc alias set rawaq "$MINIO_URL" "$MINIO_ROOT_USER" "$MINIO_ROOT_PASSWORD" && mc mirror /backups/files-restore rawaq/rawaq-files'
   $DC start backup                              # بس بعد ما يخلص الأمر اللي قبله بنجاح
   ```
   ملف انشال من النسخة بتشغيلة سابقة بيكون بـ `filescrypt:deleted/<تاريخ>/` (30 يوم). السيرفر نفسه سليم والملفات بس انمسحت؟ الـ versioning بيرجّعها 30 يوم؛
   وبدون remote خارجي النسخة بـ `/backups/files/` (والمنشال منها بـ `/backups/files-deleted/<تاريخ>/`): استعمل الأمر الأخير على هالمجلد.
8. شغّل الباقي: `$DC up -d --build`، افحص `/health/ready`.

## 5) تمرين استرجاع يدوي كل 3 شهور
غير التلقائي: استرجاع كامل على جهاز تاني بخطوات 4 فوق، وسجّل الوقت اللي أخده. **الهدف: أقل من ساعة.**

## 6) التنبيهات (شو بيوصلك ومنين)
| الحدث | وين بتعرف |
|---|---|
| فشل نسخة أو رفع أو اختبار استرجاع | إيميل من Healthchecks.io (`/fail` مع آخر 10 KB من السجل)، وسطر بـ `ops.backup_runs`، وسطر `Error` بـ Seq |
| ما في نسخة ناجحة من 26 ساعة | Healthchecks.io لحاله، و`/health` بيصير `backup: Degraded`، و`BackupWatchService` بيسجّل `Error` |
| الموقع واقع | UptimeRobot على `https://<الدومين>/health/ready` |
| خطأ 500 بالـ API | Seq والملف `/app/logs/rawaq-.log`، وSentry إذا مفعّل |

لسا ما في إشعار داخل النظام (الجزء 18 `INotifier` مش مبني): الخدمة بتسجّل `Error` بالسجل بس. التوصيل جاهز بـ `IBackupAlerts` (TODO مكتوب بالكود).

## 7) تجهيز المراقبة (المالك، مرة وحدة)
1. **UptimeRobot:** حساب مجاني ← Add New Monitor ← HTTP(s) ← `https://<الدومين>/health/ready` كل 5 دقائق. ثاني واحد لـ `https://<الدومين>/`. Alert Contacts: إيميلك + تطبيق الموبايل.
2. **Healthchecks.io:** Check اسمه `rawaq-backup` (Period 1 day، Grace 2 hours) ← رابط الـ ping بـ `BACKUP_HEALTHCHECK_URL`؛ وCheck اسمه `rawaq-restore-test` (Period 7 days، Grace 6 hours) ← `RESTORE_TEST_HEALTHCHECK_URL`.
3. **التخزين الخارجي (اختياري بس منصوح فيه):** Backblaze B2 (أول 10 GB مجاني): `BACKUP_OFFSITE_REMOTE=b2` و`RCLONE_CONFIG_B2_TYPE=b2` و`RCLONE_CONFIG_B2_ACCOUNT` و`RCLONE_CONFIG_B2_KEY`، و**`BACKUP_ENCRYPTION_PASSPHRASE` محفوظة بمكانين برّا السيرفر (مدير كلمات سر + ورقة)**. بدونها الرفع مرفوض، وبدونها النسخة الخارجية ما بتنفتح أبداً.
4. **Sentry (اختياري):** `SENTRY_DSN` بـ `.env` (sentry.io أو GlitchTip). بيبعت `Error` وفوق، بدون بيانات شخصية وبدون `Authorization` و`Cookie` وجسم الطلب.
5. **Seq:** `SEQ_FIRSTRUN_ADMINPASSWORD` إلزامي بالإنتاج قبل أول تشغيل، المنفذ ما بينفتح للعموم، وSettings ← Retention = 30 يوم.

## 8) فحص الحاوية وسجلاتها
```bash
$DC ps backup                                  # لازم healthy
$DC logs --tail 50 backup                      # آخر تشغيل
$DC exec backup tail -n 20 /backups/logs/runs.jsonl    # سجل التشغيلات حتى لو القاعدة واقفة
$DC exec backup restore-test.sh                # اختبار استرجاع هلق (بيأخذ دقائق حسب الحجم)
```

## 9) مشاكل معروفة بجهاز التطوير
- المنفذ `55432` بيتعارض مع `erp101-postgres`.
- الـ redis القديم المثبّت على `6379` ما فيه Streams، فالـ API لازم يستعمل حاوية Redis 7 على منفذ تاني (`ConnectionStrings__Cache=127.0.0.1:6390`).
- حاوية الـ backup ما بتفتح أي منفذ، فما بتتأثر.
- حاوية `backup` بتنعرّف بـ `docker-compose.full.yml` بس، مش بـ `docker-compose.yml` تبع التطوير؛ بدون الحاوية جدول `ops.backup_runs` فاضي و`status` بـ `/ops/backups` بيطلع `stale`.

## 10) ما بيتنسخ
Redis (الكاش بيرجع يتعبّى والتيار مؤقت)، وسجلات Seq. الملفات المرفوعة صارت بتنتسخ من الجزء 28 (شوف «نظرة سريعة»)، والـ versioning بالـ bucket بيحفظ أي ملف انمسح أو انكتب فوقه 30 يوم.

## 11) نقل ملفات الجزء 15 إلى MinIO
> مرة وحدة، لما ينزل الجزء 28 على السيرفر ([المواصفة §2.6](modules/28-product-media.md)). الـ volume `apifiles` فيه **ملفات زبائن حقيقية** (صور، مستندات، تواقيع).
> **الأداة:** `files migrate` بصورة الـ API نفسها وإعداداتها (`$DC run --rm --no-deps api files migrate …`). بتمشي على سطور `files.attachments` (والمحذوفة ناعماً) وبعدين على أي ملف يتيم بالمجلد،
> وبتقرا كل ملف من MinIO بعد الرفع وبتقارن الـ sha256. **ما بتمسح شي من المصدر أبداً**، والتشغيلة التانية بتنقل الفرق بس. بتطبع سطر لكل مشكلة وبعدين الملخص
> (`copied … skipped … missing … mismatched … orphans …: OK`). **exit 0** = تمام، **2** = في ملف ناقص أو مختلف (المفتاح بالسطر): وقّف وافحص قبل ما تكمّل.
>
> **قبل ما تبلّش:** بـ `.env` القيم الستة `MINIO_ROOT_USER`…`MINIO_BACKUP_SECRET` (كل وحدة `openssl rand -hex 20`، ومحفوظة بمدير كلمات السر)، و`FILES_PROVIDER` و`APIFILES_MODE` فاضيين.
> اسم الـ volume تحت `rawaq-api_apifiles` (اسم المجلد + `_apifiles`)؛ تأكد بـ `docker volume ls | grep apifiles`.

**1. نسخة احتياطية قبل أي شي** (الـ API شغّال عادي): dump القاعدة، وبعدين أرشيف `tar` للـ volume، مشفّر على الـ remote الخارجي، وبيتفتح من هناك للتأكد:
```bash
$DC exec backup backup.sh                      # لازم يطلع «backup ok: rawaq-….dump»
$DC run --rm --no-deps -v rawaq-api_apifiles:/apifiles:ro --entrypoint bash backup -c '
set -euo pipefail
[ -n "${BACKUP_ENCRYPTION_PASSPHRASE:-}" ] || { echo "set BACKUP_ENCRYPTION_PASSPHRASE"; exit 1; }
f=/backups/apifiles-$(date +%Y%m%d-%H%M).tar.gz
tar czf "$f" -C /apifiles .
n=$(tar tzf "$f" | wc -l | tr -d " ")
echo "archive: $f, $n entries"
printf %s "$BACKUP_ENCRYPTION_PASSPHRASE" | gpg --batch --yes --quiet --pinentry-mode loopback --passphrase-fd 0 --symmetric --cipher-algo AES256 -o "$f.gpg" "$f"
rclone copy "$f.gpg" "$BACKUP_OFFSITE_REMOTE:$BACKUP_OFFSITE_PATH/apifiles/"
rclone cat "$BACKUP_OFFSITE_REMOTE:$BACKUP_OFFSITE_PATH/apifiles/${f##*/}.gpg" > /tmp/check.gpg
m=$(printf %s "$BACKUP_ENCRYPTION_PASSPHRASE" | gpg --batch --quiet --pinentry-mode loopback --passphrase-fd 0 --decrypt /tmp/check.gpg | tar tz | wc -l | tr -d " ")
rm -f /tmp/check.gpg
[ "$m" = "$n" ] || { echo "off-site copy has $m entries, the archive $n: keep $f and check"; exit 1; }
rm -f "$f"
echo "off-site copy opens, $m entries; plaintext $f removed (the encrypted $f.gpg stays)"'
```
لازم يطلع السطر الأخير «off-site copy opens». السكربت بيوقف من أول سطر إذا `BACKUP_ENCRYPTION_PASSPHRASE` فاضي، وما بيمسح الأرشيف المكشوف (`.tar.gz`، **ملفات زبائن بدون تشفير**)
إلا بعد ما النسخة الخارجية تنفتح بنفس عدد الـ entries.
**بدون remote خارجي:** السكربت بيوقف عند `rclone` والأرشيفين بيضلوا بـ `/backups/`. انسخ **المشفّر** لبرّا السيرفر (`docker cp rawaq-backup:/backups/apifiles-….tar.gz.gpg .`
ثم `scp`، وامسح النسخة اللي انعملت بمجلدك)، وافتحه هناك (`gpg --decrypt … | tar tz | wc -l`، نفس العدد). بعدها امسح النسختين المحليتين من السيرفر:
`$DC exec backup rm -f /backups/apifiles-….tar.gz /backups/apifiles-….tar.gz.gpg`.

**2. نقل أول والنظام شغّال** (بدون توقف؛ الـ API الشغّال لسا على المحلي لأنو ما رح ينعاد إنشاؤه هون):
```bash
git pull                                      # كود الجزء 28: الـ API والـ compose والسكربتات
git -C ../rawaq-web pull                      # والواجهة (nginx.conf الجديد: كاش الصور، رفع المجسّم 27m، model.glb من الـ API)؛ بتنبنى بالخطوة 4
$DC build api                                 # الصورة الجديدة بس؛ الحاوية الشغّالة ما بتتغيّر
$DC up -d minio minio-init                    # MinIO والتجهيز (bucket خاص بـ versioning، مستخدم الـ API ومستخدم النسخ)
$DC ps -a minio minio-init                    # minio: healthy، minio-init: Exited (0)
$DC run --rm --no-deps api files migrate      # النسخ الأول، لازم exit 0
```

**3. نافذة صيانة قصيرة** (دقايق، برّا الدوام). nginx بيرجّع 502 لـ `/api`، والموقع العام المولّد بيضل شغّال:
```bash
$DC stop api
$DC run --rm --no-deps api files migrate                  # الفرق بس (اللي انرفع من الخطوة 2)؛ الباقي skipped
$DC run --rm --no-deps api files migrate --verify-only    # لازم «missing 0, mismatched 0 … : OK» وexit 0
echo "exit $?"
```
إذا الفحص طلّع أي سطر أو exit 2: لا تكمّل. `$DC start api` (لسا على المحلي) وافحص المفتاح اللي انطبع.

**حالة معروفة: `missing … (attachment <id>): not in the source nor in the target` لسطر محذوف ناعماً.** افحص السطر:
```bash
$DC exec postgres psql -U rawaq -d rawaq -c "SELECT id, deleted_at, storage_key FROM files.attachments WHERE id = '<id>'"
```
- `deleted_at` فاضي (مرفق حيّ): **ملف زبون ناقص**. دوّر عليه بنسخة أقدم للـ volume أو للسيرفر القديم، ورجّعه للـ volume بنفس المفتاح، وبعدين أعد الخطوة 3.
  ما لقيته بأي مكان: وقّف وارجع للمالك قبل أي حذف.
- `deleted_at` أقدم من 30 يوم: تنظيف المرفقات (R17) شال الملف وحفظ السطر فشل؛ تنظيف الليلة الجاية بيشيل السطر. شغّله هلق: `$DC start api`، ومن الإدارة
  المهام اليومية ← «تنظيف المرفقات المحذوفة» ← تشغيل (أو `POST /api/v1/daily-tasks/files-cleanup/run`)، وبعدين أعد الخطوة 3 من أولها.
- `deleted_at` أحدث من 30 يوم والملف مش بالـ volume ولا بأي نسخة أقدم: الملف ضايع من قبل النقل وما حدا بيشوفه (المرفق محذوف). سجّل الـ id والمفتاح،
  واحذف السطر بإيدك (سجل التدقيق بيضل): `DELETE FROM files.attachments WHERE id = '<id>' AND deleted_at IS NOT NULL;`، وأعد الخطوة 3 لحد ما يطلع exit 0.

**4. التحويل:** `Files__Provider` صار `s3` افتراضياً، والـ volume بيتركّب للقراءة بس. الواجهة بتنبنى من `../rawaq-web` اللي سحبته بالخطوة 2
(تأكد: `git -C ../rawaq-web log -1 --oneline` لازم يكون كود الجزء 28، وإلا الواجهة بتطلع بالـ nginx القديم):
```bash
$DC up -d --build                             # الـ API على MinIO، الواجهة (nginx الجديد) بكاش الصور، والـ backup بنسخ الـ bucket
$DC ps                                        # api وminio: healthy، minio-init: Exited (0)
$DC exec backup files.sh                      # «files copy ok: bucket rawaq-files -> …»
```
فحص يدوي من الإدارة: افتح طلب عليه مرفقات قديمة ← افتح صورة قديمة ومصغّرتها ومستند PDF؛ وارفع صورة جديدة وافتحها. كلهم لازم يفتحوا.

**5. الرجوع (إذا لزم):** اللي انرفع على MinIO بعد التحويل بيرجع للمحلي، والـ volume بيرجع للكتابة:
```bash
$DC stop api
# بـ .env:  FILES_PROVIDER=local  و  APIFILES_MODE=rw
$DC run --rm --no-deps api files migrate --reverse                 # لازم exit 0
$DC run --rm --no-deps api files migrate --reverse --verify-only   # لازم exit 0
$DC up -d api
```
بعد ما ينحلّ السبب، ارجع للتحويل بنفس الخطوتين 3 و4 (فضّي `FILES_PROVIDER` و`APIFILES_MODE` بـ `.env` قبل الخطوة 4).

**6. بعد 30 يوم من التحويل:** الـ volume `apifiles` بيضل مركّب للقراءة بس هالمدة (للرجوع)، وبعدين بينشال **بإيدك** بعد نسخة ناجحة للـ bucket وفحص أخير:
```bash
$DC exec backup backup.sh                     # «backup ok» و«files copy ok»
$DC run --rm --no-deps api files migrate --verify-only --rows-only   # لازم exit 0
```
`--rows-only` بيفحص ملفات السطور بس: سطور `info … (orphan)` طبيعية ومش فشل (ملفات يتيمة بالمحلي نظّفها MinIO بعد التحويل). إذا exit 0:
```bash
$DC rm -sf api                                # حتى ينفك الـ volume (دقيقة توقف)
docker volume rm rawaq-api_apifiles
$DC up -d api                                 # بيتركّب volume فاضي للقراءة بس، ما بيضر
```
الأرشيف المشفّر من الخطوة 1 بيضل على الـ remote الخارجي.

## 12) تحديث صورة MinIO (الـ digest المثبّت)
الصورة مثبّتة بـ digest بمكانين لازم يضلوا متطابقين: `docker-compose.yml` (`minio` و`minio-init`) و`tests/Rawaq.IntegrationTests/Infrastructure/MinioImages.cs`.
لما بدك تحدّث (إصلاح أمني أو كل كم شهر)، على جهاز التطوير:
```bash
docker pull cgr.dev/chainguard/minio:latest
docker inspect --format '{{index .RepoDigests 0}}' cgr.dev/chainguard/minio:latest   # cgr.dev/chainguard/minio@sha256:…
```
1. حط الـ digest الجديد مكان القديم بـ `docker-compose.yml` (السطرين) وبـ `MinioImages.Server`، وحدّث التاريخ بتعليق `MinioImages` وسطر «صورة MinIO» بالمواصفة 28 §13.
2. شغّل اختبارات MinIO على الصورة الجديدة (`init.sh` مرتين، السياسات، الـ versioning، والقائمة بصفحات):
   `dotnet test tests/Rawaq.IntegrationTests --filter "FullyQualifiedName~S3FileStoreTests|FullyQualifiedName~FileStoreHealthTests"`. لازم كلهم ينجحوا، وإلا لا تحدّث.
3. commit، وعلى السيرفر: `git pull` ثم `$DC up -d minio minio-init` (بيسحب الصورة الجديدة وبيعيد التجهيز، البيانات بالـ volume ما بتتأثر)،
   و`$DC ps -a minio minio-init api` (minio: healthy، minio-init: Exited (0)، api: healthy)، و`curl -fsS http://localhost:8080/health/ready` لازم 200 (فيه فحص `files`).
