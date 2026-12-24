# الجزء 22: متابعة عروض الأسعار (الصلاحية، التذكير، سبب الخسارة) — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **مُسلَّم** (المواصفة موافق عليها، والتسليم 2026-12-11).
> المرجع من الواجهة (للفهم فقط): `features/admin/quotes/quotes.page.*` (القائمة والتبويبات وتغيير الحالة)، `features/admin/setup/lookup.page.*`.
> المرجع من الباك: `Domain/Sales/Quote.cs` (الحالات والانتقالات R13)، [05-quotes.md](05-quotes.md)، [18-messaging.md](18-messaging.md) (العقود `INotifier` و`ICustomerMessenger` و`IDailyTask` و`IDigestSection`).

## 1. الهدف
اليوم العرض إله 4 حالات بس (`new`، `contacted`، `converted`، `lost`)، وما حدا بيتذكّر يرجع للعميل. والعرض اللي بيخسر ما منعرف **ليش** خسر. هالجزء بيضيف:
- **صلاحية للعرض** (`valid_until`): كل عرض بينتهي بعد عدد أيام من الإعدادات، وبيبان «منتهي» إذا عدّى تاريخه وهو لسا مفتوح.
- **موعد المتابعة** (`follow_up_at`): كل عرض جديد إله موعد متابعة تلقائي، وكل تواصل بيأجّله.
- **سبب الخسارة**: علامة «خاسر» بتطلب سبب من قائمة (السعر، المدة، منافس، ما رد، ...) مع ملاحظة.
- **مهمة يومية** بتنبّه المبيعات: «في 5 عروض بدها متابعة اليوم» و«3 عروض بتنتهي خلال 3 أيام».
- **زر تذكير للعميل** بواتساب (قالب `quote-reminder` عبر `ICustomerMessenger`).
- **تقرير الربح والخسارة**: نسبة الفوز، أسباب الخسارة، حسب المصدر والشهر.

بيعتمد على: 05 (العروض)، 02 (الإعدادات والـ lookups)، 04 (النشاط)، 18 (التنبيهات والرسائل والمهام اليومية).

## 2. الجداول (تعديلات فقط)
| الجدول | التغيير |
|---|---|
| `sales.quotes` | `valid_until date NOT NULL`، `follow_up_at date NULL`، `last_contact_at timestamptz NULL`، `lost_reason text NULL`، `lost_note text NULL` (≤ 300)، `reminders_sent smallint NOT NULL DEFAULT 0`؛ CHECK `lost_reason IS NULL OR status = 'lost'`؛ CHECK `follow_up_at IS NULL OR status IN ('new','contacted')`؛ فهرس partial `(follow_up_at) WHERE status IN ('new','contacted')`، وفهرس partial `(valid_until) WHERE status IN ('new','contacted')` |
| `masterdata.lookups` | نوع جديد `lost-reason`: توسيع `ck_lookups_kind` وإضافته لـ `LookupKinds.All`. **ما بيطلع بالحزمة العامة** (الموقع ما إله علاقة فيه) |
| `masterdata.settings` | قسم **العروض**: `quote_valid_days smallint DEFAULT 14` (1..90)، `quote_followup_days smallint DEFAULT 2` (1..30)، `quote_expiring_days smallint DEFAULT 3` (0..14)، `quote_reminder_max smallint DEFAULT 2` (0..5) |

- `lost_reason` = كود من `lost-reason` (بدون FK، متل باقي الـ lookups؛ الحماية من الحذف عبر `IUsageCounter<LookupRef>` بعدّاد `quotes`).
- **الـ migration:** `valid_until = (created_at بتوقيت الكويت)::date + 14` لكل العروض الموجودة؛ `follow_up_at = created_day + 2` للعروض `new` و`contacted` بس؛ والباقي `NULL`.
- **«منتهي»** (`expired`) **مشتق مش مخزّن:** `status IN ('new','contacted') AND valid_until < today`. ما في تغيير حالة تلقائي.

### الكاش والأحداث
نفس وسوم 05 (`quotes`، `quotes:{id}`). تقرير الربح والخسارة مخزّن 10 دقايق بوسم `quotes` و`reports`. تعديل إعدادات العروض بيلمس `master-data` (موجود).

