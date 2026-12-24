# الجزء 18: التنبيهات والرسائل وملخص الصبح — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **مُسلَّم** (2026-12-11).
> المرجع من الواجهة (للفهم فقط): `features/admin/shell/admin-shell.*` (الشريط العلوي، مكان الجرس)، `core/live-events.service.ts` (SSE)،
> `features/admin/dashboard/*` (بطاقات اللوحة)، `features/admin/setup/*` (صفحات الإعدادات).
> المرجع من الباك: `Infrastructure/Identity/SessionCleanupService.cs` (نمط الخدمة الليلية وقفل `pg_try_advisory_lock`)،
> `Infrastructure/Outbox/*` و`Infrastructure/Events/EventStreamBroker.cs` (البث)، `Application/Abstractions/Events/TopicPermissions.cs`،
> `Domain/Crm/PhoneKey.cs`، أجزاء 09 (المؤشرات) و08 (المهام).

## 1. الهدف
اليوم النظام ما بيحكي مع حدا: المعلومة موجودة بس لازم حدا يفوت يدوّر عليها. هالجزء هو **أساس التواصل** لكل الأجزاء الجاية:
- **تنبيهات داخلية للموظفين** (جرس بالشريط العلوي): كل تنبيه موجّه لصلاحية أو لمستخدم، وبيوصل فوراً عبر SSE.
- **رسائل للعملاء** بقوالب عربي/إنجليزي. القناة الافتراضية **يدوية**: السيرفر بيجهّز رابط `wa.me` جاهز بالنص، والموظف بيبعته من واتسابه وبيضغط «تم الإرسال». قنوات WhatsApp Cloud API والإيميل مبنية بس **مطفية** لحد ما تنحط المفاتيح.
- **مُشغّل المهام اليومية** (`DailyTaskRunner`): مكان واحد بتسجّل فيه الأجزاء مهامها اليومية (متابعة العروض 22، تنبيه الهامش 23، تذكير الصيانة 19، ...)، وبيشغّل كل مهمة **مرة وحدة باليوم** حتى لو في أكتر من نسخة API.
- **ملخص الصبح** (فكرة 7): أول مهمة يومية. تنبيه واحد الصبح لأصحاب `dashboard.view` (وإيميل اختياري) فيه الطلبات المتأخرة، والمقبوض مبارح، والمخزون الناقص، ومهام التوصيل والتركيب اليوم، والعروض اللي بدها متابعة. **بقواعد ثابتة، بدون ذكاء اصطناعي.**

بيعتمد على: 00 (outbox وSSE والتدقيق)، 01 (المستخدمين والصلاحيات)، 02 (الإعدادات)، 04 (العملاء)، 06 و07 و08 (مصادر الملخص)، 09 (تعريفات المتأخر والناقص).
بيستعمله: 19 (الضمان والصيانة)، 22 (متابعة العروض)، 23 (تنبيه الهامش)، 25 (التقييمات)، وأي جزء بيحتاج يبعت تنبيه أو رسالة.

## 2. الجداول — schema `messaging` (جديد)

| الجدول | الأعمدة | القيود |
|---|---|---|
| `notifications` | `id uuid` (v7)، `kind text`، `severity text` (`info`\|`warn`\|`bad`)، `title_ar text`، `title_en text`، `body_ar text`، `body_en text`، `link text NULL`، `subject_type text NULL`، `subject_id uuid NULL`، `audience_permission text NULL`، `audience_user_id uuid NULL` FK `identity.users` ON DELETE CASCADE، `dedupe_key text NULL`، `created_at timestamptz`، `expires_at timestamptz` | CHECK `kind ~ '^[a-z][a-z0-9-]{1,40}$'`؛ CHECK `audience_permission IS NOT NULL OR audience_user_id IS NOT NULL`؛ CHECK `audience_permission` على نمط `Permissions.KeyPattern`؛ CHECK `link IS NULL OR link LIKE '/admin/%'`؛ العنوان 1..120 والنص 0..1000 لكل لغة؛ UNIQUE partial `dedupe_key WHERE dedupe_key IS NOT NULL`؛ فهرس `(created_at DESC)`، وفهرس `(audience_user_id, created_at DESC)` |
| `notification_reads` | `notification_id uuid` FK ON DELETE CASCADE، `user_id uuid` FK `identity.users` ON DELETE CASCADE، `read_at timestamptz` | PK `(notification_id, user_id)` |
| `message_templates` | `code text` PK، `name_ar text`، `name_en text`، `body_ar text`، `body_en text`، `email_subject_ar text NULL`، `email_subject_en text NULL`، `whatsapp_template_name text NULL`، `variables text[]`، `active bool`، `owner_part smallint`، + أعمدة التدقيق و`version` (xmin) | CHECK `code ~ '^[a-z][a-z0-9-]{1,40}$'`؛ النص 1..1000 لكل لغة |
| `outbound_messages` | `id uuid` (v7)، `template_code text NULL` FK `message_templates(code)`، `customer_id uuid NULL` FK `crm.customers` ON DELETE SET NULL، `to_name text`، `to_phone text NULL`، `to_phone_digits text NULL`، `to_email text NULL`، `lang text` (`ar`\|`en`)، `channel text` (`manual`\|`whatsapp`\|`email`)، `body text`، `email_subject text NULL`، `status text` (`queued`\|`sent`\|`failed`\|`cancelled`)، `subject_type text NULL`، `subject_id uuid NULL`، `dedupe_key text NULL`، `attempts smallint DEFAULT 0`، `last_error text NULL`، `queued_at timestamptz`، `queued_by uuid NULL` (NULL = النظام)، `sent_at timestamptz NULL`، `sent_by uuid NULL`، `version` (xmin) | CHECK `(channel = 'email' AND to_email IS NOT NULL) OR (channel <> 'email' AND to_phone_digits IS NOT NULL)`؛ CHECK `(status='sent') = (sent_at IS NOT NULL)`؛ UNIQUE partial `dedupe_key`؛ فهرس `(status, queued_at)`، `(subject_type, subject_id)`، `(customer_id, queued_at DESC)` |
| `daily_job_runs` | `task_code text`، `day date`، `status text` (`running`\|`done`\|`failed`)، `attempt smallint`، `started_at timestamptz`، `finished_at timestamptz NULL`، `summary text NULL`، `error text NULL` | PK `(task_code, day)` ← هو اللي بيضمن «مرة وحدة باليوم» |

