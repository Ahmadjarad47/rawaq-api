# الجزء 25: التقييم بعد التركيب وآراء العملاء بالموقع — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **مُسلَّم** (المواصفة موافق عليها، والتسليم 2026-12-12).
> المرجع من الواجهة (للفهم فقط): `features/site/projects`، `features/site/home`، `features/site/shell`، `features/admin/delivery`.
> بيكمّل الجزء [19](19-aftersales.md) (نفس الـ schema `aftersales` ونفس الصلاحيات).

## 1. الهدف
بعد التركيب ما في شي بيقيس رضا الزبون، والموقع ما فيه ولا رأي حقيقي. هالجزء:
- بيجهّز **طلب تقييم** لكل طلب بيتركّب، وبعد يوم (قابل للتعديل) بيحط رسالة بالطابور للزبون فيها رابط خاص.
- **صفحة عامة** بالرابط: نجوم 1..5، تعليق، الاسم اللي بيظهر، وموافقة على النشر.
- الإدارة **بتراجع** التقييمات (نشر / إخفاء)، والتقييم الضعيف بيوصّل إشعار فوري حتى حدا يتصل بالزبون.
- التقييمات المنشورة بالموافقة بتطلع **بالموقع** (الصفحة الرئيسية وصفحة المشاريع).
- بعد الإرسال، صفحة الشكر بتعرض **رابط تقييم Google** من الإعدادات **لكل عميل بغض النظر عن نجومه** (Google بتمنع «انتقاء» مين يطلب منه التقييم).
- متوسط التقييم **لكل فريق تركيب** للجزء 24.

بيعتمد على: 06 (`IOrderStageObserver` المضاف بالجزء 19)، 08 (الفرق والمهام)، 04 (هاتف العميل)، 18 (`ICustomerMessenger`، `INotifier`، `IDailyTask`)، 19 (الـ schema والصلاحيات و`PublicSite:BaseUrl`).
بيستعمله: 24 (`IReviewStats`)، الموقع العام (آراء العملاء).

## 2. الجداول

### 2.1 `aftersales.reviews`
| العمود | النوع | قيود |
|---|---|---|
| `id` | uuid PK | |
| `order_id` | uuid NOT NULL | FK `sales.orders` RESTRICT؛ **UNIQUE** (تقييم واحد لكل طلب) |
| `team_id` | uuid NULL | FK `operations.teams` RESTRICT — فريق آخر مهمة تركيب `done` (snapshot) |
| `public_token` | text NOT NULL | UNIQUE، 32 hex (نفس صيغة 19) |
| `status` | text NOT NULL | CHECK `IN ('pending','requested','submitted','approved','hidden')` |
| `installed_on` | date NOT NULL | |
| `requested_at` | timestamptz NULL | وقت ما انحطّت الرسالة بالطابور |
| `request_count` | smallint NOT NULL DEFAULT 0 | CHECK `0..3` |
| `expires_on` | date NULL | `requested_at + review_link_valid_days` |
| `rating` | smallint NULL | CHECK `rating BETWEEN 1 AND 5` |
| `comment` | text NULL | ≤ 1000 |
| `display_name` | text NULL | ≤ 60 |
| `consent_publish` | boolean NOT NULL DEFAULT false | |
| `city` | text NULL | snapshot من العميل (للعرض بالموقع) |
| `family` | text NULL | عائلة أكتر منتج بالطلب (للعرض) |
| `submitted_at` | timestamptz NULL | |
| `moderated_at` | timestamptz NULL، `moderated_by` uuid NULL | |
| `moderation_note` | text NULL | ≤ 300 (داخلي) |
| `created_*`، `updated_*`، `version` | | |

- CHECK: `(status IN ('submitted','approved','hidden')) = (rating IS NOT NULL AND submitted_at IS NOT NULL)`.
- CHECK: `status <> 'approved' OR consent_publish`.
- فهارس: `(status, submitted_at DESC)`، جزئي `(submitted_at DESC) WHERE status = 'approved'` (للموقع)، `(team_id, submitted_at)`، جزئي `(installed_on) WHERE status = 'pending'` (للمهمة اليومية).