## 3. الصلاحيات
ما في مفاتيح جديدة:
| العملية | المفتاح |
|---|---|
| القائمة بالفلاتر الجديدة، تقرير الربح والخسارة | `quotes.view` |
| تسجيل تواصل، تعديل المتابعة/الصلاحية، تغيير الحالة مع السبب، **تذكير العميل** | `quotes.edit` (الرسالة بتنضاف باسم الموظف، وبيقدر يعلّمها «تم الإرسال» بصلاحية `quotes.edit` نفسها — 18 R14) |
| إعدادات العروض | `setup.edit` |
| قائمة أسباب الخسارة | نفس صفحات الـ lookups (`setup.*`) |
| تنبيهات المتابعة اليومية | موجّهة لـ `quotes.edit` |

## 4. قواعد العمل
| # | القاعدة | الخطأ |
|---|---|---|
| R1 | عند إنشاء العرض (الموقع أو أي طريق): `valid_until = today + quote_valid_days`، `follow_up_at = today + quote_followup_days` (اليوم بتوقيت الكويت، `IClock.Today`) | — |
| R2 | **تسجيل تواصل** (`contact-log`): مسموح للعرض المفتوح (`new`/`contacted`)؛ بيحط `last_contact_at = now`، و`follow_up_at = nextFollowUp` إذا انبعت وإلا `today + quote_followup_days`، و`new` بيصير `contacted`. بيكتب نشاط `quote`: «تواصل مع {العميل} بخصوص Q-… — {الملاحظة}» | `Quote.Closed` (409) |
| R3 | `nextFollowUp` بين اليوم واليوم+90؛ الملاحظة ≤ 300 | 400 (`failedRules`: `nextFollowUp`، `note`) |
| R4 | **تعديل المتابعة والصلاحية** (`PATCH follow-up`): للعرض المفتوح بس. `followUpAt` بين اليوم واليوم+90 أو `null` (بدون متابعة)؛ `validUntil` بين يوم الإنشاء ويوم الإنشاء+180 (التمديد مسموح حتى لو منتهي) | `Quote.Closed` (409)؛ 400 (`followUpAt`، `validUntil`) |
| R5 | **الخسارة:** `PATCH status` لـ `lost` لازم معه `lostReason` (كود `lost-reason` **نشط**) و`lostNote` اختيارية ≤ 300. بيحط `follow_up_at = NULL` | `Quote.LostReasonRequired` (400)؛ `Quote.LostReasonUnknown` (422) |
| R6 | **إعادة الفتح** (`lost → contacted`): بيمسح `lost_reason` و`lost_note`، و`follow_up_at = today + quote_followup_days` | — |
| R7 | تغيير يدوي لـ `contacted` (من `new`) = نفس أثر تسجيل التواصل على `last_contact_at` و`follow_up_at` | — |
| R8 | **التحويل لطلب** بيحط `follow_up_at = NULL` (و`valid_until` بيضل للتاريخ). التحويل **مسموح حتى لو منتهي** (القرار بإيد الموظف)، والرد بيرجّع `wasExpired: true` كتحذير | — |
| R9 | **تذكير العميل** (`remind`): للعرض المفتوح بس؛ `reminders_sent < quote_reminder_max`؛ بيستعمل `ICustomerMessenger.QueueAsync` بالقالب `quote-reminder` ومتغيراته (`customerName`، `quoteNo`، `total`، `doorCount`، `validUntil`، `companyName`، `contactPhone`) و`DedupeKey = quote-reminder:{id}:{reminders_sent+1}`، `Subject = ("quote", id)`. بعدها `reminders_sent++` و`last_contact_at = now` (بدون تغيير المتابعة). رسالة «اتصل بنا» (`source = contact`) ليست عرضاً: ما إلها تذكير (409 `Quote.InquiryReminder`) ولا تنتهي، وبتضل بالمتابعة ونشاط `quote` «تذكير واتساب Q-…» | `Quote.Closed` (409)؛ `Quote.ReminderLimit` (409) |
| R10 | نتيجة الرسالة من 18: `Duplicate` ← 200 بنفس الرسالة بدون زيادة العدّاد؛ `TemplateInactive` ← 409 `Message.TemplateInactive`؛ `NoRecipient` ← 422 `Message.InvalidPhone`؛ `TooLong` ← 422 `Message.TooLong` | (من 18) |
| R11 | **المهمة اليومية `quote-followup`** (`IDailyTask`): تنبيهين بالأكتر باليوم لـ `quotes.edit`: (1) **بدها متابعة**: عروض مفتوحة `follow_up_at ≤ today` (العدد + أقدم 5 بأسمائهم)، رابط `/admin/quotes?followUp=due`، شدّة `warn`، `dedupe = quote-followup:{day}`؛ (2) **قرّبت تنتهي**: مفتوحة و`today ≤ valid_until ≤ today + quote_expiring_days`، رابط `?followUp=expiring`، شدّة `info`، `dedupe = quote-expiring:{day}`. العدد صفر ← ما في تنبيه | — |
| R12 | **قسم الملخص** (`IDigestSection` كود `quotes`، بيحل محل قسم «عروض جديدة» تبع 18): «عروض بدها متابعة: n» و«بتنتهي قريباً: m» و«منتهية وما انسكّرت: k» | — |
| R13 | فلتر `followUp`: `due` (مفتوح و`follow_up_at ≤ today`)، `expiring` (R11)، `expired` (مفتوح و`valid_until < today`)، `none` (مفتوح و`follow_up_at IS NULL`). أي قيمة تانية | 400 |
| R14 | **تقرير الربح والخسارة**: المجموعة = العروض المنشأة بين `from` و`to` (حسب `created_at` بالكويت)، المدى ≤ 731 يوم، الافتراضي آخر 6 أشهر. `winRatePct = converted / (converted + lost)` (المفتوح ما بيدخل)، و0 إذا المقام 0. `avgDaysToConvert` = متوسط (`status_changed_at − created_at`) للمحوّلة | `Insights.InvalidRange` (400) |
| R15 | أسباب الخسارة بالتقرير: العرض الخاسر بدون سبب (قبل هالجزء) بيطلع تحت `unknown` | — |
| R16 | إعدادات العروض: `quoteValidDays` 1..90، `quoteFollowupDays` 1..30، `quoteExpiringDays` 0..14، `quoteReminderMax` 0..5. التغيير **ما بيأثر** على العروض الموجودة | `Settings.QuotesInvalid` (400، `failedRules`) |
| R17 | حذف كود `lost-reason` مستعمل ← نفس آلية 02 (`InUse` 409 مع `usage:[{source:"quotes", n}]` واقتراح التعطيل) | `Lookup.InUse` (409) |

