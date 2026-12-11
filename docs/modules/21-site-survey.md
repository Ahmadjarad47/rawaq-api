# الجزء 21: القياس الميداني (Site survey) — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **مسودة — بانتظار موافقة المالك**.
> المرجع من الكود (للفهم فقط): `Rawaq.Domain/Sales` (`Quote` — `MaxLines = 10`، `QuoteLine`، `QuotePricing`، `QuoteSource`)، `Rawaq.Domain/MasterData` (`SizeLimits`، `SizePreset`)،
> `Rawaq.Domain/Catalog/Product` (المقاس الافتراضي والألوان)، `Rawaq.Domain/Operations/Team`، `Rawaq.Domain/Identity/Permissions.cs` + `PermissionMask.cs`، مستندات الجزء 13.
> من الواجهة: `features/admin/quotes`، `domain/quotes/pricing.ts`، `features/site/configurator`.

## 1. الهدف
اليوم الفني بيروح يقيس الفتحات على ورقة، وبعدين حدا بالمكتب بينقل الأرقام لعرض سعر بإيده — وهون بتصير أغلاط القياس. هالجزء بيعطي:
- **نموذج قياس منظّم** (`Survey`) لزيارة ميدانية: العميل والعنوان وتاريخ الزيارة والفني، وتحته **فتحات** (`SurveyOpening`): الغرفة، العرض، الارتفاع، سماكة الحيط، اتجاه الفتح، المنتج المقترح، اللون، الكمية، ملاحظات.
- **تحويل لعرض سعر**: الفتحات المتطابقة بتتجمّع بسطر واحد بكمية، والسيرفر بيسعّر بنفس قواعد 05 (ومع أسعار المقاول من الجزء 20 إذا القياس إله عميل).
- **PDF مصمّم** لورقة القياس بيتسلّم للعميل.
- الروابط مصمّمة حتى نموذج الموبايل (PWA بالجزء 17) يقدر يشتغل **بدون نت ويزامن بعدين** (معرّفات من العميل، إنشاء idempotent).

بيعتمد على: 02 (حدود المقاسات)، 03 (المنتجات والألوان)، 04 (العملاء)، 05 (العروض والتسعير)، 08 (الفرق)، 13 (مولّد PDF)، 20 (سعر المقاول — اختياري، إذا مبني قبل).
بيستعمله: 15 (صور الفتحات لاحقاً)، 17 (تطبيق الفني).

## 2. الجداول

### 2.1 `operations.surveys` (جديد)
| العمود | النوع | ملاحظات |
|---|---|---|
| `id` | uuid PK | |
| `client_id` | uuid NULL UNIQUE | معرّف بيولّده الجهاز (للمزامنة بدون نت)؛ partial `WHERE client_id IS NOT NULL` |
| `no` | text NOT NULL UNIQUE | `SRV-YYYY-NNNNN` (`numbering.counters`، `scope='survey'`، سنوي) |
| `customer_id` | uuid NULL FK `crm.customers` RESTRICT | |
| `quote_id` | uuid NULL FK `sales.quotes` SET NULL | عرض الموقع اللي انطلب القياس بسببه (اختياري) |
| `contact_name` | text NOT NULL | 2..120 — لقطة (من العميل أو العرض أو يدوي) |
| `phone` | text NOT NULL | ≥ 8 أرقام (`PhoneKey`) |
| `address` | text NOT NULL | 2..200 |
| `city` | text NULL | ≤ 80 |
| `visit_date` | date NOT NULL | |
| `team_id` | uuid NULL FK `operations.teams` RESTRICT | |
| `surveyor` | text NULL | ≤ 80 — اسم الفني (أعضاء الفرق أسماء نصية) |
| `status` | text NOT NULL | `draft` · `submitted` · `converted` · `cancelled`؛ CHECK |
| `submitted_at` · `converted_at` · `cancelled_at` | timestamptz NULL | |
| `notes` | text NULL | ≤ 500 |
| + أعمدة `AuditableEntity` | | |

فهارس: `(status, visit_date DESC)`، `(customer_id)`، `(team_id, visit_date)`.