### 2.2 `masterdata.settings` — قسم **التقييمات**
| العمود | النوع | الافتراضي |
|---|---|---|
| `review_requests_enabled` | boolean | `true` |
| `review_request_delay_days` | smallint (0..14) | `1` |
| `review_link_valid_days` | smallint (7..180) | `60` |
| `google_review_url` | text NULL | NULL (لازم `https://`، ≤ 300) |

### 2.3 العقود
- مراقب `ReviewStageObserver : IOrderStageObserver` (العقد من 19): وصول الطلب للمرحلة 5 ← صف `pending` إذا ما في صف للطلب.
- `IReviewStats.ForTeamsAsync(DateOnly from, DateOnly to, ct)` ← `TeamReviewStats(TeamId, Count, Average)` على التقييمات `submitted/approved/hidden` اللي `submitted_at` (يوم الكويت) `∈ [from,to]`. **المخفية بتنحسب** (الإخفاء للعرض العام مش للقياس).
- `IUsageCounter<Order>` ← `reviews`؛ `IUsageCounter<Team>` ← `reviews`.

### 2.4 الكاش والأحداث
- `ChangeMap`: `Review` ← topic `reviews`، tags `reviews`، `reviews:{id}`، `orders:{orderId}`؛ والانتقال من/إلى `approved` بيلمس tag `reviews-public`.
- `GET /public/reviews` مكاش بـ tag `reviews-public` (10 دقايق).
- بث topic `reviews` بصلاحية `aftersales.view`.

## 3. الصلاحيات
نفس موديول `aftersales` من الجزء 19 (ما في بتات جديدة):
| العملية | المفتاح |
|---|---|
| قراءة التقييمات والملخص | `aftersales.view` |
| إرسال/إعادة إرسال طلب تقييم يدوي | `aftersales.create` |
| المراجعة (نشر/إخفاء) | `aftersales.edit` |
| إعدادات التقييمات | `setup.edit` |
| الصفحة العامة والإرسال وقائمة الموقع | مجهول (`public-read` / `public-write`) |

## 4. قواعد العمل
| # | القاعدة | الخطأ |
|---|---|---|
| R1 | وصول الطلب للمرحلة 5 ← صف `pending` (idempotent على `order_id`). `installed_on` و`team_id` بنفس قاعدة 19 R2 | — |
| R2 | المهمة اليومية `reviews.requests`: كل `pending` و`installed_on + delay ≤ today` وطلبه مش ملغى والإعداد مفعّل ← `ICustomerMessenger.Queue("reviews.request", phone, lang, {customerName, link}, orders:{id}, "review:{orderId}:1")`، `status = requested`، `request_count = 1`، `expires_on`. `delay = 0` بيعمل نفس الشي فوراً بالمراقب | — |
| R3 | عميل بدون هاتف صالح ← بيضل `pending` وبينكتب تحذير، وبيبيّن بقائمة الإدارة «ما في هاتف» | — |
| R4 | `GET /public/reviews/{token}`: رمز غير موجود ← 404؛ `pending` ← 404 (الرابط لسا ما انبعت)؛ `requested` وانتهى ← `state: expired`؛ مقدَّم ← `state: submitted` | `Review.NotFound` (404) |
| R5 | الإرسال: `rating` 1..5، `comment` ≤ 1000، `displayName` ≤ 60 (افتراضي: الاسم الأول للعميل)، `consentPublish` bool؛ فخ `website` ← 204 | `Review.Invalid` (400، `failedRules`) |
| R6 | الإرسال **مرة وحدة**؛ التاني ← 409 | `Review.AlreadySubmitted` (409) |
| R7 | الإرسال بعد `expires_on` | `Review.Expired` (410) |
| R8 | رد الإرسال فيه `googleReviewUrl` **لكل** تقييم مُرسل بغض النظر عن عدد النجوم (ممنوع أي شرط على النجوم أو التعليق، لأنه Google بتمنع review gating) إذا الرابط معبّى؛ وإذا الرابط فاضي ما بيرجع شي | — |
| R9 | `rating ≤ 2` ← `INotifier.Notify(aftersales.view, "reviews.low", {orderNo, rating}, "/admin/aftersales?tab=reviews&review={id}", "review-low:{id}")` بنفس المعاملة | — |
| R10 | المراجعة: `approve` بس لـ `submitted` أو `hidden` **ومع** `consent_publish`؛ `hide` لـ `submitted` أو `approved` | `Review.NoConsent` (409) / `Review.InvalidTransition` (409) |
| R11 | الإدارة **ما بتعدّل** نص الزبون ولا نجومه؛ بس بتنشر أو بتخفي مع ملاحظة داخلية | — |
| R12 | طلب يدوي `POST /orders/{id}/review-request`: الطلب بالمرحلة 5 ومش ملغى؛ إذا ما في صف بيعمله (للطلبات القديمة)؛ `pending/requested` ← رسالة جديدة بمفتاح `review:{orderId}:{n}` و`expires_on` بيتجدّد؛ `request_count ≤ 3`؛ مقدَّم ← 409 | `Review.OrderNotInstalled` (409) / `Review.TooManyRequests` (409) / `Review.AlreadySubmitted` (409) |
| R13 | قائمة الموقع: `approved` بس، الأحدث أول، `limit` 1..24 (افتراضي 6)، `minRating?`. الحقول: `displayName`، `rating`، `comment`، `city`، `family`، `submittedOn` — **بدون** هاتف ولا رقم طلب ولا اسم كامل | — |
| R14 | **ما في متوسط عام** بالموقع بهالجزء (الإخفاء رح يخلّيه مضلّل)؛ الملخص بالإدارة بس | — |
| R15 | إعدادات: `google_review_url` لازم `https://` و≤ 300؛ باقي الحدود متل §2.2 | `Settings.ReviewsInvalid` (400، `failedRules`) |