## 5. الروابط
| الرابط | الصلاحية | الطلب | الرد |
|---|---|---|---|
| `GET /api/v1/quotes` | `quotes.view` | كما 05 + `followUp` (R13)، و`sort` + `followUp` (الأقدم موعداً أولاً) | كل عنصر + `validUntil, followUpAt, lastContactAt, expired, lostReason, remindersSent` |
| `GET /api/v1/quotes/counts` | `quotes.view` | — | كما 05 + `{ followUpDue, expiring, expired }` |
| `GET /api/v1/quotes/{id}` | `quotes.view` | — | كما 05 + الحقول أعلاه + `lostNote` + `messages:[{ id, status, channel, queuedAt, sentAt }]` (رسائل العرض من 18 عبر `subject`) |
| `PATCH /api/v1/quotes/{id}/status` | `quotes.edit` + `If-Match` | `{ status, lostReason?, lostNote? }` | كما 05؛ R5–R7 |
| `POST /api/v1/quotes/{id}/contact-log` | `quotes.edit` + `If-Match` | `{ note?, nextFollowUp? }` | 200 + `ETag` + التفاصيل (R2، R3) |
| `PATCH /api/v1/quotes/{id}/follow-up` | `quotes.edit` + `If-Match` | `{ followUpAt?, validUntil? }` (الحقل الغايب ما بيتغيّر؛ `followUpAt: null` صريح = بدون متابعة) | 200 + `ETag` + التفاصيل (R4) |
| `POST /api/v1/quotes/{id}/remind` | `quotes.edit` + `If-Match` | `{ lang? }` | 200 + `ETag` + `{ messageId, channel, status, waLink, remindersSent }` (R9، R10) |
| `POST /api/v1/quotes/{id}/convert` | كما 05 | — | كما 05 + `wasExpired` (R8) |
| `GET /api/v1/insights/quotes/win-loss` | `quotes.view` | `from?`، `to?` | `{ from, to, totals:{ created, converted, lost, open, expired, winRatePct, convertedValue, lostValue, avgDaysToConvert }, byReason:[{ code, ar, en, count, value, pct }], bySource:[{ source, created, converted, lost, winRatePct }], byMonth:[{ month:"YYYY-MM", created, converted, lost, winRatePct }] }` (R14، R15) |
| `PUT /api/v1/settings/quotes` | `setup.edit` + `If-Match` | `{ quoteValidDays, quoteFollowupDays, quoteExpiringDays, quoteReminderMax }` | `SettingsResponse` + `ETag` (R16) |
| `GET /api/v1/settings` | داخل | — | يضاف `quotes:{ validDays, followupDays, expiringDays, reminderMax }` |
| `/api/v1/lookups?kind=lost-reason` | كما 02 | — | الـ CRUD العادي |