**تعديلات على `masterdata.settings`** (قسم **التنبيهات**): `daily_tasks_hour smallint DEFAULT 7` (0..23، بتوقيت الكويت)، `digest_enabled bool DEFAULT true`، `digest_email bool DEFAULT false`، `customer_message_lang text DEFAULT 'ar'`.

**إعدادات السيرفر (مش بالقاعدة، أسرار بمتغيرات البيئة):**
`Messaging:WhatsApp:{Enabled, PhoneNumberId, AccessToken, ApiVersion}` و`Messaging:Smtp:{Enabled, Host, Port, UseSsl, User, Password, FromAddress, FromName}`. الاتنين `Enabled=false` افتراضياً.

### 2.1 العقود المشتركة (بتستعملها 19 و22 و23 و25 بنفس الأسماء)
بـ `Rawaq.Application.Abstractions.Notifications` (مش `Abstractions.Messaging` لأنه هاد الاسم محجوز لرسائل Mediator):

```csharp
public sealed record LocalizedText(string Ar, string En);
public enum NotificationSeverity { Info, Warn, Bad }

public sealed record NotificationDraft(
    string Kind, NotificationSeverity Severity, LocalizedText Title, LocalizedText Body, string? Link,
    string? AudiencePermission, Guid? AudienceUserId,
    string? SubjectType = null, Guid? SubjectId = null, string? DedupeKey = null);

/// يضيف التنبيه بمعاملة المستدعي (بدون SaveChanges) ويكتب حدث outbox؛ نفس DedupeKey ← ما بيضيف شي.
public interface INotifier { Task NotifyAsync(NotificationDraft draft, CancellationToken ct = default); }

public sealed record MessageRecipient(string Name, string? Phone, string? Email = null, Guid? CustomerId = null);
public sealed record CustomerMessageDraft(
    string TemplateCode, MessageRecipient To, IReadOnlyDictionary<string, string> Vars, string? Lang = null,
    string? SubjectType = null, Guid? SubjectId = null, string? DedupeKey = null);
public enum QueueOutcome { Queued, Duplicate, TemplateInactive, NoRecipient, TooLong }
public sealed record QueueResult(QueueOutcome Outcome, Guid? MessageId, string? Channel, string? WaLink);

/// يرندر القالب ويضيف الرسالة بمعاملة المستدعي (بدون SaveChanges)؛ نفس DedupeKey ← Duplicate مع الرسالة القديمة.
public interface ICustomerMessenger { Task<QueueResult> QueueAsync(CustomerMessageDraft draft, CancellationToken ct = default); }

/// كل جزء بيسجّل قوالبه هيك؛ عند الإقلاع بينضاف الناقص بس (ما بيكتب فوق تعديل الإدارة).
public sealed record TemplateDefinition(string Code, int OwnerPart, LocalizedText Name, LocalizedText Body,
    IReadOnlyList<string> Variables, LocalizedText? EmailSubject = null);
public interface IMessageTemplateSource { IEnumerable<TemplateDefinition> Templates { get; } }

/// مهمة يومية: بتنشغل بـ scope ومعاملة خاصين فيها، ولازم تكون idempotent (dedupe keys).
public sealed record DailyTaskResult(string Summary);
public interface IDailyTask { string Code { get; } LocalizedText Name { get; } Task<DailyTaskResult> RunAsync(DateOnly day, CancellationToken ct); }

/// قسم من ملخص الصبح؛ بيرجّع null إذا ما في شي يحكيه.
public sealed record DigestBlock(string Code, int Order, LocalizedText Title, IReadOnlyList<LocalizedText> Lines, string? Link, NotificationSeverity Severity);
public interface IDigestSection { string Code { get; } int Order { get; } Task<DigestBlock?> BuildAsync(DateOnly day, CancellationToken ct); }
```