## 5. الروابط
| الرابط | الصلاحية | الطلب | الرد |
|---|---|---|---|
| `GET /api/v1/public/reviews/{token}` | مجهول، `public-read` | — | `{ state: open\|submitted\|expired, companyName, doorCount, installedOn, rating?, googleReviewUrl? }`؛ `no-store` + `noindex` (R4) |
| `POST /api/v1/public/reviews/{token}` | مجهول، `public-write` + فخ + 32KB | `{ rating, comment?, displayName?, consentPublish, website }` | 200 `{ googleReviewUrl? }` (R5–R9) |
| `GET /api/v1/public/reviews` | مجهول، `public-read` | `limit?`، `minRating?` | `[{ displayName, rating, comment?, city?, family?, submittedOn }]` (R13) |
| `GET /api/v1/reviews` | `aftersales.view` | `status?`، `rating?`، `teamId?`، `from?`، `to?`، `q?`، paging | صفحة `{ id, orderId, orderNo, customerName, teamName?, status, rating?, comment?, consentPublish, requestedAt?, submittedAt?, noPhone }` |
| `GET /api/v1/reviews/{id}` | `aftersales.view` | — | التفاصيل + `publicUrl` + `ETag` |
| `POST /api/v1/reviews/{id}/moderation` | `aftersales.edit` + `If-Match` | `{ action: approve\|hide, note? }` | 200 + `ETag` (R10) |
| `POST /api/v1/orders/{id}/review-request` | `aftersales.create` | — | 200 `{ reviewId, status, requestCount, publicUrl }` (R12) |
| `GET /api/v1/reviews/summary` | `aftersales.view` | `from?`، `to?` | `{ count, average, distribution:[n1..n5], responseRate, byTeam:[{teamId, name, count, average}] }` |
| `PUT /api/v1/settings/reviews` | `setup.edit` + `If-Match` | `{ enabled, delayDays, linkValidDays, googleReviewUrl? }` | `SettingsResponse` + `reviews:{…}` (R15) |
| `GET /api/v1/orders/{id}` (06) | `orders.view` | — | يضاف `review: { status, rating? }` |

`responseRate` = المقدَّمة ÷ المطلوبة بالفترة.