## 6. البيانات الأولية
- **دايماً:** أسباب الخسارة (`lost-reason`): `price` السعر غالي، `lead-time` المدة طويلة، `competitor` اختار منافس، `no-response` ما عاد رد، `changed-mind` لغى المشروع، `design` ما عجبه التصميم/الموديل، `other` غير ذلك. القالب `quote-reminder` (الجزء 22): «مرحبا {customerName}، بنذكّرك بعرض السعر {quoteNo} من {companyName} لـ {doorCount} أبواب بقيمة {total} د.ك، صالح لتاريخ {validUntil}. لأي سؤال أو لتأكيد الطلب: {contactPhone}». المهمة `quote-followup` وقسم الملخص `quotes`. إعدادات العروض الافتراضية.
- **تطوير فقط:** على عروض الـ seed: 3 متابعتها اليوم أو فاتت، 2 بتنتهي خلال يومين، 1 منتهية، و4 خاسرة بأسباب مختلفة حتى يبين التقرير.

## 7. سيناريوهات القبول
1. **S22.1** عرض جديد من الموقع ← `validUntil = today+14` و`followUpAt = today+2` (R1).
2. **S22.2** `contact-log` على `new` ← الحالة `contacted`، `lastContactAt` مضبوط، `followUpAt = today+2`، ونشاط `quote` منكتب (R2).
3. **S22.3** `contact-log` بـ `nextFollowUp = today+100` ← 400 `failedRules:["nextFollowUp"]`؛ على عرض `converted` ← 409 `Quote.Closed` (R2، R3).
4. **S22.4** `PATCH status` لـ `lost` بدون سبب ← 400 `Quote.LostReasonRequired`؛ بسبب مجهول أو مطفي ← 422 `Quote.LostReasonUnknown`؛ بسبب `price` ← 200 و`followUpAt = null` (R5).
5. **S22.5** إعادة فتح الخاسر ← `lostReason = null` وموعد متابعة جديد (R6).
6. **S22.6** `PATCH follow-up` بـ `validUntil` قبل يوم الإنشاء ← 400؛ تمديد عرض منتهي لـ +7 ← 200 و`expired = false` (R4).
7. **S22.7** `GET /quotes?followUp=due` ← بس المفتوحة اللي موعدها اليوم أو فات، مرتّبة الأقدم أولاً؛ `followUp=x` ← 400 (R13).
8. **S22.8** `counts` على بيانات الـ seed ← `followUpDue=3، expiring=2، expired=1`.
9. **S22.9** `remind` ← رسالة `queued` بقناة `manual` و`waLink` فيه رقم العرض والمبلغ بـ 3 منازل؛ `remindersSent = 1`؛ ونشاط «تذكير واتساب» (R9).
10. **S22.10** `remind` للمرة التالتة مع `quote_reminder_max = 2` ← 409 `Quote.ReminderLimit`؛ على عرض خاسر ← 409 `Quote.Closed`.
11. **S22.11** القالب `quote-reminder` مطفي ← 409 `Message.TemplateInactive` و`remindersSent` ما بيتغيّر (R10).
12. **S22.12** موظف عنده `quotes.edit` بدون `customers.edit` بيعمل `remind` ثم `POST /messages/{id}/sent` ← 200 (18 R14).
13. **S22.13** المهمة `quote-followup` ← تنبيهين («بدها متابعة: 3» و«بتنتهي قريباً: 2») لـ `quotes.edit`؛ تشغيلها مرة تانية بنفس اليوم ← ما في تنبيهات جديدة؛ على قاعدة ما فيها شي ← ولا تنبيه (R11).
14. **S22.14** `GET /insights/digest` ← فيه قسم `quotes` بالأرقام الصح، وما فيه قسم «عروض جديدة» القديم (R12).
15. **S22.15** تحويل عرض منتهي ← 200 و`wasExpired = true` و`followUpAt = null` (R8).
16. **S22.16** `win-loss` على الـ seed ← `winRatePct` = محوّل/(محوّل+خاسر) صح، `byReason` مجموعه = عدد الخاسرة، والخاسر القديم بلا سبب تحت `unknown`؛ مدى 800 يوم ← 400 `Insights.InvalidRange` (R14، R15).
17. **S22.17** `PUT /settings/quotes` بـ `quoteValidDays = 0` ← 400 `failedRules:["quoteValidDays"]`؛ تغييره لـ 30 ← العروض الجديدة بس بتاخد +30 (R16).
18. **S22.18** حذف سبب `price` المستعمل ← 409 `Lookup.InUse` مع `usage:[{source:"quotes"}]` (R17).
19. **S22.19** الـ migration على قاعدة فيها عروض قديمة ← كل عرض إله `valid_until`، والمفتوحة إلها `follow_up_at`، والمسكّرة لا.
20. **S22.20** بدون `quotes.edit` ← 403 على `contact-log` و`follow-up` و`remind` و`status`؛ بدون دخول ← 401.