**الأحداث:** نوع outbox جديد `notification` (`OutboxTypes.Notification`). حمولته فيها `permission` و/أو `targetUserId` من التنبيه نفسه، و`RedisStreamPublisher` بياخد الصلاحية من الحمولة لهالنوع بدل `TopicPermissions` (الموضوع `notifications` مسجّل بصلاحية `null`). تغييرات الرسائل الصادرة بتمشي بالـ ChangeMap العادي على الموضوع `messages` ← `customers.view`، والقوالب على `message-templates` ← `null`.

### الكاش
- القوالب: مخزّنة (tag `message-templates`) لأنه كل `QueueAsync` بيقرأها.
- عدد غير المقروء: **مش مخزّن** (استعلام مفهرس رخيص)، والواجهة بتحدّثه من SSE.
- الملخص: ما بينخزّن، بيتحسب وقت المهمة أو وقت `GET /insights/digest`.

## 3. الصلاحيات
⚠️ **ملاحظة مهمة على ميزانية البتات:** نظام الصلاحيات شبكة **وحدة × إجراء** (`Modules × [view, create, edit, delete, approve, export]`)، والمفاتيح لازم تطابق `KeyPattern`، وكل وحدة جديدة بتاخد **6 بتات** من الـ 26 الفاضيين. عشان هيك هالجزء **ما بيضيف وحدة صلاحيات**: كل شي بيمشي على مفاتيح موجودة (القرار 5):

| العملية | المفتاح |
|---|---|
| شوف تنبيهاتي، علّمها مقروءة | أي مستخدم داخل (كل واحد بيشوف اللي إله أو لصلاحية عنده **هلق**) |
| سجل الرسائل الصادرة وتفاصيلها، قراءة القوالب | `customers.view` |
| إضافة رسالة لعميل بالـ`ICustomerMessenger` (تذكير عرض، رسالة طلب، رسالة ما بعد البيع، ...) وتعليمها «تم الإرسال»/إلغاؤها/إعادة محاولتها | صلاحية **الشاشة أو الموضوع** اللي بيشغّلها: `quotes.edit` لتذكير العروض، `orders.edit` للطلبات، `aftersales.create` لرسائل ما بعد البيع (كل جزء بيحدد صلاحيته وبيفحصها بروابطه) |
| «ابعت رسالة لعميل» العام (`POST /messages`) | `customers.edit` |
| تعديل القوالب، إعدادات التنبيهات، تشغيل مهمة يومية يدوياً | `setup.edit` (القراءة `setup.view`) |
| ملخص الصبح (التنبيه و`GET /insights/digest`) | `dashboard.view` |

ما في تعديل على `Permissions.Modules` ولا على الأدوار الافتراضية. روابط `/messages/{id}/sent|cancel|retry` بتقبل صلاحية موضوع الرسالة (`subject_type`: `quote` ← `quotes.edit`، `order` ← `orders.edit`، `service_ticket` ← `aftersales.create`؛ ورسائل قوالب `aftersales.*` و`reviews.*` موضوعها `order` (الجزأين 19 و25)، فبتقبل كمان `aftersales.create`) أو `customers.edit` أو صاحب الرسالة (R14).