## 6. التصميم
- **الرسالة** (`reviews.request`، عربي وإنجليزي بجدول قوالب 18): قصيرة وشخصية، مثلاً «أهلاً {customerName}، شكراً لاختيارك رواق. كيف كانت تجربة التركيب؟ قيّمنا بدقيقة: {link}».
- **صفحة التقييم العامة**: بطاقة وحدة بنص الشاشة على الموبايل، شعار، سؤال واحد كبير «كيف كانت تجربتك؟»، 5 نجوم كبيرة سهلة اللمس (≥ 44px)، بعد اختيار النجوم بيطلع التعليق والاسم والموافقة (checkbox مش معلَّم افتراضياً، نصه واضح: «بوافق ينعرض تقييمي باسمي المختصر على موقع رواق»)، زر إرسال واحد.
- **صفحة الشكر**: زر Google واضح «شاركنا رأيك على Google» (رابط خارجي) **لكل** عميل بعد الإرسال، بنفس الشكل لكل النجوم (غير مشروط)؛ وللتقييم الضعيف (≤ 2) كمان جملة «وصلتنا ملاحظتك، رح نتواصل معك» (التنبيه الداخلي R9 بيضل).
- **بالموقع**: قسم «آراء عملائنا» بنفس الطابع الهادي للصفحة الرئيسية، بطاقات فيها النجوم والتعليق والاسم المختصر والمدينة، بدون carousel متحرّك تلقائياً.

## 7. البيانات الأولية
- دايماً: إعدادات §2.2؛ قالب `reviews.request` (عربي وإنجليزي) بجدول قوالب 18.
- الـ migration **ما بتعمل** صفوف للطلبات القديمة (ما منبعت رسائل لزباين قدام فجأة)؛ الطلب اليدوي R12 للي بدك ياه.
- تطوير فقط: 8 تقييمات بحالات ونجوم مختلفة (منها 3 منشورة بموافقة) على طلبات الـ seed المركّبة.

## 8. سيناريوهات القبول
1. **S25.1** طلب وصل للمرحلة 5 ← صف `pending` واحد؛ رجوع وتركيب تاني ← ما في صف تاني (R1).
2. **S25.2** المهمة اليومية بعد يوم التأخير ← رسالة `reviews.request` بالطابور، `status = requested`؛ تشغيلها مرة تانية ← ما في رسالة جديدة (R2).
3. **S25.3** `delay = 0` ← الرسالة بتنحط مع وصول المرحلة 5 مباشرة (R2).
4. **S25.4** الإعداد مطفي ← ما في رسائل والصف بيضل `pending` (R2).
5. **S25.5** عميل بلا هاتف صالح ← بيضل `pending` و`noPhone = true` بالقائمة (R3).
6. **S25.6** `GET /public/reviews/{token}` لصف `pending` ← 404؛ لـ `requested` ← `state: open` (R4).
7. **S25.7** إرسال 5 نجوم و3 نجوم و1 نجمة مع رابط Google معبّى ← 200 وفيه `googleReviewUrl` بكل الحالات (R8)؛ والرابط فاضي ← بدونه.
8. **S25.8** إرسال نجمتين ← إشعار `reviews.low` للي عندهم `aftersales.view` (R9).
9. **S25.9** إرسال تاني ← 409 `Review.AlreadySubmitted` (R6)؛ بعد الانتهاء ← 410 (R7).
10. **S25.10** `rating = 6` ← 400 `failedRules:["rating"]`؛ `website` مليان ← 204 وما تغيّر شي (R5).
11. **S25.11** نشر تقييم بدون موافقة ← 409 `Review.NoConsent`؛ بموافقة ← `approved` وبيظهر بـ `GET /public/reviews` (R10، R13).
12. **S25.12** إخفاء تقييم منشور ← بيختفي من قائمة الموقع (إبطال `reviews-public`) بس بيضل محسوب بـ `IReviewStats` (R10، §2.3).
13. **S25.13** رد `GET /public/reviews` ما فيه هاتف ولا `orderNo` ولا `orderId` (اختبار على المفاتيح) (R13).
14. **S25.14** طلب يدوي لطلب قديم مركّب ← بيعمل صف ورسالة؛ للمرة الرابعة ← 409؛ لطلب بالمرحلة 3 ← 409 (R12).
15. **S25.15** `GET /reviews/summary` ← توزيع النجوم والمتوسط لكل فريق مطابقين للبيانات.
16. **S25.16** 11 إرسال عام بدقيقة من نفس الـ IP ← الحادي عشر 429.
17. **S25.17** المراجعة بدون `If-Match` ← 428؛ بدون `aftersales.edit` ← 403؛ القائمة بدون دخول ← 401.
18. **S25.18** `PUT /settings/reviews` برابط `http://` ← 400 `failedRules:["googleReviewUrl"]`.

