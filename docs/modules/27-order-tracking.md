# الجزء 27: صفحة تتبّع الطلب للعميل — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **قيد البناء** (طلب المالك: بناء كامل بدون توقّف للموافقة؛ القرارات بـ §9 قابلة للتصحيح).
> المرجع من الواجهة (للفهم فقط): `features/site/review` (صفحة 25)، `features/site/door` (صفحة 19)، `features/site/shell`، `features/ai/snapshot.adapter.ts` و`domain/planning/eta-engine.ts` (محرك موعد التسليم)،
> `features/admin/orders/order-detail.*`، `features/admin/messages/send-message.ts`.
> المرجع من الباك: `Features/Aftersales/Public/*` (الصفحات العامة برمز)، `Features/Aftersales/Reviews/Common/*` (المراقب والرسائل)، `Features/Sales/Orders/Common/OrderStageService.cs`.

## 1. الهدف
اليوم الزبون ما بيعرف وين صار طلبه إلا إذا اتصل. هالجزء بيعطي كل طلب **رابط تتبّع سري** بيشوف فيه الزبون من موبايله بدون دخول:
- رقم الطلب واسمه الأول بس، و**خط المراحل بالتواريخ**: القياس ← الإنتاج ← الجودة ← جاهز ← التسليم ← التركيب.
- **الموعد المتوقع للتسليم** من محرك ETA الموجود (12)، أو موعد التوصيل المؤكّد إذا انحجز.
- **الموعد الجاي** (توصيل أو تركيب): اليوم والفترة واسم الفريق بس.
- ملخص الأبواب (العدد، الموديلات، الألوان، المقاسات)، **حالة الدفع والمبلغ المتبقي** (قابل للإخفاء)، وتلفون وواتساب الشركة.
- بعد التركيب: روابط صفحات الأبواب (19) لطلب الصيانة، ورابط التقييم (25) إذا لسا ما انعمل.
- **بحث عام** `/track` برقم الطلب + الهاتف للي ما معه الرابط.
- **رسائل للزبون** عبر 18: الرابط عند إنشاء الطلب، وتحديثات لمراحل مختارة (جاهز، انحجز التوصيل/التركيب، تم التركيب)، كل وحدة بتنبعت مرة وحدة وقابلة للإطفاء.

بيعتمد على: 06 (الطلب، `IOrderStageObserver`)، 08 (المهام والفرق)، 09/12 (لقطة ETA والمحرك بالمتصفح)، 18 (`ICustomerMessenger`، `IMessageTemplateSource`)، 19 (وحدات الأبواب و`IPublicSiteLinks`)، 25 (التقييمات)، 04 (هاتف العميل).

## 2. الجداول

### 2.1 `sales.orders` — عمود جديد
| العمود | النوع | قيود |
|---|---|---|
| `tracking_token` | text NULL | 32 hex صغير (UUID v4 بصيغة `N`، نفس صيغة 19 و25)؛ CHECK `tracking_token IS NULL OR tracking_token ~ '^[0-9a-f]{32}$'`؛ UNIQUE جزئي `WHERE tracking_token IS NOT NULL`. **NULL = الرابط موقوف** (سحبه الموظف) |

- بينعمل مع الطلب (`Order.Create`)، فكل طريق بيعمل طلب (الإنشاء، تحويل العرض 05، البذرة) بياخد رمز.
- **الـ migration `OrderTracking`** بتعبّي رمز لكل الطلبات الموجودة (`replace(gen_random_uuid()::text,'-','')`).
- الرمز **مستثنى من سجل التدقيق** (سر)، مثل 19 و25.

### 2.2 `sales.order_stage_events` (جديد) — تاريخ المراحل
| العمود | النوع | قيود |
|---|---|---|
| `id` | uuid PK | v7 |
| `order_id` | uuid NOT NULL | FK `sales.orders` **CASCADE** (التاريخ جزء من الطلب) |
| `from_stage`، `to_stage` | smallint NOT NULL | CHECK `0..5` والاتنين مختلفين |
| `at` | timestamptz NOT NULL | لحظة التغيير |