## 4. قواعد العمل
| # | القاعدة | الخطأ |
|---|---|---|
| R1 | تنبيه بـ `dedupe_key` موجود ← ما بينضاف شي وما بينبث شي (idempotent) | — |
| R2 | الجمهور: صلاحية معروفة و/أو مستخدم موجود؛ تنبيه بلا جمهور أو بصلاحية مجهولة = خطأ برمجي (exception)، مش خطأ مستخدم | — |
| R3 | `link` لازم يبلش بـ `/admin/`؛ العنوان 1..120 والنص ≤ 1000 لكل لغة؛ الأطول بيتقص بـ «…» | — |
| R4 | المستخدم بيشوف التنبيه إذا `audience_user_id = هو` أو عنده `audience_permission` **وقت القراءة**. تعليم تنبيه مش ظاهر إله كمقروء ← | `Notification.NotFound` (404) |
| R5 | التنبيهات بتنحذف بعد `expires_at` (افتراضي 30 يوم من الإنشاء) بمهمة التنظيف اليومية، مقروءة أو لا | — |
| R6 | القوالب ثابتة بالكود (كل جزء بيسجّل قوالبه)؛ الإدارة بتعدّل النص والحالة بس. ما في إنشاء ولا حذف من الواجهة، والكود ما بيتغيّر | `MessageTemplate.NotFound` (404) |
| R7 | النص بالعربي والإنجليزي مطلوب (1..1000)؛ كل `{متغير}` بالنص لازم يكون من `variables` تبع القالب | `MessageTemplate.Invalid` (400، `failedRules`: `bodyAr`، `bodyEn`، `unknownVariable:{x}`) |
| R8 | الرندر وقت الإضافة (لقطة ثابتة): المتغير الناقص بيصير فاضي؛ القيم بتنقص من المسافات، وما في HTML. النص بعد الرندر > 1000 ← `TooLong` وما بينضاف | — (بالعقد)؛ بالرابط `Message.TooLong` (422) |
| R9 | قالب مطفي ← `TemplateInactive` وما بينضاف | بالرابط `Message.TemplateInactive` (409) |
| R10 | **الرقم:** الأرقام بس؛ `00` بالبداية بتنشال؛ 8 أرقام ← `965` + الرقم؛ أقل من 8 أو أكتر من 15 ← `NoRecipient` | بالرابط `Message.InvalidPhone` (422) |
| R11 | **اختيار القناة:** إيميل إذا الطالب حدّده والقالب إله `email_subject` وSMTP شغّال والمستلم إله إيميل؛ وإلا WhatsApp API إذا شغّال **والقالب إله `whatsapp_template_name`** (Meta بتطلب قوالب موافق عليها للرسائل اللي بتبلش من الشركة)؛ وإلا `manual` | — |
| R12 | `waLink` = `https://wa.me/{digits}?text={UrlEncode(body)}`، بيرجع مع كل رسالة `manual` أو `whatsapp`. فتحه ما بيغيّر الحالة | — |
| R13 | **الانتقالات:** `queued → sent` (يدوي أو العامل)، `queued → failed` (العامل بعد 3 محاولات)، `queued → cancelled`، `failed → queued` (إعادة)، `failed → sent` (بعتها يدوي). `sent` و`cancelled` نهائيات | `Message.InvalidTransition` (409) |
| R14 | اللي ضاف الرسالة (`queued_by`) بيقدر يعلّمها «تم الإرسال» أو يلغيها **بدون** صلاحية الموضوع ولا `customers.edit`، حتى زر «تذكير» بشاشة العروض (22) يشتغل لموظف المبيعات | 403 لغيره بدون الصلاحية |
| R15 | **المُشغّل اليومي:** كل 5 دقايق بيفحص؛ إذا الساعة بالكويت ≥ `daily_tasks_hour`، لكل مهمة مسجّلة: `INSERT … ON CONFLICT DO NOTHING` على `(code, today)`. اللي نجح بالإدخال هو اللي بيشغّلها (آمن مع أكتر من نسخة). نجاح ← `done` + `summary`؛ فشل ← `failed` + `error`، وبتنعاد تلقائياً بعد 30 دقيقة لحد 3 محاولات بنفس اليوم | — |
| R16 | السيرفر كان طافي وقت الساعة ← المهمة بتنشغل أول ما يقوم **بنفس اليوم**. الأيام الفايتة ما بتنعوّض | — |
| R17 | تشغيل يدوي لمهمة: بيشغّلها هلق لليوم حتى لو `done` (المهام idempotent بالـ dedupe)؛ إذا عم تشتغل هلق ← | `DailyTask.Running` (409)؛ كود مجهول `DailyTask.NotFound` (404) |
| R18 | **الملخص:** بيجمع كل `IDigestSection` حسب `Order`، والقسم الفاضي بينشال؛ إذا كلهم فاضيين ← تنبيه قصير «يوم هادي، ما في شي مستعجل». الشدّة = أعلى شدّة بين الأقسام. `dedupe_key = digest:{day}` | — |
| R19 | أقسام الملخص اللي بيجيبها هالجزء (تعريفات 09): **متأخر** (طلبات فعّالة `due_date < today`)، **المقبوض مبارح** (Σ دفعات `paid_on = today−1` وعددها)، **مخزون ناقص** (`level` = `low` أو `out`)، **مهام اليوم** (`jobs` بتاريخ اليوم حسب النوع)، **عروض جديدة** (عروض `new`؛ الجزء 22 بيبدّله بقسم المتابعة) | — |
| R20 | `digest_email = true` ← كمان إيميل HTML بسيط بنفس الأقسام لكل مستخدم نشط عنده `dashboard.view`، **إذا SMTP شغّال** (وإلا بيتجاهل بصمت ويتسجّل Information) | — |
| R21 | الإعدادات: `dailyTasksHour` 0..23، `customerMessageLang` `ar`\|`en` | `Settings.MessagingInvalid` (400، `failedRules`) |
| R22 | العامل الصادر (لقناتي `whatsapp`/`email`): بيلقط `queued` بـ `FOR UPDATE SKIP LOCKED`، 3 محاولات بفاصل متزايد (1، 5، 30 دقيقة)، الخطأ بـ `last_error` (بدون أسرار) | — |