### 2.2 `operations.survey_openings` (جديد)
| العمود | النوع | ملاحظات |
|---|---|---|
| `id` | uuid PK | |
| `survey_id` | uuid FK CASCADE | |
| `client_id` | uuid NULL | فريد ضمن القياس `UNIQUE (survey_id, client_id)` |
| `position` | smallint NOT NULL | الترتيب 1..100 |
| `label` | text NOT NULL | الغرفة/الموقع 1..60 («غرفة نوم 1»، «المدخل») |
| `width` · `height` | smallint NOT NULL | سم، CHECK `30..1000` (حد فيزيائي؛ حدود الإعدادات بالقواعد) |
| `wall_depth` | smallint NULL | سماكة الحيط سم، CHECK `5..80` |
| `direction` | text NOT NULL | `left-in` · `right-in` · `left-out` · `right-out` · `double` · `sliding`؛ CHECK |
| `product_id` | uuid NULL FK `catalog.products` RESTRICT | المنتج المقترح |
| `color` | text NULL | رمز من ألوان المنتج |
| `accessory_codes` | text[] NULL | null = الافتراضية (نفس 05 R8)؛ `{}` = بدون |
| `qty` | smallint NOT NULL DEFAULT 1 | CHECK `1..50` |
| `notes` | text NULL | ≤ 200 |

### 2.3 `sales.quotes` (تعديل)
| العمود | التغيير |
|---|---|
| `survey_id` | uuid NULL FK `operations.surveys` SET NULL؛ فهرس partial |
| `source` | قيمة جديدة `survey` (= 2) بـ `QuoteSource` والـ CHECK |

### الكاش والأحداث
- `ChangeMap`: `Survey` → `surveys`، `surveys:{id}`، و`customers:{customerId}` إذا في عميل. التحويل بيلمس `quotes` كمان.
- SSE: topic `surveys` (`created` · `updated` · `deleted`)، فلترة `quotes.view`.
- عدّادات الاستعمال: `IUsageCounter<Customer>` ← `surveys`؛ `IUsageCounter<Team>` ← `surveys`؛ `IUsageCounter<Product>` ← `survey-openings`.

## 3. الصلاحيات
ما في مفاتيح صلاحيات جديدة ولا module جديد (القرار 7، والسبب ميزانية البتّات): القياسات بتمشي على مفاتيح `quotes`.

| العملية | المفتاح |
|---|---|
| القائمة، التفاصيل، الـ PDF | `quotes.view` |
| إنشاء، تعديل، تقديم، إعادة فتح، إلغاء، حذف مسودة | `quotes.edit` |
| التحويل لعرض سعر | `quotes.edit` |