- فهرس `(order_id, at)`.
- بينكتب صف مع **كل تغيير مرحلة حقيقي** (مراقب `IOrderStageObserver`، أي طريق: يدوي، إنتاج، جودة، مهمة).
- الـ migration: لكل طلب مرحلته > 0 صف واحد `0 → stage` بـ `at = stage_changed_at` (ما في تاريخ أدق للقديم).

### 2.3 `masterdata.settings` — قسم **تتبّع الطلب**
| العمود | النوع | الافتراضي | المعنى |
|---|---|---|---|
| `tracking_msg_created` | boolean | `true` | رسالة الرابط عند إنشاء الطلب |
| `tracking_msg_ready` | boolean | `true` | رسالة «طلبك جاهز» (المرحلة 3) |
| `tracking_msg_scheduled` | boolean | `true` | رسالة حجز موعد التوصيل أو التركيب (وتغييره) |
| `tracking_msg_installed` | boolean | `true` | رسالة «تم التركيب» مع روابط الضمان |
| `tracking_show_balance` | boolean | `true` | الصفحة العامة بتعرض حالة الدفع والمتبقي |

### 2.4 العقود
- **مراقب** `TrackingStageObserver : IOrderStageObserver`: بيكتب صف `order_stage_events`، وبيحط رسالة «جاهز» (وصول 3) و«تم التركيب» (وصول 5).
- **عقد جديد** `IOrderCreatedObserver` (المالك 27، `Abstractions/Sales`): `OnOrderCreatedAsync(Order order, ct)` بنفس معاملة الإنشاء بدون `SaveChanges`؛ بيناديه `CreateOrder` و`ConvertQuote` بعد `db.Orders.Add`. الجزء 27 بيسجّل `TrackingLinkSender` (رسالة الرابط).
- **عقد جديد** `IJobScheduleObserver` (المالك 27، `Abstractions/Operations`): `OnJobScheduledAsync(Job job, ct)` بنفس المعاملة بدون `SaveChanges`؛ بيناديه `CreateJob` و`UpdateJob` قبل الحفظ. الجزء 27 بيسجّل `TrackingJobNotifier` (رسالة الموعد).
- `IPublicSiteLinks.Track(token)` = `{BaseUrl}/track/{token}` (إضافة بآخر الواجهة).

### 2.5 الكاش والأحداث
- الصفحة العامة **ما بتنكاش بالسيرفر** (حالة حيّة)؛ الرد `Cache-Control: private, no-cache` + `ETag` من hash المحتوى و`304` مع `If-None-Match` (المتصفح بيعيد التحقق كل مرة بدون ما ينزّل الجسم إذا ما تغيّر شي)، و`X-Robots-Tag: noindex`.
- تغيير الرمز بيلمس الطلب نفسه (`orders`، `orders:{id}`… عبر الـ ChangeMap الموجود) وبيطلع `orders · updated`.
- `order_stage_events` بدون topic SSE (بيتغيّر مع الطلب دايماً).

## 3. الصلاحيات
**ما في موديول جديد** (ميزانية البتات):
| العملية | المفتاح |
|---|---|
| شوف حالة الرابط ونسخه وفتحه، وسجل رسائل التتبّع للطلب | `orders.view` |
| إرسال الرابط للزبون، إيقاف الرابط، رابط جديد | `orders.edit` |
| إعدادات تتبّع الطلب | `setup.edit` (القراءة مع `GET /settings`) |
| الصفحة العامة والبحث | مجهول (`public-read` / `public-write`) |