## 5. الروابط
| الرابط | الصلاحية | الطلب | الرد |
|---|---|---|---|
| `GET /api/v1/notifications` | داخل | `unread` (bool)، `kind`، `page`، `pageSize` (≤50) | `PagedList<{ id, kind, severity, title:{ar,en}, body:{ar,en}, link, subjectType, subjectId, createdAt, read }>` الأحدث أولاً |
| `GET /api/v1/notifications/unread-count` | داخل | — | `{ count }` (سقف 99، والواجهة بتكتب «99+») |
| `POST /api/v1/notifications/{id}/read` | داخل | — | 204 (R4) |
| `POST /api/v1/notifications/read-all` | داخل | `{ before? }` | 204 |
| `GET /api/v1/messages` | `customers.view` | `status`، `channel`، `templateCode`، `customerId`، `subjectType`+`subjectId`، `q` (اسم/رقم)، `from`، `to`، `page`، `pageSize` | `PagedList<{ id, templateCode, toName, toPhone, channel, status, lang, preview (80 حرف), subjectType, subjectId, queuedAt, queuedByName, sentAt, version }>` |
| `GET /api/v1/messages/{id}` | `customers.view` أو صاحبها | — | التفاصيل + `body` + `waLink` + `ETag` |
| `POST /api/v1/messages` | `customers.edit` | `{ templateCode, customerId? \| to:{name, phone?, email?}, lang?, vars, channel? ('email' بس للتحديد)، subjectType?, subjectId? }` | 201 + `{ id, channel, status, waLink }`؛ أخطاء R7–R10 |
| `POST /api/v1/messages/{id}/sent` | صلاحية الموضوع أو `customers.edit` أو صاحبها (R14) + `If-Match` | — | 200 + التفاصيل |
| `POST /api/v1/messages/{id}/cancel` | نفس الشي | — | 200 |
| `POST /api/v1/messages/{id}/retry` | صلاحية الموضوع أو `customers.edit` + `If-Match` | — | 200 (`failed → queued`) |
| `GET /api/v1/message-templates` | `customers.view` أو `setup.view` | — | `[{ code, ownerPart, name, bodyAr, bodyEn, emailSubjectAr, emailSubjectEn, whatsappTemplateName, variables, active, version }]` |
| `PUT /api/v1/message-templates/{code}` | `setup.edit` + `If-Match` | `{ bodyAr, bodyEn, emailSubjectAr?, emailSubjectEn?, whatsappTemplateName?, active }` | 200 + `ETag` (R6، R7) |
| `POST /api/v1/message-templates/{code}/preview` | `setup.view` | `{ lang, vars? }` | `{ body, length }` بقيم تجريبية للمتغيرات الناقصة |
| `GET /api/v1/daily-tasks` | `setup.view` | — | `[{ code, name, lastRuns:[{ day, status, attempt, startedAt, finishedAt, summary, error }] (آخر 7) }]` + `{ hour, nextRunAt }` |
| `POST /api/v1/daily-tasks/{code}/run` | `setup.edit` | — | 200 + `{ status, summary }` (R17) |
| `GET /api/v1/insights/digest` | `dashboard.view` | `day?` (افتراضي اليوم) | `{ day, severity, blocks:[DigestBlock] }` — نفس محتوى التنبيه، للوحة وللاختبار |
| `PUT /api/v1/settings/messaging` | `setup.edit` + `If-Match` | `{ dailyTasksHour, digestEnabled, digestEmail, customerMessageLang }` | `SettingsResponse` + `ETag` |
| `GET /api/v1/settings` | داخل | — | يضاف `messaging:{ dailyTasksHour, digestEnabled, digestEmail, customerMessageLang, whatsappEnabled, emailEnabled }` (الأخيرين قراءة فقط من الإعداد) |

**SSE:** `notifications` · `created` (الحمولة: التنبيه كامل، حتى الجرس يتحدّث بدون طلب)؛ `messages` · `created`/`updated` (فلترة `customers.view`)؛ `message-templates` · `updated`؛ `settings` · `updated`.

## 6. البيانات الأولية
- **دايماً:** القالب `general` (الجزء 18، المتغيرات `customerName`، `text`، `companyName`): «مرحبا {customerName}، {text} — {companyName}». والقالب `digest-email` (موضوع الإيميل «ملخص اليوم — {day}»). المهام المسجّلة: `digest` و`notifications-cleanup`. إعدادات التنبيهات الافتراضية.
- **تطوير فقط:** 6 تنبيهات منوّعة (موجّهة لصلاحيات مختلفة، وحدة مقروءة)، و5 رسائل صادرة بكل الحالات.