## 4. قواعد العمل
| # | القاعدة | الخطأ |
|---|---|---|
| R1 | الحقول: الاسم 2..120، التلفون ≥ 8 أرقام، العنوان 2..200، المدينة ≤ 80، الفني ≤ 80، الملاحظات ≤ 500، تاريخ الزيارة ضمن ±1 سنة من اليوم | `Survey.Invalid` (400، `failedRules`) |
| R2 | إذا `customerId` انبعت: العميل موجود ونشط، والاسم والتلفون بيتعبّوا منه إذا ما انبعتوا. إذا `quoteId` انبعت: العرض موجود، والاسم والتلفون والمدينة من العرض | `Survey.CustomerNotFound` / `Survey.QuoteNotFound` (422) |
| R3 | الفريق إذا انبعت: موجود ونشط | `Survey.TeamNotFound` (422) |
| R4 | **إنشاء idempotent:** `clientId` موجود من قبل ← 200 بنفس القياس (مش 201، وما بينعمل نسخة تانية)، بشرط نفس المستخدم المنشئ؛ مستخدم تاني ← تعارض | `Survey.ClientIdTaken` (409) |
| R5 | الفتحات 0..100 بالمسودة؛ ≥ 1 للتقديم. الغرفة 1..60، الكمية 1..50، الملاحظات ≤ 200، المقاس 30..1000، الحيط 5..80، الاتجاه من القائمة | `Survey.OpeningInvalid` (400، `errors` بمفاتيح `openings[3].width`) |
| R6 | المنتج إذا انبعت: موجود (ومش لازم نشط بالمسودة)؛ اللون إذا انبعت لازم من ألوان المنتج؛ الإكسسوارات من المسموح (05 R8) | `Survey.ProductNotFound` / `Survey.ColorNotOffered` / `Survey.AccessoryNotAllowed` (422) |
| R7 | التعديل (`PUT`) **استبدال كامل** للفتحات: فتحة بـ `clientId` موجود بتتحدّث، الناقصة بتنحذف، الجديدة بتنضاف؛ مسموح بـ `draft` بس | `Survey.NotEditable` (409) |
| R8 | **التقديم** (`submit`): من `draft`، ≥ 1 فتحة، وكل فتحة **ضمن حدود المقاسات** بالإعدادات (`SizeLimits`). المسودة بتقبل أي مقاس فيزيائي وبترجع `outOfRange: true` لكل فتحة خارج الحدود كتحذير | `Survey.NotDraft` (409) / `Survey.SizeOutOfRange` (422، `openings: [positions]`) |
| R9 | **إرجاع للمسودة** (`reopen`): من `submitted` بس (قبل التحويل) | `Survey.NotSubmitted` (409) |
| R10 | **التحويل** (`convert`): من `submitted`؛ كل فتحة إلها منتج **نشط** ولون | `Survey.NotSubmitted` (409) / `Survey.OpeningIncomplete` (422، `openings: [positions]`) |
| R11 | **التجميع:** الفتحات اللي إلها نفس (`product_id`، `color`، `width`، `height`، مجموعة الإكسسوارات بعد التطبيع) بتصير **سطر واحد** والكمية = مجموع الكميات. الاتجاه وسماكة الحيط **ما بيفرّقوا السعر** فما بيدخلوا بالمفتاح؛ بيطلعوا بالـ PDF وبملاحظات العرض. ترتيب الأسطر حسب أول فتحة بكل مجموعة | — |
| R12 | **أكتر من 10 أسطر** (`Quote.MaxLines`): بينقسم لعدة عروض، كل عرض ≤ 10 أسطر، **بمعاملة وحدة**، كلهم `survey_id` نفسه، وملاحظة كل عرض «من القياس SRV-… (2/3)». المجموعات ما بتتقسم بين عرضين. الحد الأقصى 100 فتحة ← ≤ 10 عروض | — |
| R13 | **التسعير:** نفس 05 R7–R9 بالسيرفر (`QuotePricing`)؛ إذا القياس إله `customerId` والجزء 20 مبني ← السعر الأساسي من `ContractorPricing.BasePrice` (20 R16) | — |
| R14 | العروض الناتجة: `source = survey`، الحالة `contacted` (الزبون متواصل أصلاً، فما بيطلع toast «عرض جديد»)، الاسم والتلفون والمدينة من القياس؛ القياس ← `converted`؛ نشاط `quote` لكل عرض ونشاط `survey` للقياس | — |
| R15 | التحويل **مرة وحدة**؛ تحويل تاني ← 409. العرض الأصلي (`quote_id`) ما بيتغيّر، والعروض الجديدة مربوطة بالقياس | `Survey.AlreadyConverted` (409) |
| R16 | **الإلغاء** (`cancel`): من `draft` أو `submitted` | `Survey.NotCancellable` (409) |
| R17 | **الحذف:** `draft` أو `cancelled` بس | `Survey.NotDeletable` (409) |
| R18 | الـ PDF: أي حالة غير `cancelled`؛ المسودة بعلامة مائية «مسودة» | `Survey.Cancelled` (409) |
| R19 | `lang` = `ar` · `en` | `Document.InvalidLang` (400) |