## 4. قواعد العمل
| # | القاعدة | الخطأ |
|---|---|---|
| R1 | كل طلب جديد بياخد رمز تتبّع (بأي طريق)؛ الرمز ما بيتغيّر لحاله | — |
| R2 | `GET /public/track/{token}`: رمز مشوّه أو غير موجود أو موقوف ← نفس الرد | `Tracking.NotFound` (404) |
| R3 | الصفحة العامة **ما فيها**: الاسم الكامل، أي هاتف للزبون، العنوان/الموقع، الملاحظات، أسعار البنود، المجموع، الدفعات، رقم الفاتورة، أعضاء الفريق، ملاحظات المهام، أي معرّف داخلي غير `productId` (عام بالكتالوج) | — |
| R4 | **الاسم الأول** = أول كلمة من اسم العميل (≤ 40 حرف) | — |
| R5 | **خط المراحل:** 6 خطوات؛ الخطوة `s ≤ stage` منجزة (والحالية `current`)، والباقي `upcoming`. تاريخ الخطوة 0 = `order_date`؛ تاريخ الخطوة `s > 0` = يوم (الكويت) آخر صف `from < s = to`؛ الخطوة اللي انقطعت بقفزة (`from < s < to`) منجزة **بدون تاريخ**. طلب ملغى ← `state = cancelled` والخط بيضل متل ما هو | — |
| R6 | **الموعد الجاي:** أقرب مهمة توصيل/تركيب حالتها `planned` أو `on-the-way` ← `{kind, date, window, status, teamName, teamNameEn}`؛ مافي ← null. الطلب الملغى ← null | — |
| R7 | **موعد التسليم المتوقع** بيحسبه المتصفح (§6.2) من الرد ولقطة ETA العامة؛ السيرفر بيعطي `promisedOn` (`due_date`) وبيانات الأبواب. بعد التسليم (مرحلة ≥ 4) ما في تقدير، التاريخ الفعلي من الخط | — |
| R8 | **الدفع:** `tracking_show_balance` ← `payment: {state: unpaid\|partial\|paid, remaining}`؛ مطفي ← `payment: null`. ما في مجموع ولا دفعات (§9 قرار 4) | — |
| R9 | **بعد التركيب** (مرحلة 5 ومش ملغى): `doors` = وحدات 19 الفعّالة `{token, code, nameAr, nameEn}` (حد 100، بالترتيب)؛ `reviewToken` = رمز تقييم 25 إذا الحالة `requested` ومش منتهي، وإلا null | — |
| R10 | **البحث العام:** `orderNo` بيتنضّف (مسافات، حروف صغيرة، ينقبل بدون `ORD-`) ولازم يطابق `ORD-YYYY-N{5,}`؛ `phone` ≥ 8 أرقام؛ غير هيك | `Tracking.LookupInvalid` (400، `failedRules`: `orderNo`، `phone`) |
| R11 | تطابق = رقم الطلب نفسه **و** هاتف العميل (`PhoneKey.Candidates`) **و** الرابط مش موقوف ← 200 `{ token }`؛ غير هيك ← نفس الرد. **الرد (نجاح أو فشل) ما بيطلع قبل 600 ms من وصول الطلب** حتى ما يبيّن التوقيت إذا الرقم موجود | `Tracking.NotFound` (404) |
| R12 | البحث: حد `public-write` (10، +10/د لكل IP)، فخ `website` ← 204 بدون أي شي، جسم ≤ 32KB | 429 `RateLimit.Exceeded` |
| R13 | **رسالة الرابط** (`tracking-link`) مع إنشاء الطلب إذا `tracking_msg_created`، مفتاح `track:{orderId}:created`. عميل بدون هاتف صالح أو قالب موقوف ← بيتخطّى بصمت (الطلب بينعمل عادي) | — |
| R14 | **رسالة جاهز** (`tracking-ready`) أول ما يوصل الطلب للمرحلة 3 (من أي طريق) إذا `tracking_msg_ready`؛ مفتاح `track:{orderId}:ready` (رجوع وتقدّم ما بيكرّر) | — |
| R15 | **رسالة الموعد** (`tracking-delivery` / `tracking-installation`) مع إنشاء مهمة أو تعديلها إذا `tracking_msg_scheduled` والمهمة مش منجزة/فاشلة؛ مفتاح `track:{orderId}:{kind}:{date}:{window}`: تغيير اليوم أو الفترة ← رسالة جديدة، تغيير الفريق أو العنوان بس ← لا. المتغيرات `date` (`yyyy-MM-dd` مع اسم اليوم) و`window` و`teamName` بلغة الرسالة | — |
| R16 | **رسالة تم التركيب** (`tracking-installed`) أول وصول للمرحلة 5 إذا `tracking_msg_installed`؛ مفتاح `track:{orderId}:installed`؛ الرابط = رابط التتبّع (فيه روابط الأبواب) | — |
| R17 | كل الرسائل التلقائية **ما بتنبعت** لطلب ملغى أو رابطه موقوف. اللغة = `customer_message_lang` (18)؛ القناة حسب 18 (افتراضياً يدوية `wa.me`) | — |
| R18 | **إرسال يدوي** `POST /orders/{id}/tracking/send`: الطلب مش ملغى والرابط فعّال؛ مفتاح `track:{orderId}:link:{yyyyMMdd}:{أول 8 من الرمز}` (ضغطتين بنفس اليوم = نفس الرسالة، `duplicate: true`) | `Tracking.Disabled` (409) / `Tracking.OrderCancelled` (409) / `Tracking.NoRecipient` (409) / `Tracking.TemplateInactive` (409) |
| R19 | **رابط جديد** (`regenerate`): رمز جديد والقديم بيوقف فوراً؛ **إيقاف** (`revoke`): الرمز NULL. الاتنين بـ `If-Match` الطلب، وبيكتبوا سطر تدقيق بدون الرمز | 428/412 |
| R20 | الطلب المحذوف ← صفوف التاريخ بتنحذف معه (CASCADE)؛ ما في عدّاد استعمال | — |