## 9. قرارات
**من المالك:** فكرة التقييم بعد التركيب وعرض الآراء بالموقع ورابط تقييم Google بصفحة الشكر (الفكرة 9)؛ القناة الافتراضية يدوية لحد ما تجي مفاتيح API (18).

**قرارات أخدتها (صحّحني):**
1. الطلب بينجهّز عند وصول المرحلة 5 (أي طريق، نفس 19) والرسالة **بعد يوم** افتراضياً، لأن يوم التركيب الزبون مشغول.
2. **تقييم واحد لكل طلب** (مش لكل باب)، لأن التجربة هي الطلب كله.
3. **رابط Google لكل العملاء بعد الإرسال، بغض النظر عن النجوم** — قرار أخدته أنا: سياسة Google بتمنع review gating (إنك تطلب التقييم من الراضيين بس)، شلنا الإعداد `google_review_min_rating`. التنبيه الداخلي للتقييم الضعيف (R9) بيضل لأنه متابعة داخلية مش انتقاء. السؤال المفتوح اللي كان عن حد النجوم انحسم: ما في حد.
4. الإدارة ما بتعدّل كلام الزبون أبداً؛ نشر أو إخفاء بس.
5. **ما في متوسط عام** بالموقع (لأن الإخفاء بيخلّيه مش صادق)؛ ممكن نضيفه لاحقاً إذا قررت يشمل كل التقييمات.
6. الـ migration ما بتبعت للطلبات القديمة تلقائياً.
7. الاسم المعروض افتراضياً الاسم الأول بس.
8. مفتاح الإشعار للتقييم الضعيف ≤ 2 نجوم.

## 10. خارج النطاق
صور مع التقييم (الجزء 15)، الرد العلني على التقييم، تقييم لكل باب أو لكل فني بالاسم (أعضاء الفريق نص حر بـ 08)، جلب تقييمات Google للموقع، schema.org `AggregateRating`، استبيان NPS بأسئلة متعددة، تقييم زيارات الصيانة (ممكن لاحقاً على نفس الجدول).

## 11. الواجهة (rawaq-web) — بعد الباك
- **صفحة عامة `/review/:token`** بقشرة الموقع (بدون tab bar): النجوم، التعليق، الاسم، الموافقة، وصفحة الشكر مع زر Google لكل العملاء (R8)؛ حالات «انتهى الرابط» و«وصلنا تقييمك». `noindex`.
- **الموقع**: مكوّن `site-testimonials` بيقرأ `/public/reviews` وبينحط بالصفحة الرئيسية (قبل قسم الأسئلة) وبصفحة المشاريع؛ إذا ما في تقييمات منشورة القسم ما بيطلع.
- **إدارة `aftersales`** (صفحة 19): تاب **التقييمات**: بطاقات ملخص (المتوسط، العدد، نسبة الرد، توزيع النجوم)، جدول بفلتر الحالة والنجوم والفريق، ونافذة فيها نص الزبون مع «نشر» و«إخفاء» وملاحظة. رابط `?tab=reviews&review={id}` من الإشعار.
- **صفحة الطلب**: سطر «التقييم» (الحالة والنجوم) وزر «إرسال طلب تقييم» للطلبات المركّبة.
- **الإعدادات**: نفس صفحة `setup/aftersales` من 19، قسم «التقييمات» (تفعيل، التأخير، صلاحية الرابط، رابط Google).