## 5. الروابط
| الرابط | الصلاحية | الطلب | الرد |
|---|---|---|---|
| `GET /api/v1/surveys` | `quotes.view` | `status` (`draft`\|`submitted`\|`converted`\|`cancelled`\|`all`)، `teamId`، `customerId`، `from`، `to` (تاريخ الزيارة)، `q` (رقم/اسم/تلفون/عنوان)، `sort` (`visit`\|`newest`)، `page`، `pageSize` ≤ 200 | `PagedList<SurveyListItem>`: `id, no, contactName, phone, address, visitDate, teamName, surveyor, status, openingsCount, doorCount, quotes: [{ id, no }], version` |
| `GET /api/v1/surveys/counts` | `quotes.view` | — | `{ all, draft, submitted, converted, cancelled, today }` |
| `GET /api/v1/surveys/{id}` | `quotes.view` | — | التفاصيل + `openings: [{ id, clientId, position, label, width, height, wallDepth, direction, productId, productName, productNameEn, color, accessoryCodes, qty, notes, outOfRange }]` + `quotes` + `ETag` |
| `POST /api/v1/surveys` | `quotes.edit` | `{ clientId?, customerId?, quoteId?, contactName?, phone?, address, city?, visitDate, teamId?, surveyor?, notes?, openings: [...] }` | 201 + `Location` + `ETag`؛ أو **200** إذا `clientId` مكرر لنفس المستخدم (R4) |
| `PUT /api/v1/surveys/{id}` | `quotes.edit` + `If-Match` | نفس الجسم (الفتحات بـ `clientId`) | 200 + `ETag` (R7) |
| `POST /api/v1/surveys/{id}/submit` | `quotes.edit` + `If-Match` | — | 200 + `ETag` (R8) |
| `POST /api/v1/surveys/{id}/reopen` | `quotes.edit` + `If-Match` | — | 200 + `ETag` (R9) |
| `POST /api/v1/surveys/{id}/convert` | `quotes.edit` + `If-Match` | — | 200: `{ survey, quotes: [{ id, no, total, lines }] }` + `ETag`؛ `ITransactionalCommand` (R10–R15) |
| `POST /api/v1/surveys/{id}/cancel` | `quotes.edit` + `If-Match` | — | 200 + `ETag` (R16) |
| `DELETE /api/v1/surveys/{id}` | `quotes.edit` + `If-Match` | — | 204 (R17) |
| `GET /api/v1/surveys/{id}/sheet.pdf` | `quotes.view` | `lang` | `application/pdf`، `SRV-2026-00012.pdf`، `inline` (R18) |
| `GET /api/v1/quotes` · `/{id}` | كما في 05 | فلتر جديد `source=survey` | يضاف `survey: { id, no } \| null` |

## 6. التصميم (ورقة القياس PDF — A4 عمودي، نفس هوية 13)
1. **الرأس**: الشعار وبيانات الشركة، وعلى الجهة التانية «ورقة قياس» برقمها وتاريخ الزيارة.
2. **بطاقتين**: «العميل» (الاسم، التلفون، العنوان، المدينة) و«الزيارة» (الفريق، الفني، الحالة، عدد الفتحات وعدد الأبواب).
3. **جدول الفتحات**: # · الغرفة · العرض × الارتفاع (سم، أرقام ثابتة العرض) · الحيط · الاتجاه (**أيقونة صغيرة** لكل اتجاه + كلمة) · المنتج المقترح · اللون (اسم اللون من lookup `door-color`) · الكمية · ملاحظات. الفتحة خارج الحدود بإطار برتقالي وعلامة «خارج الحدود».
4. **ملخص بالأسفل**: عدد الفتحات، مجموع الأبواب، وتجميع حسب المنتج (منتج × كمية).
5. **مكان توقيعين**: «العميل» و«الفني» (فاضيين لحد الجزء 15)، وسطر «القياسات نهائية بعد توقيع العميل».
6. **مسودة** = علامة مائية مائلة رمادية؛ **محوّل** = شارة «تحوّل لعرض Q-…» بالرأس.
7. الأسعار **ما بتطلع** بورقة القياس (العرض هو المستند المسعّر).