## 5. الروابط
| الرابط | الصلاحية | الطلب | الرد |
|---|---|---|---|
| `GET /api/v1/public/track/{token}` | مجهول، `public-read` | — | `PublicTrackingResponse` (§5.1)؛ `private, no-cache` + `ETag` + `304` + `noindex` (R2–R9) |
| `POST /api/v1/public/track/lookup` | مجهول، `public-write` + فخ + 32KB | `{ orderNo, phone, website }` | 200 `{ token }` / 404 / 400؛ 204 للفخ (R10–R12) |
| `GET /api/v1/orders/{id}/tracking` | `orders.view` | — | `{ active, url?, messages:[{ id, templateCode, status, channel, queuedAt, sentAt? }] }` (رسائل التتبّع للطلب، الأحدث أولاً) |
| `POST /api/v1/orders/{id}/tracking/regenerate` | `orders.edit` + `If-Match` (الطلب) | — | 200 `{ active:true, url, messages }` + `ETag` الطلب الجديد (R19) |
| `POST /api/v1/orders/{id}/tracking/revoke` | `orders.edit` + `If-Match` (الطلب) | — | 200 `{ active:false, url:null, messages }` + `ETag` (R19) |
| `POST /api/v1/orders/{id}/tracking/send` | `orders.edit` | — | 200 `{ messageId, channel, waLink?, duplicate }` (R18) |
| `PUT /api/v1/settings/tracking` | `setup.edit` + `If-Match` | `{ msgCreated, msgReady, msgScheduled, msgInstalled, showBalance }` | `SettingsResponse` + `tracking:{…}` |
| `GET /api/v1/settings` | داخل | — | يضاف `tracking:{ msgCreated, msgReady, msgScheduled, msgInstalled, showBalance }` |

### 5.1 `PublicTrackingResponse`
```
{ orderNo, firstName, state: active|completed|cancelled, stage, stageKey, orderedOn, promisedOn,
  timeline: [{ stage, key, status: done|current|upcoming, on? }],
  nextVisit?: { kind: delivery|installation, date, window: am|pm, status: planned|on-the-way, teamName, teamNameEn? },
  doorCount, lines: [{ productId, slug?, nameAr, nameEn, type, family, color?, width?, height?, qty }],
  payment?: { state: unpaid|partial|paid, remaining },
  doors: [{ token, code, nameAr, nameEn }], reviewToken?,
  company: { nameAr, nameEn }, contact: { phone, whatsapp }, updatedAt }
```