## 8. قرارات
**من المالك:** المتابعة والتذكير والتقرير مطلوبين (فكرة 6)؛ بدون روابط دفع.

**قرارات أخدتها أنا (صحّحني):**
1. «منتهي» **مشتق** وما في تحويل تلقائي لـ «خاسر»: الموظف بيقرر يمدّد أو يسكّر بسبب. وفيك تحوّل منتهي لطلب (مع تحذير)، لأنه بالواقع العميل بيرجع بعد أسبوعين.
2. الصلاحية الافتراضية **14 يوم**، والمتابعة الأولى بعد **يومين**، والتنبيه قبل الانتهاء بـ **3 أيام**، وحد التذكيرات **2** لكل عرض. كلها بالإعدادات.
3. تنبيه **ملخّص واحد باليوم** لكل نوع (مش تنبيه لكل عرض) حتى ما ينطمر الجرس.
4. سبب الخسارة **إلزامي من هلق ورايح** بس، والقديم بيضل `unknown`.
5. مجموعة التقرير حسب **تاريخ إنشاء العرض** (cohort)، فنسبة الفوز لشهر ممكن تتحسّن لما عروضه تتحوّل لاحقاً.
6. سبب الخسارة lookup قابل للتعديل (مش enum ثابت) حتى الإدارة تضيف أسبابها.

## 9. خارج النطاق
عرض السعر PDF وإرساله كملف (مؤجّل من قبل)؛ تعديل أسطر العرض (05 R17 بيضل)؛ تحويل تلقائي لـ «خاسر»؛ تعيين العرض لموظف مبيعات محدد وعمولات المبيعات؛ تذكير تلقائي للعميل بدون ضغط موظف؛ روابط الدفع.

## 10. الواجهة (rawaq-web) — بعد الباك
- **صفحة العروض:** عمود «المتابعة» بشارة (اليوم / متأخر n يوم / بينتهي بعد n / منتهي)؛ أزرار فلترة سريعة «بدها متابعة» و«بتنتهي قريباً» و«منتهية» بعدّاداتها من `counts`.
- **قائمة ⋮ بكل صف:** «سجّل تواصل» (حوار: ملاحظة + موعد المتابعة الجاي)، «تذكير واتساب» (بيفتح `<app-send-message>` من 18 بالـ `waLink`)، «تمديد الصلاحية» (تاريخ)، «خاسر» (حوار إلزامي لاختيار السبب + ملاحظة).
- **تفاصيل العرض:** سطر «صالح لـ … · آخر تواصل … · المتابعة الجاية …»، وسجل الرسائل اللي انبعتت.
- **تبويب جديد «الربح والخسارة»** بصفحة العروض: بطاقات (نسبة الفوز، قيمة المحوّل، قيمة الخاسر، متوسط أيام التحويل)، دونات أسباب الخسارة، أعمدة حسب الشهر، وجدول حسب المصدر (المصمّم / التواصل). فلتر المدى.
- **الإعدادات:** قسم «العروض» بصفحة `setup/messaging` (أو صفحة `setup/quotes`)، وصفحة lookup جديدة «أسباب الخسارة» بنفس `lookup.page`.
- **الملخص بالجرس واللوحة:** بيبين قسم العروض تلقائياً من 18.