## 7. البيانات الأولية
- دايماً: ولا شي (العدّاد `survey` بيتولّد عند أول استعمال).
- تطوير فقط: 4 قياسات: مسودة فيها فتحة خارج الحدود، مقدّم جاهز للتحويل بـ 6 فتحات (4 منها متطابقة)، مقدّم كبير بـ 14 مجموعة (لتجربة التقسيم)، ومحوّل مربوط بعرض.

## 8. سيناريوهات القبول
1. **S21.1** إنشاء قياس بعميل موجود بدون اسم وتلفون ← بيتعبّوا من العميل، رقم `SRV-2026-00001`، الحالة `draft` (R2).
2. **S21.2** نفس الطلب بنفس `clientId` مرتين ← المرة التانية 200 بنفس `id` وما في نسخة تانية (R4)؛ مستخدم تاني بنفس `clientId` ← 409.
3. **S21.3** فتحة عرضها 20 ← 400 بمفتاح `openings[0].width` (R5).
4. **S21.4** مسودة بفتحة 300×300 (فوق حدود الإعدادات) ← بتنحفظ مع `outOfRange: true`؛ التقديم ← 422 `Survey.SizeOutOfRange` مع رقم الفتحة (R8).
5. **S21.5** لون مش من ألوان المنتج ← 422 `Survey.ColorNotOffered` (R6).
6. **S21.6** تعديل قياس `submitted` ← 409 `Survey.NotEditable`؛ بعد `reopen` ← مسموح (R7، R9).
7. **S21.7** `PUT` بفتحتين بنفس `clientId` القديم وفتحة جديدة وحذف وحدة ← النتيجة 3 فتحات والمحذوفة راحت (R7).
8. **S21.8** تحويل قياس فيه فتحة بدون منتج ← 422 `Survey.OpeningIncomplete` مع رقمها (R10).
9. **S21.9** تحويل 6 فتحات منها 4 متطابقة (نفس المنتج واللون والمقاس، اتجاهات مختلفة) ← عرض واحد بـ 3 أسطر، السطر الأول كمية 4، `source = survey`، الحالة `contacted`، والقياس `converted` (R11، R14).
10. **S21.10** تحويل 14 مجموعة ← عرضين (10 + 4) بمعاملة وحدة، الاتنين `survey_id` نفسه وملاحظاتهم «(1/2)» و«(2/2)» (R12).
11. **S21.11** التسعير بالتحويل مطابق لـ S5.1 (منتج 64، 100×230 ← 75.0 + إكسسوارات)؛ قياس لعميل مقاول بسعر ثابت (الجزء 20) ← السعر الأساسي من قائمة المقاول (R13).
12. **S21.12** تحويل تاني ← 409 `Survey.AlreadyConverted` (R15).
13. **S21.13** التحويل (أو الإنشاء/التعديل/التقديم) بدون `quotes.edit` ← 403؛ القراءة (القائمة/التفاصيل/الـ PDF) بدون `quotes.view` ← 403؛ بدون دخول ← 401.
14. **S21.14** حذف قياس `submitted` ← 409؛ إلغاؤه وبعدين حذفه ← 204 (R16، R17).
15. **S21.15** `sheet.pdf` لمسودة ← `%PDF`، فيه «مسودة» ورقم القياس وأبعاد كل فتحة؛ لقياس ملغى ← 409 (R18).
16. **S21.16** `lang=fr` ← 400؛ `lang=en` ← PDF إنجليزي LTR (R19).
17. **S21.17** بدون `If-Match` ← 428؛ بـ ETag قديم ← 412.
18. **S21.18** `GET /quotes?source=survey` ← بس العروض الناتجة عن القياس، وكل وحدة فيها `survey: { id, no }`.
19. **S21.19** حذف منتج مستعمل بفتحة ← 409 مع `usage: [{ source: "survey-openings", n }]`.

## 9. قرارات
**من المالك:** فكرة القياس الميداني المنظّم اللي بيتحوّل لعرض سعر (الفكرة 4)؛ كل PDF بتصميم مرتّب؛ الصور والتوقيع بالجزء 15 وتطبيق الفني بالجزء 17.