## 7. سيناريوهات القبول
1. **S18.1** `INotifier` بنفس `dedupe_key` مرتين بنفس المعاملة أو بمعاملتين ← صف واحد وحدث SSE واحد (R1).
2. **S18.2** تنبيه لـ `quotes.view`: مستخدم عنده الصلاحية بيشوفه بالقائمة والعدّاد، ومستخدم بدونها لا؛ وتعليمه مقروء من التاني ← 404 (R4).
3. **S18.3** سحب الصلاحية من المستخدم ← التنبيه بيختفي من قائمته فوراً (الفحص وقت القراءة).
4. **S18.4** `read-all` ← العدّاد 0؛ تنبيه جديد بعدها ← العدّاد 1.
5. **S18.5** مستمع SSE عنده `quotes.view` بيوصله `notifications · created`، والتاني بدون الصلاحية ما بيوصله؛ وتنبيه موجّه لمستخدم بيوصل لإله بس.
6. **S18.6** `POST /messages` بالقالب `general` لعميل رقمه `9912 3456` ← `to_phone_digits = 96599123456`، الحالة `queued`، القناة `manual`، و`waLink` بيبلش بـ `https://wa.me/96599123456?text=` والنص مرمّز (R10–R12).
7. **S18.7** رقم من 5 أرقام ← 422 `Message.InvalidPhone`؛ قالب مطفي ← 409 `Message.TemplateInactive`؛ نص بعد الرندر 1200 حرف ← 422 `Message.TooLong`.
8. **S18.8** `sent` على `queued` ← 200 و`sent_at`/`sent_by`؛ `sent` تاني ← 409 `Message.InvalidTransition`؛ `retry` على `sent` ← 409 (R13).
9. **S18.9** موظف بدون `customers.edit` ضاف رسالة عن طريق رابط جزء تاني (مثلاً تذكير عرض بـ `quotes.edit`) ← بيقدر يعلّمها `sent`؛ موظف تاني بدون صلاحية الموضوع ولا `customers.edit` ولا هو صاحبها ← 403 (R14). و`POST /messages` بدون `customers.edit` ← 403.
10. **S18.10** `PUT /message-templates/general` بنص فيه `{foo}` ← 400 `failedRules:["unknownVariable:foo"]`؛ بنص صالح ← الرسائل الجديدة بالنص الجديد، والقديمة ما بتتغيّر (R7، R8).
11. **S18.11** إقلاع السيرفر ← القوالب الناقصة بتنضاف، والقالب اللي عدّلته الإدارة ما بيرجع للافتراضي (R6).
12. **S18.12** نسختين من `DailyTaskRunner` بنفس اللحظة ← المهمة بتنشغل مرة وحدة وصف واحد بـ `daily_job_runs` (R15).
13. **S18.13** مهمة بتفشل ← `failed` و`attempt=1`، وبعد 30 دقيقة (بساعة وهمية) بتنعاد ← `done` و`attempt=2`.
14. **S18.14** الساعة قبل `daily_tasks_hour` ← ما في تشغيل؛ بعدها ← تشغيل؛ اليوم الجاي ← تشغيل جديد (R15، R16).
15. **S18.15** `POST /daily-tasks/digest/run` مرتين ← تنبيه ملخص واحد بس (dedupe `digest:{day}`)، والرد التاني `done` (R17، R18).
16. **S18.16** ملخص على بيانات فيها طلبين متأخرين ودفعة مبارح 120.500 ومادة ناقصة ومهمة تركيب اليوم ← 4 أقسام بالأرقام الصح وبالترتيب، والشدّة `bad` (في متأخر)؛ وعلى قاعدة فاضية ← «يوم هادي» (R18، R19).
17. **S18.17** `digest_email = true` وSMTP مطفي ← ما في إيميل ولا خطأ؛ وSMTP شغّال (خادم SMTP وهمي بالاختبار) ← إيميل لكل مستخدم عنده `dashboard.view` (R20).
18. **S18.18** WhatsApp API شغّال (خادم وهمي) والقالب إله `whatsapp_template_name` ← القناة `whatsapp` والعامل بيبعت وبيعلّم `sent`؛ القالب بدون اسم ← `manual`؛ الخادم بيرجّع 500 تلات مرات ← `failed` و`last_error` (R11، R22).
19. **S18.19** تنظيف: تنبيه `expires_at` مبارح ← بينحذف مع سجلات قراءته (R5).
20. **S18.20** `PUT /settings/messaging` بـ `dailyTasksHour = 24` ← 400 `failedRules:["dailyTasksHour"]`؛ بدون `If-Match` ← 428.
21. **S18.21** بدون دخول ← 401 لكل الروابط؛ `GET /messages` بدون `customers.view` ← 403؛ `PUT /message-templates/*` بدون `setup.edit` ← 403.