## 6. التصميم
### 6.1 الرسائل (عربي وإنجليزي، قوالب 18 قابلة للتعديل)
- `tracking-link`: «أهلاً {customerName}، استلمنا طلبك {orderNo} من {companyName}. تابع مراحل طلبك وموعد التسليم من هون: {link}»
- `tracking-ready`: «أهلاً {customerName}، طلبك {orderNo} صار جاهز، ورح نتواصل معك لنحدّد موعد التوصيل. التفاصيل: {link}»
- `tracking-delivery`: «أهلاً {customerName}، موعد توصيل طلبك {orderNo}: {date} {window} مع فريق {teamName}. للمتابعة: {link}»
- `tracking-installation`: «أهلاً {customerName}، موعد تركيب أبواب طلبك {orderNo}: {date} {window} مع فريق {teamName}. للمتابعة: {link}»
- `tracking-installed`: «أهلاً {customerName}، تمّ تركيب أبواب طلبك {orderNo}. الضمان وطلب الصيانة من هون: {link}. شكراً لثقتك بـ {companyName}»

### 6.2 موعد التسليم المتوقع (بالمتصفح، دالة نقية `trackingEta`)
1. مرحلة ≥ 4 أو ملغى ← ما في تقدير.
2. في مهمة توصيل حيّة ← تاريخها (`confirmed`).
3. مرحلة 3 ← اليوم + أيام التوصيل (`planning.deliveryDays`، أو `bigOrderDeliveryDays` للطلب الكبير) أيام عمل.
4. مرحلة 0..2 ← `estimateDelivery` (محرك 12 بلا تعديل) لكل بند بكميته، ومن التفصيل (`breakdown`) بنشيل الخطوات اللي خلصت: مرحلة 1 بتشيل «المواد» و«الدور»؛ مرحلة 2 بتشيل كمان «الإنتاج». التاريخ = اليوم + مجموع الباقي أيام عمل، وأكبر تاريخ بين البنود.
5. المعروض = **الأبعد** بين التقدير و`promisedOn` (ما منوعد بأبكر من اللي اتفقنا عليه)، والعلامة «تقديري».

### 6.3 الصفحة العامة `/track/:token`
بقشرة الموقع، بدون tab bar، موبايل أولاً: رأس فيه «طلب {orderNo}» و«أهلاً {firstName}»، بطاقة كبيرة «الموعد المتوقع» (أو «تم التسليم بتاريخ…»)، خط مراحل عمودي بنقاط (منجز أخضر، الحالي ذهبي نابض بلطف، الجاي رمادي) وتاريخ كل خطوة، بطاقة «الموعد الجاي» (اليوم، الفترة، الفريق)، بطاقة «أبوابك» (العدد وسطر لكل بند: الموديل، اللون، المقاس، الكمية)، بطاقة الدفع (شارة + المتبقي)، بعد التركيب بطاقة «الضمان والصيانة» (رابط لكل باب) و«قيّم تجربتك» إذا في رابط، وأزرار اتصال وواتساب بآخر الصفحة. **تحديث حي:** بيعيد القراءة كل 60 ث والصفحة ظاهرة (ورجوع التاب)، بـ `304` إذا ما تغيّر شي، وبيعلن «تحدّثت حالة طلبك» بـ `aria-live`.

### 6.4 صفحة البحث `/track`
فورم صغير: رقم الطلب (مع مثال `ORD-2026-00042`) والهاتف، زر «تابع»، فخ `website` مخفي؛ الفشل بيقول جملة وحدة («ما لقينا طلب بهالرقم والهاتف») بدون تمييز؛ 429 ← «جرّب بعد دقيقة».

## 7. البيانات الأولية
- دايماً: أعمدة §2.3 بالافتراضيات؛ القوالب الخمسة (§6.1) بجدول قوالب 18 (`owner_part = 27`).
- الـ migration: رمز لكل طلب موجود + صف تاريخ واحد لكل طلب مرحلته > 0 (§2.1، §2.2). **ما بتبعت رسائل** للطلبات القديمة.
- تطوير: ما في بيانات زيادة (طلبات البذرة بتاخد رموزها من `Order.Create`).