**قرارات أخدتها (صحّحني):**
1. **أكتر من 10 أسطر ← تقسيم لعدة عروض** بمعاملة وحدة، مش رفض. لأنه فيلا فيها 25 فتحة شي عادي، والرفض بيخلّي القياس ما إله فايدة. البديل (سؤال إلك): نرفع `MaxLines` للعروض الداخلية (`source = survey`) لـ 100 ونخلّي العشرة للموقع العام بس — أبسط للزبون (عرض واحد) بس بيغيّر قاعدة بالجزء 05.
2. **التحويل دايماً بيعمل عرض جديد** (مش تعبئة عرض موجود): العروض اليوم ما إلها تعديل، وأسطرها لقطة لطلب الزبون من الموقع. العرض الأصلي بيضل متل ما هو ومربوط بالقياس للمرجع.
3. **الاتجاه وسماكة الحيط ما بيأثّروا على السعر** ولا على التجميع (التسعير الحالي ما بيعرفهم)؛ بيطلعوا بورقة القياس.
4. المسودة بتقبل مقاسات خارج حدود الإعدادات (القياس الحقيقي هيك)، والتقديم بيرفضها. يعني المكتب بيقرّر: يعدّل المقاس أو يوسّع الحدود.
5. الفني **اسم نصي** + فريق اختياري، لأن أعضاء الفرق بـ 08 أسماء مش مستخدمين.
6. **المزامنة بدون نت:** الإنشاء idempotent بـ `clientId`، والفتحات إلها `clientId`. التعديل عادي بـ `If-Match`؛ حل التعارضات وطابور المزامنة بالجزء 17.
7. **مفاتيح الصلاحيات:** ما في module ولا مفاتيح جديدة للقياسات؛ `quotes.view` للقراءة و`quotes.edit` للباقي (والتحويل لعرض بيحتاج `quotes.edit` بس). قرار أخدته أنا، والسبب ميزانية البتّات (كل module جديد بياخد 6 بتّات من 128، المستعمل منها 102، والأجزاء 14–17 بدها مكان)؛ الوحدة الجديدة الوحيدة بالأجزاء 18–26 هي `aftersales`.
8. نوع نشاط جديد `survey` (تقديم، تحويل، إلغاء) بـ `ActivityKind` مع CHECK.
9. ورقة القياس **بدون أسعار**.

## 10. خارج النطاق
صور الفتحات والتوقيع الإلكتروني (الجزء 15)، تطبيق الفني وطابور المزامنة (الجزء 17)، رسم كروكي للغرفة، ربط بمتر ليزر بلوتوث، اقتراح منتج تلقائي من المقاس، جدولة زيارة القياس بالتقويم (الجزء 16)، تحويل القياس لطلب مباشرة بدون عرض، تعديل عرض موجود، Excel للقياسات، إرسال الورقة واتساب (الجزء 18).

## 11. الواجهة (rawaq-web) — بعد الباك
- **قائمة جديدة** «القياسات» بمجموعة المبيعات (`/admin/surveys`، صلاحية `quotes.view`): تبويبات بالحالة مع عدّادات، فلتر الفريق والتاريخ، KPI «زيارات اليوم».
- **نموذج القياس** `/admin/surveys/:id` (ومن نفس الشاشة إنشاء): رأس (عميل بـ autocomplete أو اسم وتلفون، عنوان، تاريخ، فريق، فني)، وجدول فتحات **سريع الإدخال**: زر «نسخ الفتحة» و«+ فتحة»، اختيار الاتجاه بأيقونات، المقاسات الجاهزة (`SizePreset`) كأزرار، إطار برتقالي للمقاس خارج الحدود. مصمّم للموبايل أول (الفني بيعبّيه بالموقع) ليصير أساس الجزء 17.
- أزرار الحالة: «تقديم»، «إرجاع للمسودة»، «تحويل لعرض سعر» (بيفتح معاينة التجميع وعدد العروض قبل التأكيد)، «ورقة القياس PDF»، «إلغاء».
- **صفحة العروض**: شارة «من قياس SRV-…» وفلتر المصدر `survey`.
- **صفحة العميل**: تبويب «القياسات».