## 8. قرارات
**من المالك:** الملخص بقواعد ثابتة بدون LLM (المساعد بالجزء 11 بيضل للأسئلة)؛ الدفع بالمراحل وروابط KNET **مش** من هالمجموعة.

**قرارات أخدتها أنا (صحّحني):**
1. **القناة الافتراضية يدوية (`manual`):** السيرفر بيجهّز رابط `wa.me` بالنص والرقم الدولي، والموظف بيبعت من واتساب الشركة وبيضغط «تم الإرسال». بيشتغل من اليوم الأول بدون حساب Meta ولا رسوم.
2. **WhatsApp Cloud API والإيميل (SMTP)** مبنيين ورا واجهة `IMessageChannel` بس **مطفيين** لحد ما تنحط المفاتيح بمتغيرات البيئة. واتساب الرسمي بيحتاج حساب WhatsApp Business وقوالب موافق عليها من Meta، فكل قالب إله حقل `whatsapp_template_name`.
3. التنبيه **موجّه لصلاحية** ومش منسوخ لكل مستخدم: صف واحد، والظهور بيتحسب وقت القراءة. هيك تغيير الأدوار بيبان فوراً وما في انفجار صفوف.
4. القوالب **بالكود** (كل جزء بيسجّل قوالبه) والإدارة بتعدّل النص بس: ما في قوالب حرة بمتغيرات مش معروفة.
5. **ما في وحدة صلاحيات `messages`** — قرار أخدته أنا، والسبب ميزانية البتات (102 من 128 مستعملة، والأجزاء 14–17 بدها مكان): قراءة سجل الرسائل الصادرة = `customers.view`؛ إضافة/تعليم «تم الإرسال»/إلغاء/إعادة محاولة رسالة بتتصرّح بصلاحية الشاشة أو الموضوع اللي بيشغّلها (`quotes.edit` لتذكير العروض، `orders.edit` للطلبات، `aftersales.create` لرسائل ما بعد البيع)، ورابط «ابعت رسالة لعميل» العام بـ `customers.edit`؛ القوالب والإعدادات وتشغيل المهمة اليدوي `setup.edit`/`setup.view`، والملخص `dashboard.view`. الوحدة الجديدة الوحيدة بالأجزاء 18–26 هي `aftersales` (الجزء 19).
6. ساعة المهام اليومية وحدة لكل المهام (افتراضي 7 الصبح بالكويت) بدل ساعة لكل مهمة: أبسط، وكافي هلق.
7. التنبيهات بتنحذف بعد 30 يوم؛ الرسائل الصادرة ما بتنحذف (سجل تواصل مع العميل).

## 9. خارج النطاق
استقبال ردود واتساب أو بوت محادثة؛ SMS؛ إشعارات الموبايل (Push) — مع الـ PWA (الجزء 17)؛ تفضيلات التنبيه لكل مستخدم؛ جدولة رسالة لوقت لاحق؛ إرفاق PDF بالرسالة؛ الرسائل الجماعية والتسويقية؛ روابط الدفع (مستبعدة من المالك).

## 10. الواجهة (rawaq-web) — بعد الباك
- **الجرس بالشريط العلوي** (`admin-shell`): عدّاد غير المقروء، قائمة منسدلة بآخر 10 (أيقونة حسب الشدّة، الوقت النسبي، نقطة لغير المقروء)، الضغط بيفتح `link` وبيعلّم مقروء، و«علّم الكل مقروء». بيتحدّث من SSE `notifications` مع toast صغير للجديد.
- **صفحة `/admin/messages`** (سجل الرسائل، تحت المبيعات): جدول بفلاتر الحالة والقناة والقالب والتاريخ، وبكل صف زر «افتح واتساب» (`waLink` بتاب جديد) و«تم الإرسال» و«إلغاء».
- **مكوّن مشترك `<app-send-message>`** (حوار): بيعرض النص المرندر، زر «افتح واتساب»، ثم «تم الإرسال». بتستعمله صفحات العروض (22) والصيانة (19) والتقييمات (25) وصفحة العميل («رسالة واتساب» بالقالب `general`).
- **إعدادات `setup/messaging`:** ساعة المهام، الملخص (تشغيل/إيميل)، لغة رسائل العملاء، حالة القنوات (واتساب API / إيميل: «غير مفعّل» بشارة)، وجدول المهام اليومية بآخر تشغيل وزر «شغّل هلق».
- **إعدادات `setup/templates`:** قائمة القوالب، محرّر عربي/إنجليزي بأزرار إدراج المتغيرات، عدّاد الأحرف، ومعاينة حيّة.
- **اللوحة:** بطاقة «ملخص اليوم» من `GET /insights/digest` بنفس أقسام التنبيه.