## 12. انحرافات أثناء التنفيذ
- **رموز بدون نقطة:** قيد قاعدة البيانات على رمز التنبيه والقالب (`^[a-z][a-z0-9-]{1,40}$`) ما بيقبل النقطة، فالأسماء صارت `reviews-request` (القالب) و`reviews-low` (نوع التنبيه) و`reviews-requests` (المهمة اليومية) بدل `reviews.request` و`reviews.low` و`reviews.requests` بالمواصفة. الموضوع (topic) والصلاحية بدون تغيير: `reviews` بصلاحية `aftersales.view`.
- **`Error.Gone` (410):** ما كان في نوع خطأ يترجم لـ 410، فأضفنا `ErrorType.Gone` و`Error.Gone(...)` وربطناه بـ 410 بـ `ResultExtensions` (إضافة بآخر التعداد). `Review.Expired` بيستعمله.
- **ChangeMap:** بدل ما نحسب «الانتقال من/إلى approved»، كل تغيير بأي تقييم بيلمس tag `reviews-public` (المعتمد على حالة الكيان الحالية ما بيعرف الحالة السابقة، والإخفاء لازم يبطل الكاش). المحصّلة وحدة: الإخفاء بيختفي من قائمة الموقع فوراً.
- **أخطاء وحقول زيادة على المواصفة:** `Review.NoRecipient` (409، طلب يدوي لعميل بدون هاتف صالح؛ ما بينكتب شي)، `Review.NoteTooLong` (400، ملاحظة المراجعة فوق 300)؛ رد الصفحة العامة `GET /public/reviews/{token}` فيه `companyNameEn` كمان، و`rating` و`googleReviewUrl` بس بعد الإرسال (لصفحة الشكر عند إعادة فتح الرابط)؛ رد `IPublicSiteLinks` صار فيه `Review(token)` = `{BaseUrl}/review/{token}`؛ `OrderResponse` فيه `review: { status, rating? }` بآخره (null للطلب بدون تقييم).
- **`noPhone`:** بيعتمد على نفس قاعدة الرسائل (`PhoneNormalizer.ToDigits` null) مش على `CrmRules.IsPhone`، حتى يتطابق مع اللي بيرفضه `ICustomerMessenger`.
- **المهمة اليومية:** حد أقصى 200 تقييم بالتشغيلة (الأقدم أولاً، مثل 19) حتى ما ينفجر العملاء أول تشغيلة؛ الإعداد المطفي بيرجع سطر «طلبات التقييم متوقفة». وبالمراقب مع `delay = 0` الرسالة بتنحط بنفس معاملة تغيير المرحلة.
- **الملخص:** `responseRate` = من التقييمات اللي `requested_at` بتاعها بالفترة، نسبة اللي انقدّمت (بين 0 و1، 3 منازل)، والمتوسط/التوزيع/الفرق على `submitted_at` بالفترة؛ بدون فترة = كل الأوقات؛ الفرق بدون تقييم ما بيظهر.
- **الطلب اليدوي:** `request_count` بيزيد مع كل رسالة والرابط بيتجدّد من يوم الإرسال (`expires_on = اليوم + review_link_valid_days`)، ومفتاح الرسالة `review:{orderId}:{n}` (n = العدد + 1).
- **الواجهة:** تاب «التقييمات» بصفحة `/admin/aftersales` (مو صفحة جديدة)؛ سطر «تقييم العميل» بحوار الطلب (بيقرأ التقييم من `GET /reviews?q={رقم الطلب}`)؛ قسم «التقييمات» بصفحة `setup/aftersales`؛ القشرة العامة بتخفي شريط التبويب السفلي على `/review/*`؛ قسم الآراء بالموقع بيتحمّل من المتصفح فقط (الصفحات الثابتة بتنبني بدونه) ومش بالنسخ التجريبية.
- **بيئة البناء:** الإيقاف `-p:NuGetAudit=false` لتحذير NU1903 (مثل 18 و19)؛ و`ng build` مع `RAWAQ_API_URL=http://localhost:59999` حتى ما يلمس API ثاني.