## 8. سيناريوهات القبول
1. **S27.1** إنشاء طلب ← إله رمز 32 hex، ورسالة `tracking-link` بالطابور بمفتاح `track:{id}:created` وفيها `/track/{token}`؛ تحويل عرض لطلب ← كمان رمز ورسالة (R1، R13).
2. **S27.2** `tracking_msg_created = false` ← طلب جديد بلا رسالة؛ عميل بلا هاتف صالح ← الطلب 201 وبلا رسالة (R13).
3. **S27.3** `GET /public/track/{token}` ← 200 فيه `orderNo` و`firstName` (الكلمة الأولى بس) و6 خطوات؛ رمز غلط أو مشوّه ← 404 (R2، R4، R5).
4. **S27.4** الرد ما فيه أي مفتاح أو قيمة من: هاتف العميل، اسمه الكامل، الموقع، الملاحظات، `unitPrice`/`total`/`paid`، `customerId` (اختبار على المفاتيح والنص) (R3).
5. **S27.5** نقل يدوي 0 ← 1 ← 3 ← الخطوة 1 بتاريخ، الخطوة 2 منجزة بلا تاريخ، 3 `current` بتاريخ، 4 و5 `upcoming` (R5).
6. **S27.6** وصول 3 ← رسالة `tracking-ready` وحدة؛ رجوع 2 وتقدّم 3 ← ما في تانية (R14).
7. **S27.7** مهمة توصيل جديدة ← `nextVisit` فيه اليوم والفترة واسم الفريق بس، ورسالة `tracking-delivery`؛ تعديل اليوم ← رسالة تانية؛ تعديل العنوان بس ← لا (R6، R15).
8. **S27.8** `tracking_msg_scheduled = false` ← مهمة بلا رسالة؛ طلب ملغى ← `nextVisit = null` و`state = cancelled` (R6، R15، R17).
9. **S27.9** مهمة تركيب `done` ← المرحلة 5، رسالة `tracking-installed` وحدة، و`doors` فيه رموز وحدات 19 بعدد الأبواب (R9، R16).
10. **S27.10** تقييم 25 بحالة `requested` ← `reviewToken` = رمزه؛ بعد الإرسال ← null (R9).
11. **S27.11** `tracking_show_balance = true` ← `payment.remaining` = المتبقي و`state` صح؛ `false` ← `payment = null` (R8).
12. **S27.12** إيقاف الرابط ← الرمز القديم 404، والبحث بنفس الرقم والهاتف ← 404؛ رابط جديد ← القديم 404 والجديد 200، والـ ETag تبع الطلب تغيّر؛ بدون `If-Match` ← 428 (R2، R11، R19).
13. **S27.13** البحث برقم صح وهاتف بأي صيغة (`+965 …`، `00965…`، 8 أرقام) ← 200 `{token}`؛ رقم صح وهاتف غلط ← 404؛ والردّين ما بيطلعوا قبل 600 ms (R11).
14. **S27.14** بحث برقم مشوّه وهاتف 5 أرقام ← 400 `failedRules:["orderNo","phone"]`؛ `website` مليان ← 204 (R10، R12).
15. **S27.15** 11 بحث بدقيقة من نفس الـ IP ← الحادي عشر 429 (R12).
16. **S27.16** `POST /orders/{id}/tracking/send` ← 200 فيه `waLink`؛ مرة تانية نفس اليوم ← `duplicate: true` بنفس `messageId`؛ رابط موقوف ← 409 `Tracking.Disabled`؛ طلب ملغى ← 409 (R18).
17. **S27.17** الصلاحيات: `GET /orders/{id}/tracking` بدون `orders.view` ← 403، `send`/`revoke`/`regenerate` بدون `orders.edit` ← 403؛ بدون دخول ← 401 (§3).
18. **S27.18** `GET /public/track/{token}` مع `If-None-Match` بنفس الـ ETag ← 304؛ بعد تغيير المرحلة ← 200 بـ ETag جديد؛ الترويسات `private, no-cache` و`noindex` (§2.5).
19. **S27.19** `PUT /settings/tracking` ← 200 و`tracking` بالرد؛ بدون `setup.edit` ← 403؛ بدون `If-Match` ← 428.
20. **S27.20** الـ migration: كل طلب إله رمز فريد، وطلب مرحلته 3 إله صف تاريخ `0 → 3` (§7).

## 9. قرارات
**من المالك:** فكرة صفحة التتبّع والبحث برقم الطلب والهاتف والرسائل؛ ما في موديول صلاحيات جديد؛ القناة الافتراضية يدوية `wa.me` (18)؛ الصفحات العامة بحد معدّل وفخ ورموز ما بتنخمّن.

