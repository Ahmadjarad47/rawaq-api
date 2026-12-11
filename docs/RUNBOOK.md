# دليل التشغيل (Runbook): شو منعمل وقت المصيبة

> الجزء 26 ([المواصفة](modules/26-backups-monitoring.md)). كل الأوامر من مجلد المستودع على السيرفر.
> اختصار الأمر المتكرر: `DC="docker compose -f docker-compose.yml -f docker-compose.full.yml"`

**أهداف الاسترجاع:** RPO = 24 ساعة (أكتر شي منخسر يوم شغل)، RTO = ساعة.

## نظرة سريعة: شو بيشتغل لحاله
| الشي | متى | وين النتيجة |
|---|---|---|
| نسخة `pg_dump` | كل يوم 03:00 توقيت الكويت | volume `backups` ← `daily/` ثم `weekly/` (الجمعة) و`monthly/` (يوم 1) |
| اختبار استرجاع | كل سبت 04:30 | سطر `restore_test` بالجدول، وبيرجّع آخر نسخة بقاعدة مؤقتة جوّا الحاوية |
| رفع خارجي مشفّر (اختياري) | بعد كل نسخة | `BACKUP_OFFSITE_REMOTE` ليس فاضي |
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
3. `.env` من مدير كلمات السر (فيه `BACKUP_ENCRYPTION_PASSPHRASE` وإعدادات rclone).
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
7. شغّل الباقي: `$DC up -d --build`، افحص `/health/ready`.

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
Redis (الكاش بيرجع يتعبّى والتيار مؤقت)، وسجلات Seq، والملفات المرفوعة (بينضاف مع الجزء 15: `rclone sync` لمجلد الملفات بنفس الحاوية).