## 12. انحرافات أثناء التنفيذ
- **توقيع الدومين:** `Quote.ChangeStatus` صار ياخد `QuoteStatusChange` (الوقت واليوم وأيام المتابعة والسبب والملاحظة)، و`Quote.Create` ياخد `QuoteSchedule` اختياري (صلاحية العرض وموعد أول متابعة؛ بدونه 14 و2 يوم من يوم الكويت). منطق التواصل والمتابعة والتذكير بالدومين (`LogContact`، `UpdateFollowUp`، `CheckCanRemind`، `RecordReminder`، `IsExpired`).
- **رمز الخطأ `Quote.FollowUpInvalid`:** المواصفة بتقول 400 مع `failedRules` بدون رمز، فأخدت رمز واحد لكل أخطاء الحقول (`nextFollowUp`، `note`، `followUpAt`، `validUntil`، `lostNote`). و`Quote.Closed` و`Quote.ReminderLimit` 409، و`Quote.LostReasonRequired` 400، و`Quote.LostReasonUnknown` 422.
- **الكاش:** تفاصيل العرض (`GET /quotes/{id}`) ما بقت بالكاش (`منتهي` بيعتمد على اليوم والرسائل على جدول تاني). قائمة العروض والعدّادات مفتاحها فيه يوم الكويت (`today`) ووسم `master-data` (نافذة «بتنتهي قريباً» من الإعدادات)، وعدّاد `counts` صار ياخد اليوم من الـ endpoint (`IClock`).
- **ترتيب فلتر المتابعة:** مع `followUp=due` الأقدم موعد متابعة أولاً، ومع `expiring`/`expired` الأقدم تاريخ انتهاء أولاً، إلا إذا انبعت `sort` غير `newest`. `none` بالأحدث أولاً.
- **تقرير الربح والخسارة:** إذا انبعت `to` بس: `from = to - 6 أشهر`، وإذا انبعت `from` بس: `to = اليوم`. `avgDaysToConvert` = 0 إذا ما في محوّل. الأشهر الفاضية بتطلع بأصفار (من شهر `from` لشهر `to`) حتى تبقى الأعمدة متصلة. الأسباب بالتقرير بأسماء الـ lookup الحالية (`ar`/`en`) و`unknown` بالعربي والإنجليزي من الكود.
- **`ReleaseOrder` (حذف الطلب، 06 R15):** العرض بيرجع `contacted` **بدون موعد متابعة** (المواصفة ما حكت)؛ يظهر بفلتر `none` حتى الموظف يحط موعد.
- **التحويل لطلب:** بيمسح `follow_up_at` و`lost_reason`/`lost_note` (قيد `ck_quotes_lost_reason` لازم)، ويرجّع `wasExpired` قبل التحويل.
- **التذكير:** المتغيّر `contactPhone` من هاتف التواصل بالإعدادات، و`companyName` و`customerName` من الرسائل (18). المستلم بدون `customerId` (العرض ما إله عميل). `Duplicate` (نفس مفتاح الرسالة) بيرجّع 200 بنفس الرسالة وبدون زيادة العدّاد (ما بيصير فعلياً إلا بسباق).
- **أسباب الخسارة:** `LookupKinds.All` صار فيه عشرة أنواع، و`LookupKinds.Public` التسعة اللي بتطلع بحزمة الموقع (فبقي `lost-reason` داخلي). الـ seed بيضيف 7 أسباب (الإجمالي 57 lookup)، والعدّاد `quotes` (`QuoteLostReasonUsageCounter`) بيحمي الحذف.
- **بيانات التطوير:** `QuoteFollowUpSeeder` منفصل (مش داخل `SalesSeeder` حتى ما يتغيّر `Q-0001`/`Q-0002` بسيناريوهات 05): تسعة عروض تواصل بدون أسطر (2 بدها متابعة، 2 بتنتهي بعد 1 و2 يوم، 1 منتهي، 4 خاسرة: price وlead-time وcompetitor وno-response). مع `Q-0002` (موعده فات) بيطلع 3 بدها متابعة. بيشتغل بـ `Seed:Demo` وبالاختبارات يدوياً (`SeedQuoteFollowUpAsync`).
- **الـ migration:** `QuoteFollowUp` (واحدة). `valid_until` و`follow_up_at` بيتعبّوا للعروض القديمة بـ SQL داخل الـ migration من يوم الإنشاء بتوقيت الكويت (+14 للصلاحية، و+2 للمفتوحة)، واختبار S22.19 بيطبّق الـ migration على قاعدة فيها عروض قديمة.
- **المهمة اليومية:** `quote-followup` بتنبّه `quotes.edit` بنوع `quote-followup`، والروابط بـ query (`/admin/quotes?followUp=due`). مفتاح منع التكرار `quote-followup:{day}` و`quote-expiring:{day}`. قسم الملخص `quotes` ترتيبه 50 (مكان `new-quotes`).
- **تعديلات على اختبارات سابقة:** الأنواع بحزمة 02 ما تغيّرت (9 للعامة)؛ عدد الـ lookups الكلي 57، وعدد قوالب 18 صار 3 (مع `quote-reminder`)، والمهام اليومية 3 (مع `quote-followup`)، وتغيير الحالة لـ `lost` بالاختبارات القديمة صار معه `lostReason`.
- **قاعدة الفرع (الجزء 26):** `.gitignore` كان بيخبّي مجلدات `Backups` (القاعدة `Backup*/`) فما انرفعت ملفات `Features/Ops/Backups` و`Endpoints/Ops/Backups` بتسليم 26 والبناء كان بينكسر؛ أضفناها بكوميت منفصل مع استثناء `!src/**/Backups/`.
- **مهمة إضافية 1 (سعر المقاول بتحويل القياس، 21 R13):** `QuoteLinePricer.PriceAsync` ياخد `customerId` اختياري وبيستعمل `ContractorPriceResolver` (20): سعر ثابت، وإلا الخصم، وإلا سعر الكتالوج، ثم `QuotePricing.ScaledUnitPrice`؛ الإكسسوارات بدون خصم. تحويل القياس بيمرّر `survey.CustomerId`؛ الطلب العام ما إله عميل فما بيتأثر. اختبارات S21.11c و11d و11e.
- **بناء:** `dotnet build -p:NuGetAudit=false` على الجهاز بسبب تحذير NU1903 (مثل الأجزاء السابقة).
- **مهمة إضافية 2 (مراجعة واجهة الجزء 18 مقابل الـ API الفعلي):** كل استدعاءات `messaging.api.ts` تطابقت مع الـ endpoints (المسارات والـ query والـ If-Match وأشكال الردود) إلا هذه الفروقات، وتم تصحيحها بمحوّل `data/http/messaging.mapper.ts` مع اختبارات (`messaging.mapper.spec.ts`) بحمولات بشكل الـ API الحقيقي: (1) صفوف `GET /messages` فيها `waLink` والنوع ما كان فيه؛ (2) `templateCode` ممكن `null`؛ (3) رد `POST /messages` فيه `body` و`version` (والـ ETag) والنوع ما كان فيه؛ (4) المتغيرات الاختيارية (`link`, `subjectType`, `emailSubject`, `sentAt`...) بتوصل `null` وبتتحوّل لـ `null` بدل `undefined`؛ (5) **رابط الملخص مع query** (`/admin/quotes?followUp=due`) كان بكرت الملخص بـ `[routerLink]` نص فبيتشفّر الـ `?` ما بيفتح؛ صار `splitLink` + `queryParams` (الجرس كان يستعمل `navigateByUrl` وشغّال)؛ (6) نصوص أخطاء ناقصة (`Message.NotFound`, `Message.Forbidden`, `Message.CustomerNotFound`, `Message.RecipientRequired`, `DailyTask.NotFound`, `Notification.NotFound`)؛ (7) حوار `SendMessage` قبل `messageId` موجود (رسالة انعملت بمكان تاني، متل تذكير العرض). حدث SSE `notification` وحمولته `{ eventId, topic, id, action, version, at, data }` مطابقة لما تتوقعه الواجهة.