## 12. انحرافات أثناء التنفيذ
- **المفتاح الأساسي للقوالب:** `message_templates` بمفتاح `id uuid` متل باقي الكيانات (xmin والتدقيق والأحداث بتفترض `Entity.Id`)، و`code` بمفتاح بديل فريد (`ux_message_templates_code`) تأشر عليه `outbound_messages.template_code`؛ السلوك متل المواصفة.
- **عمود جديد `outbound_messages.next_attempt_at`:** المواصفة (R22) بدها فاصل 1 و5 و30 دقيقة بين المحاولات بدون عمود يحفظ موعد المحاولة الجاية؛ أضفنا العمود (NULL = هلق).
- **قيد نوع حدث الـ outbox:** `ck_messages_type` بـ `outbox.messages` توسّع ليقبل النوع `notification` (ضمن نفس الهجرة `Messaging`).
- **`CustomerMessageDraft.PreferEmail`:** حقل اختياري أضفناه بآخر العقد (`bool PreferEmail = false`) لأنه R11 بدها «الطالب حدّده» ولا يوجد مكان بالعقد؛ باقي العقود حرفياً متل المواصفة. و`IDailyTaskRunner` و`IMessagingChannels` و`IMessageChannel` واجهات إضافية بنفس الفضاء `Abstractions.Notifications`. و`IEventPublisher.PublishNotificationAsync` جديدة.
- **حدث SSE:** نوع جديد باسم `notification` (حمولته: `eventId, topic, id, action, version, at, data` والتنبيه كامل بـ `data`) بدل تضمينه بحدث `change`؛ إذا الجمهور صلاحية ومستخدم معاً بينكتب صفين بالـ outbox (واحد لكل جمهور) والواجهة بتتجاهل المكرر بالـ id.
- **صلاحية «أي واحد من»:** سياسة الصلاحية صارت تقبل مفاتيح مفصولة بـ `|` (أي واحد يكفي) لرابط `GET /message-templates` (`customers.view|setup.view`).
- **ردود أغنى للواجهة:** `POST /messages` بيرجّع كمان `body` و`version` (و`ETag`)، وصفوف `GET /messages` فيها `waLink`، وطلب المعاينة بيقبل `bodyAr`/`bodyEn` اختياريين لمعاينة مسودة غير محفوظة.
- **واتساب Cloud API:** بيرسل القالب المعتمد (`whatsapp_template_name`) والنص المرندر كاملاً كمعامل وحيد `{{1}}` للجسم (ما بنخزّن قيم المتغيرات منفصلة)؛ وصل الربط بخادم وهمي (`HttpMessageHandler`) باختبار، مش بخادم HTTP حقيقي.
- **قنوات الإعدادات:** `whatsappEnabled`/`emailEnabled` بيجوا من علم ساكن (`MessagingChannelStatus`) بيتعبّى مرة عند الإقلاع من إعدادات `Messaging:*`، حتى ما نغيّر توقيع كل أوامر الإعدادات.
- **بحث الرسائل `q`:** بالاسم (بدون حساسية حالة، `lower()`) وبأرقام الهاتف (3 أرقام فأكثر)، مش بعمود مطبَّع زي العملاء.
- **اختبارات SMTP:** المحول الحقيقي `SmtpEmailChannel` (System.Net.Mail) ما اتجرّب ضد خادم SMTP؛ الاختبارات بتستبدل القناة بقناة مسجِّلة وبتتحقق من الاختيار والإرسال والمحاولات.
- **الأقسام:** ما في `IDigestSection` غير الخمسة؛ وقسم «عروض جديدة» لسا بيتبدّل بالجزء 22.
- **بيئة البناء:** تحذير NuGet NU1903 على `Microsoft.Bcl.Cryptography` 10.0.2 (وارد من حزمة غير الجزء) بيكسر البناء لأنه التحذيرات أخطاء؛ التحقق تم بـ `-p:NuGetAudit=false` بدون تعديل ملفات الحزم.

## إضافة: الإيميل اليدوي (2026-12-24)
- `POST /messages`: `channel: "email"` صار معناه إيميل حصراً: بدون إيميل للعميل أو SMTP مطفي ← `Message.EmailUnavailable` (422)، وما بيتحوّل لواتساب بصمت. `emailSubject` اختياري (سطر واحد، حد 120) بيستبدل موضوع القالب.
- **R13:** رسالة قناتها `email` ما بتتعلّم «تم الإرسال» باليد (`Message.InvalidTransition`)؛ العامل بس بيعلّمها.
- **R14 / الصلاحيات:** موضوع الرسالة `quote`/`quotes` و`order`/`orders` صاروا نفس الشي بفحص الصلاحية.
- تفاصيل الرسالة فيها `nextAttemptAt`.
- **اختبارات SMTP:** `SmtpEmailTests` بتجرّب المحوّل الحقيقي ضد خادم SMTP محلي.