**قرارات أخدتها أنا (صحّحني):**
1. **الرمز عمود على الطلب** (مش جدول منفصل): بينعمل مع `Order.Create` فما بيضيع أي طريق إنشاء، والإيقاف = NULL. تبديله بيغيّر نسخة الطلب (ETag) لأنه تغيير على الطلب.
2. **جدول تاريخ مراحل** (`order_stage_events`) — كان «خارج النطاق» بـ 06 و12 لأن النشاط كان كافي، بس خط المراحل بالتواريخ بدو بيانات منظّمة؛ النشاط نص حر. الطلبات القديمة بتاخد صف واحد بتاريخ آخر تغيير بس.
3. **الموعد المتوقع بالمتصفح** بنفس محرك 12 (قرار 12: «المحرك يبقى في المتصفح؛ الخادم يعطي البيانات فقط»)، بس بنشيل الخطوات اللي خلصت، والمعروض **ما بيكون أبكر من `due_date`** (ما منوعد بأقل من اللي اتفقنا عليه، والزبون بيتفاجأ بالإيجابي مش بالسلبي).
4. **الدفع:** بنعرض حالة الدفع والمبلغ **المتبقي بس** — هو اللي بيحتاجه الزبون ليجهّز الدفعة عند التسليم وبيوفّر اتصالات «قديش باقي»؛ **ما** منعرض المجموع ولا أسعار البنود ولا الدفعات لأن الرابط ممكن ينبعت لحدا تاني (مقاول، جار). المالك بيقدر يطفي العرض كله (`tracking_show_balance`).
5. **الاسم الأول بس** (كلمة وحدة)، وما في أي هاتف للزبون بالصفحة.
6. **البحث** برقم الطلب + هاتف العميل الأساسي (مش جهات الاتصال)؛ الرابط الموقوف ما بينفتح بالبحث كمان (الموظف قرّر يوقفه). وقت رد أدنى 600 ms للنجاح والفشل.
7. **الرسائل الافتراضية شغّالة** (متل 25) لأن القناة يدوية: الرسالة بتنحط بالطابور والموظف بيقرّر يبعتها من الواتساب. موعد التوصيل والتركيب بإعداد واحد.
8. **عقدين جداد بدل تعديل منطق الأجزاء التانية:** `IOrderCreatedObserver` و`IJobScheduleObserver` (نفس فكرة `IOrderStageObserver`)، والسطر الوحيد بالـ handlers هو مناداة المراقبين.
9. **التحديث الحي بالسحب** (كل 60 ث مع `304`) بدل SSE عام: البث الحالي بتذاكر وصلاحيات، وما بدنا قناة مجهولة مفتوحة.
10. **tab bar الموبايل ما فيه محل** (5 أزرار مع الزر الوسطاني)، فرابط «تابع طلبك» بالهيدر والفوتر؛ وصفحة `/track/:token` بدون tab bar متل صفحة التقييم.

## 10. خارج النطاق
إشعارات Push، تتبّع موقع الفريق على الخريطة، تغيير الموعد من الزبون، دفع أونلاين (مستبعد من المالك)، صور الإنتاج (15)، رسائل لكل مرحلة (الإنتاج والجودة)، رابط تتبّع لجهات الاتصال الثانية للعميل، تاريخ مفصّل للطلبات القديمة.

## 11. الواجهة (rawaq-web) — بعد الباك
- **`/track/:token`** و**`/track`** بقشرة الموقع (§6.3، §6.4)، `noindex`، ar/en، فاتح وغامق، بدون Material.
- **الهيدر والفوتر**: رابط «تابع طلبك / Track your order».
- **حوار الطلب** (الإدارة): قسم «تتبّع الطلب»: حالة الرابط، «نسخ الرابط»، «فتح»، «إرسال للزبون» (حوار الإرسال تبع 18 بالرسالة الجاهزة)، «رابط جديد» و«إيقاف الرابط» (بتأكيد)، وقائمة صغيرة برسائل التتبّع اللي انحطّت (القالب والحالة والوقت).
- **الإعدادات**: صفحة `setup/tracking` («تتبّع الطلب»): مفاتيح الرسائل الأربعة وعرض المتبقي.
