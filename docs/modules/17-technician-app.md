# الجزء 17: تطبيق الفني (PWA للموبايل) — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **مُسلَّم** (2026-12-14؛ المالك وافق عليه بالخارطة وطلب البناء من الأول للآخر بدون وقفة موافقة، والقرارات بـ §9 قابلة للتصحيح).
> المرجع من الكود (للفهم فقط): `Application/Abstractions/Operations/ITechnicianTeams.cs` (16 §2.5)، `Features/Operations/Jobs/Commands/ChangeJobStatus` (08 R17–R19 + 15 R14)،
> `Features/Aftersales/ServiceTickets/Commands/ChangeServiceTicketStatus` (19 R11/R13)، `Features/Operations/Surveys/*` (21، الإنشاء idempotent بـ `clientId`)، `Features/Files/*` (15، `IAttachments`).
> من الواجهة: `features/admin/delivery/*`، `shared/files/*` (`<app-signature-pad>`)، `features/admin/surveys/survey-editor.page.*`.

## 1. الهدف
فرق التوصيل والتركيب وفنيين الصيانة اليوم بياخدوا شغلهم بورقة أو واتساب، وبيرجعوا يحكوا للمكتب شو صار. هالجزء بيعطيهم **تطبيق موبايل** (PWA بينزّل على الشاشة الرئيسية)، عربي أول، بيشتغل على نت ضعيف أو بدون نت:
- **مهامي**: أجندة اليوم والجاي والأخير، مهام التوصيل والتركيب **وزيارات الصيانة** سوا، لفرق الفني بس.
- **المهمة**: العميل والهاتف (اتصال/واتساب)، العنوان مع رابط الخريطة، أبواب الطلب، الملاحظات، الصور والتوقيع، و**أزرار الحالة** (بالطريق، تم، فشل) بنفس قواعد 08 و15.
- **الزيارة**: نفس الشي لزيارة صيانة (19) مع «تم الإنجاز» وملاحظة الحل.
- **ملاحظة ميدانية** على مهمة أو زيارة.
- **القياس الميداني بدون نت** (21): فتح، تعبئة، حفظ، تقديم؛ بيتزامن لما يرجع النت عن طريق `clientId`.
- **QR بطاقة الشغل** (16) بيفتح `{PublicSite:BaseUrl}/tech/jobs/{jobId}` (إذا مش داخل ← الدخول وبيرجع).
- **أوفلاين**: الأجندة والمهام المفتوحة مخزّنة، والكتابات بطابور (outbox) بيتعاد بالترتيب، و**إعادة الإرسال ما بتكرّر شي** (مفتاح idempotency).

بيعتمد على: 01 (الدخول والصلاحيات)، 06 (الطلب وبنوده)، 08 (المهام وقواعد الحالة)، 15 (`IAttachments`، `IJobCompletionCheck`، روابط `/files`)، 16 (`ITechnicianTeams`، دور `technician`، رابط QR)، 18 (`IDailyTask`)، 19 (الزيارات)، 21 (القياسات).
بيستعمله: ولا جزء.

## 2. الجداول (schema `operations`، migration وحدة `TechnicianApp`)

### 2.1 `operations.field_notes` (جديد) — ملاحظات الفني
| العمود | النوع | قيود |
|---|---|---|
| `id` | uuid PK | v7 |
| `job_id` | uuid NULL | FK `operations.jobs` **ON DELETE CASCADE** |
| `ticket_id` | uuid NULL | FK `aftersales.service_tickets` **ON DELETE CASCADE** |
| `author_id` | uuid NULL | FK `identity.users` ON DELETE SET NULL |
| `author_name` | text NOT NULL | 1..120 (لقطة اسم الكاتب) |
| `text` | text NOT NULL | 1..500 |
| `created_at` | timestamptz NOT NULL | وقت السيرفر |

- CHECK `ck_field_notes_owner`: `num_nonnulls(job_id, ticket_id) = 1` (الملاحظة على مهمة **أو** زيارة).
- فهارس: `(job_id, created_at)` و`(ticket_id, created_at)` جزئيين.

### 2.2 `operations.tech_requests` (جديد) — مفاتيح الإعادة (idempotency)
| العمود | النوع | قيود |
|---|---|---|
| `key` | uuid PK | المفتاح اللي بيبعته الجهاز بـ `Idempotency-Key` |
| `user_id` | uuid NOT NULL | مين بعت |
| `operation` | text NOT NULL | CHECK `IN ('job-status','job-note','visit-done','visit-note','survey-update','survey-submit')` |
| `target_id` | uuid NOT NULL | المهمة/الزيارة/القياس |
| `result_id` | uuid NULL | الملاحظة اللي انعملت (لـ `*-note`) |
| `created_at` | timestamptz NOT NULL | فهرس للتنظيف |

بينكتب **بنفس معاملة** العملية: يا العملية والمفتاح سوا، يا ولا شي.

### 2.3 الكاش والأحداث
- روابط `/tech/*` **ما بتنكاش** بالسيرفر (لكل مستخدم ومتغيّرة)؛ الواجهة بتخزّنها بـ IndexedDB.
- الكتابات بتمرق بهاندلرات 08/19/21 نفسها، فأحداثها (`jobs`، `service-tickets`، `surveys`) والـ ChangeMap تبعها متل ما هنن.
- الملاحظة بتكتب سطر نشاط (`delivery` للمهمة، `service` للزيارة)، فبتطلع بآخر النشاط بالإدارة. ما في topic جديد.

## 3. الصلاحيات
**ما في موديول صلاحيات جديد** (قاعدة الميزانية). كل شي على مفاتيح موجودة، **والنطاق دايماً فرق المتصل** (`ITechnicianTeams`):

| العملية | المفتاح |
|---|---|
| مين أنا، الأجندة، المهمة، قائمة القياسات وتفاصيلها | `delivery.view` |
| حالة المهمة، ملاحظة على مهمة، إنشاء/تعديل/تقديم قياس | `delivery.edit` |
| الزيارة (تفاصيل)، والزيارات بالأجندة | `aftersales.view` (فوق `delivery.view`) |
| إنجاز زيارة، ملاحظة على زيارة | `aftersales.edit` (فوق `delivery.view`) |
| الصور والتوقيع | روابط 15 (`/files`) متل ما هي: صاحب `job` ← `delivery.*`، صاحب `service-ticket` ← `aftersales.*` |

دور `technician` (16) فيه `delivery.view/edit` و`aftersales.view/edit` فبيغطّي كل شي هون (ما تغيّر). السوّاق اللي إله `delivery.*` بس بيشوف مهامه بدون زيارات.

## 4. قواعد العمل
| # | القاعدة | الخطأ |
|---|---|---|
| R1 | **النطاق**: فرق الفني = `ITechnicianTeams.TeamIdsAsync(userId)` (الفرق **الفعّالة** اللي هو عضو فيها). مهمة فريقها مش منهن ← **404** (مش 403)؛ زيارة مش `scheduled`/`done` أو فريقها مش منهن ← 404؛ قياس فريقه مش منهن **وما عمله هو** ← 404 | `Job.NotFound` / `ServiceTicket.NotFound` / `Survey.NotFound` (404) |
| R2 | مستخدم ما إله فرق ← `teams: []` وأجندة فاضية وقياساته هو بس (مش خطأ)؛ الواجهة بتقول «حسابك مش مربوط بفريق» | — |
| R3 | **الأجندة**: من `اليوم − 7` لـ `اليوم + 14` (الكويت). المهام بكل حالاتها، والزيارات `scheduled`/`done` لأصحاب `aftersales.view`. بتنقسم: `today` (اليوم)، `upcoming` (بعده، تصاعدي)، `recent` (قبله، **الأحدث أولاً**). الترتيب: التاريخ، الفترة (`am` قبل `pm`)، رقم الطلب | — |
| R4 | **المهمة**: العميل (الاسم، الهاتف، رابط واتساب)، العنوان ورابط الخريطة، الفريق وأعضاؤه، أبواب الطلب (بترتيب البند: الموديل بالعربي والإنجليزي، اللون، المقاس، الكمية، أكواد الوحدات 19)، ملاحظات المهمة والطلب، عدد الصور، حالة التوقيع (`signatureRequired` من إعدادات 15 حسب النوع، و`signature` الحيّ للزبون)، `allowedStatuses` حسب 08 R17، والملاحظات الميدانية (الأحدث أولاً، حتى 50). **بدون أسعار** | `Job.NotFound` (404) |
| R5 | **حالة المهمة** = `ChangeJobStatus` تبع 08 حرفياً مع `If-Match`: planned⇄on-the-way، done نهائية، failed بس من planned/on-the-way، طلب ملغى ← failed بس، **التوقيع المطلوب بيمنع `done`** (15 R14). الرد = المهمة متل R4 + `ETag` | (08) `Job.InvalidTransition` (409) / `Job.SignatureRequired` (409) / 412 / 428 |
| R6 | **الإعادة (idempotency)**: كل كتابة بـ `/tech/*` بتقبل ترويسة `Idempotency-Key` (uuid، اختيارية). نفس المفتاح من نفس المستخدم لنفس العملية والهدف ← **200** بالحالة الحالية (أو نفس الملاحظة) مع ترويسة `Idempotent-Replay: true` **وما بيصير شي مرة تانية**، حتى لو الـ `If-Match` صار قديم. المفتاح بيتفحص **قبل** `If-Match`. مفتاح مش uuid ← 400؛ مفتاح انستعمل لمستخدم تاني أو عملية/هدف تاني ← 409. العملية الفاشلة ما بتحجز المفتاح | `Tech.KeyInvalid` (400) / `Tech.KeyReused` (409) |
| R7 | **الملاحظة**: النص 1..500 بعد القص؛ الكاتب واسمه من الجلسة؛ بتكتب سطر نشاط | `FieldNote.Invalid` (400) |
| R8 | **الزيارة**: العميل (اسم وهاتف التذكرة)، عنوان الطلب (`site`) ورابط الخريطة، الباب (الكود، الموديل، اللون، المقاس، تاريخ التركيب، نهاية الضمان) إذا التذكرة على باب، الوصف، الضمان، الحالة، ملاحظة الحل، الصور والتوقيع، والملاحظات الميدانية | `ServiceTicket.NotFound` (404) |
| R9 | **إنجاز الزيارة** = `ChangeServiceTicketStatus` تبع 19 لـ `done` مع `If-Match`: ملاحظة الحل 3..500 مطلوبة، و`chargeAmount` اختياري لزيارة مدفوعة (19 R10)؛ الزيارة المنجزة ما بتنعاد | `ServiceTicket.ResolutionRequired` (400) / `ServiceTicket.InvalidTransition` (409) / `ServiceTicket.ChargeInWarranty` (409) |
| R10 | **قياسات الفني**: القائمة = القياسات اللي فريقها من فرقه **أو** هو منشئها، مش ملغاة، ومسودات بأي تاريخ أو تاريخ زيارتها من `اليوم − 60` ولقدّام؛ الأحدث زيارةً أولاً، حتى 100 | — |
| R11 | **إنشاء قياس** = إنشاء 21 (idempotent بـ `clientId`، R4 تبع 21). `teamId` إذا انبعت لازم من فرقه؛ إذا ما انبعت ← أول فريق إله (إذا في)؛ `surveyor` الفاضي ← اسم المستخدم. باقي قواعد 21 (R1–R6) متل ما هي | `Tech.TeamNotYours` (422) |
| R12 | **تعديل وتقديم قياس** = 21 R7 وR8 (`If-Match`) لقياساته بس (R1). الفريق الجديد لازم من فرقه (R11). التحويل والإلغاء والحذف والإرجاع للمسودة **بالإدارة بس** (`quotes.edit`) | `Tech.TeamNotYours` (422) / (21) |
| R13 | **التنظيف**: مهمة يومية `tech-requests-cleanup` بتمسح مفاتيح الإعادة الأقدم من **30 يوم** | — |
| R14 | **رابط QR** `/tech/jobs/{jobId}` بالواجهة: إذا مش داخل ← صفحة الدخول وبعدها بيرجع للمهمة؛ مهمة مش لفرقه ← «المهمة مش ضمن مهامك» (404) | — |

## 5. الروابط
| الرابط | الصلاحية | الطلب | الرد |
|---|---|---|---|
| `GET /api/v1/tech/me` | `delivery.view` | — | `{ id, name, nameEn, email, today, teams:[{id, name, nameEn, kind, members}], can:{ editJobs, viewVisits, editVisits }, signature:{ delivery, installation } }` |
| `GET /api/v1/tech/agenda` | `delivery.view` | — | `{ date, from, to, today:[AgendaItem], upcoming:[AgendaItem], recent:[AgendaItem] }` (R3) |
| `GET /api/v1/tech/jobs/{id}` | `delivery.view` | — | `TechJob` + `ETag` (R1، R4) |
| `POST /api/v1/tech/jobs/{id}/status` | `delivery.edit` + `If-Match` (+ `Idempotency-Key`) | `{ status }` | 200 `TechJob` + `ETag` (R5، R6) |
| `POST /api/v1/tech/jobs/{id}/notes` | `delivery.edit` (+ `Idempotency-Key`) | `{ text }` | 201 `FieldNote` (200 بالإعادة) (R6، R7) |
| `GET /api/v1/tech/visits/{id}` | `delivery.view` + `aftersales.view` | — | `TechVisit` + `ETag` (R1، R8) |
| `POST /api/v1/tech/visits/{id}/done` | `delivery.view` + `aftersales.edit` + `If-Match` (+ `Idempotency-Key`) | `{ resolutionNote, chargeAmount? }` | 200 `TechVisit` + `ETag` (R9) |
| `POST /api/v1/tech/visits/{id}/notes` | `delivery.view` + `aftersales.edit` (+ `Idempotency-Key`) | `{ text }` | 201 `FieldNote` (R7) |
| `GET /api/v1/tech/surveys` | `delivery.view` | — | `{ items: SurveyListItem[] }` (21، R10) |
| `GET /api/v1/tech/surveys/{id}` | `delivery.view` | — | `SurveyResponse` (21) + `ETag` (R1) |
| `POST /api/v1/tech/surveys` | `delivery.edit` | جسم 21 (`clientId` …) | 201 + `Location` + `ETag`؛ 200 لنفس `clientId` (R11) |
| `PUT /api/v1/tech/surveys/{id}` | `delivery.edit` + `If-Match` (+ `Idempotency-Key`) | جسم 21 | 200 + `ETag` (R12) |
| `POST /api/v1/tech/surveys/{id}/submit` | `delivery.edit` + `If-Match` (+ `Idempotency-Key`) | — | 200 + `ETag` (R12) |
| `/api/v1/files*` (15) | متل 15 | `ownerType=job` أو `service-ticket` | متل 15 |

**الأشكال:**
- `AgendaItem` = `{ type: job|visit, id, kind: delivery|installation|service, status, date, window: am|pm, teamId, teamName, teamNameEn, orderId, orderNo, ticketNo?, doorCode?, customerName, phone?, address, doors?, notes?, version }`
  — `status` للمهمة متل 08 (`on-the-way`…) وللزيارة `scheduled`/`done`؛ `notes` للمهمة ملاحظاتها، وللزيارة الوصف.
- `TechJob` = `{ id, orderId, orderNo, kind, status, date, window, address, mapUrl, notes, orderNotes, completedAt, version, team:{id, name, nameEn, members}, customer:{ name, phone, whatsappUrl }, doors:[{ lineNo, product, productEn, color, colorEn, size, qty, unitCodes }], doorCount, photos, signatureRequired, signature:{ name, signedAt }|null, allowedStatuses:[…], fieldNotes:[FieldNote] }`
- `TechVisit` = `{ id, no, status, date, window, address, mapUrl, description, inWarranty, chargeAmount, resolutionNote, doneAt, version, orderId, orderNo, team:{…}, customer:{ name, phone, whatsappUrl }, door:{ code, product, productEn, color, colorEn, size, installedOn, warrantyEndsOn }|null, photos, signature, canComplete, fieldNotes:[FieldNote] }`
- `FieldNote` = `{ id, text, authorName, createdAt, mine }`
- `mapUrl` = `https://www.google.com/maps/search/?api=1&query={العنوان مشفّر}`؛ `whatsappUrl` = `https://wa.me/{965XXXXXXXX}` لما الهاتف 8 أرقام كويتي (أو أرقام دولية ≥ 10)، وإلا `null`.

## 6. الأوفلاين والمزامنة (عقد الواجهة مع السيرفر)
1. **القراءة**: الأجندة وكل مهمة/زيارة/قياس انفتحوا بيتخزّنوا بـ IndexedDB (`rawaq-tech`)؛ بدون نت بينعرضوا من التخزين مع «آخر تحديث». الأجندة بتحمّل مسبقاً تفاصيل مهام **اليوم**.
2. **الكتابة**: كل كتابة (حالة، ملاحظة، إنجاز زيارة، قياس، صورة، توقيع) بتنضاف لطابور (`outbox`) بـ IndexedDB بمفتاح `Idempotency-Key` (uuid) بيتولّد مرة وحدة، والشاشة بتتحدّث فوراً (تفاؤلي) مع شارة «بانتظار المزامنة».
3. **الإعادة**: لما يرجع النت (أو كل 30 ث، أو يدوياً) بيتعاد الطابور **بالترتيب**، واحد ورا واحد؛ خطأ شبكة ← بيوقف ويرجع يحاول بعدين؛ 2xx ← بينشال؛ **412** ← «تعارض»: العنصر بيضل بالطابور معلّم، والواجهة بتعرض «المكتب عدّل هالمهمة» مع «تحديث وإعادة المحاولة» (بياخد `ETag` الجديد) أو «تجاهل»؛ 4xx تاني ← «مرفوض» مع رسالة السيرفر و«تجاهل».
4. **القياس الجديد بدون نت** بيتخزّن بـ `clientId`؛ تعديله قبل المزامنة بيبدّل جسم الإنشاء نفسه بالطابور (ما في `PUT` لقياس لسا ما وصل)؛ الإنشاء idempotent (21 R4).
5. **الصور والتوقيع** بالطابور كـ Blob، وبتنبعت لروابط 15 لما يرجع النت (الصورة بتصغر بالمتصفح قبل).

## 7. البيانات الأولية
- **دايماً:** ولا شي (الجداول فاضية).
- **تطوير:** ولا شي جديد: `bader@rawaq.example` مربوط بفريق التركيب أ من 16.

## 8. سيناريوهات القبول
1. **S17.1** فني مربوط بفريق: `GET /tech/me` ← فرقه الفعّالة بس (فريق معطّل ما بيطلع)، `can` حسب صلاحياته؛ مستخدم بدون ربط ← `teams: []` وأجندة فاضية (R1، R2).
2. **S17.2** الأجندة: مهمة لفريقه اليوم، مهمة بعد 3 أيام، مهمة من يومين، ومهمة لفريق تاني ← بالـ `today` و`upcoming` و`recent` بالترتيب، والفريق التاني مش موجود؛ مهمة بعد 20 يوم مش موجودة (R3).
3. **S17.3** زيارة صيانة مجدولة لفريقه ← بالأجندة `type=visit` لصاحب `aftersales.view`؛ سوّاق بـ `delivery.view` بس ← ما بيشوفها، و`/tech/visits/{id}` ← 403 (R3، §3).
4. **S17.4** `GET /tech/jobs/{id}`: العميل والهاتف ورابط واتساب والخريطة، الأبواب بأسمائها ومقاساتها، `allowedStatuses = [on-the-way, done, failed]`، `ETag`؛ مهمة فريق تاني ← **404** `Job.NotFound` (R1، R4).
5. **S17.5** حالة `on-the-way` بـ `If-Match` ← 200 والـ `ETag` الجديد؛ بدون `If-Match` ← 428؛ `ETag` قديم ← 412؛ مهمة فريق تاني ← 404 (R5).
6. **S17.6** نفس `Idempotency-Key` مرتين (التانية بـ `ETag` قديم) ← التانية 200 مع `Idempotent-Replay: true` والمهمة ما تغيّرت ومفتاح واحد بالجدول؛ نفس المفتاح لمهمة تانية ← 409 `Tech.KeyReused`؛ مفتاح `abc` ← 400 `Tech.KeyInvalid` (R6).
7. **S17.7** إعدادات 15 `requireInstallationSignature = true`: `done` بدون توقيع ← 409 `Job.SignatureRequired`؛ الفني بيوقّع الزبون عبر `POST /files/signatures` (`ownerType=job`) ← 201، والتفاصيل `signature.name`؛ بعدها `done` ← 200 والطلب صار بالمرحلة 5 (R5، §3).
8. **S17.8** الفني بيرفع صورة على مهمته عبر `POST /files` ← 201 و`photos = 1` بالتفاصيل (§3).
9. **S17.9** ملاحظة ← 201 وبتطلع بـ `fieldNotes` (`mine: true`) وسطر نشاط؛ نفس المفتاح ← 200 نفس الملاحظة وما في تانية؛ نص فاضي أو 501 حرف ← 400 `FieldNote.Invalid` (R6، R7).
10. **S17.10** الزيارة: التفاصيل فيها الباب والضمان؛ `done` بدون ملاحظة حل ← 400 `ServiceTicket.ResolutionRequired`؛ بملاحظة ← 200 `status = done`؛ إعادة بنفس المفتاح ← 200 replay (R8، R9).
11. **S17.11** القياسات: الفني بينشئ قياس بدون `teamId` ← فريقه الأول و`surveyor` اسمه؛ نفس `clientId` مرة تانية ← 200 نفس القياس؛ فريق مش إله ← 422 `Tech.TeamNotYours`؛ القائمة فيها قياسه وقياس فريقه وما فيها قياس فريق تاني (R10، R11).
12. **S17.12** تعديل قياسه (`PUT` بـ `If-Match`) ← 200؛ تقديمه ← `submitted`؛ قياس فريق تاني ← 404؛ إعادة التقديم بنفس المفتاح ← 200 replay (R12، R6).
13. **S17.13** بدون دخول ← 401؛ بدون `delivery.view` ← 403؛ بـ `delivery.view` بس: الحالة والملاحظة والقياس ← 403 (§3).
14. **S17.14** المهمة اليومية بتمسح مفتاح عمره 31 يوم وبتخلّي مفتاح عمره يوم (R13).
15. **S17.15** المهمة اللي انحذفت ← ملاحظاتها انحذفت معها (CASCADE) (§2.1).

## 9. قرارات
**من المالك:** تطبيق الفني PWA (الخارطة: 17)؛ مبني فوق عقد 16 (`ITechnicianTeams`)؛ ما في موديول صلاحيات جديد؛ رابط QR `{PublicSite:BaseUrl}/tech/jobs/{jobId}`؛ القياس الميداني لازم يشتغل بدون نت؛ migration وحدة `TechnicianApp`.

**قرارات أخدتها أنا (صحّحني):**
1. **روابط خاصة `/tech/*`** فوق هاندلرات 08/19/21 نفسها (ما في قاعدة مكرّرة)، بنطاق الفرق؛ اللي برّا النطاق **404** حتى ما نكشف وجوده.
2. **القياسات بالتطبيق على `delivery.*` بنطاق فرق الفني** (مش `quotes.*`): دور الفني ما فيه `quotes` (فيه أسعار وعروض)، والقياس شغل ميداني للفريق. التحويل لعرض والإلغاء والحذف بيضلّوا بالإدارة بـ `quotes.edit`.
3. **مفاتيح الإعادة بجدول** (مش Redis) حتى ينكتب المفتاح والعملية **بنفس المعاملة**، وبيتنظّف بعد 30 يوم. والمفتاح بيتفحص قبل `If-Match` لأن الإعادة بعد ضياع الرد بيكون `ETag`ها قديم أكيد.
4. **الملاحظات الميدانية جدول صغير** (مش تعديل `jobs.notes`): ملاحظات المهمة (300 حرف) للمكتب، وملاحظات الفني سجل بأسماء وأوقات؛ وبتطلع بالنشاط للمكتب.
5. **الفني بيكمّل الزيارة بس** (`done`)؛ الجدولة والإغلاق والإلغاء للمكتب.
6. **الصور والتوقيع بروابط 15 متل ما هي** (صلاحية الصاحب `delivery.*`/`aftersales.*` موجودة بدور الفني)، بدون روابط جديدة.
7. **الواجهة بدون Angular Material**: قشرة خفيفة خاصة (`/tech`) بالـ tokens تبع البيت (فحمي/كتّاني، Tajawal/Noto Kufi)، متل الموقع العام، حتى تضل خفيفة على تلفون ونت ضعيف.
8. **Service worker مسجّل من `/tech` بس** (scope `/tech/`) حتى الموقع العام والإدارة ما يتأثّروا.

## 10. خارج النطاق
تتبّع الموقع (GPS) والمسار على الخريطة، إشعارات push، الدردشة مع المكتب، توقيع الفني نفسه، صور القياس وفتحاته من التطبيق (بالإدارة عبر 15)، تحويل القياس لعرض من التطبيق، جدولة/إعادة جدولة من التطبيق،
قائمة تحقق إلكترونية بخانات، تقرير ساعات العمل، idempotency لروابط `/files` (رفع مكرر نادر بيتحذف من المعرض).

## 11. الواجهة (rawaq-web)
- **منطقة `/tech`** بقشرة موبايل خاصة (مش قشرة الإدارة): رأس صغير (الشعار، اسم الفني، مؤشّر النت، عدّاد الطابور)، **شريط تابات سفلي**: «مهامي»، «القياسات»، «حسابي». RTL، فاتح/غامق، عربي/إنجليزي، بدون Material.
- **الدخول**: كل `/tech/**` ورا حارس الدخول؛ مش داخل ← `/admin/login?returnUrl=/tech/...` (أو صفحة الدخول الموجودة) وبيرجع.
- **مهامي**: أقسام اليوم/الجاي/الأخير، بطاقة لكل عنصر (الفترة، النوع بلون، رقم الطلب/التذكرة، العميل، العنوان، عدد الأبواب، الحالة)، سحب للتحديث، و«آخر تحديث» بالأوفلاين.
- **المهمة** `/tech/jobs/:id`: أزرار اتصال وواتساب وخريطة؛ الأبواب؛ الملاحظات؛ **أزرار الحالة** حسب `allowedStatuses` (تأكيد قبل «فشل» و«تم»)، رسالة `Job.SignatureRequired` بتفتح التوقيع؛ **صور** بزر كاميرا (`capture="environment"`، تصغير بالمتصفح) ومعرض مصغّرات؛ **توقيع الزبون** بـ `<app-signature-pad>`؛ ملاحظة جديدة.
- **الزيارة** `/tech/visits/:id`: نفس الشي مع «تم الإنجاز» (ملاحظة الحل).
- **القياسات** `/tech/surveys` و`/tech/surveys/:id` (و`new`): قائمة، ومحرّر موبايل للفتحات (الغرفة، العرض×الارتفاع، الحيط، الاتجاه بأزرار، المنتج واللون من الكتالوج العام المخزّن، الكمية، ملاحظات، نسخ الفتحة)، حفظ وتقديم، شغّال بدون نت.
- **حسابي**: الاسم والفرق، اللغة والثيم، الطابور (العناصر المعلّقة والمتعارضة مع «إعادة» و«تجاهل»)، «مزامنة الآن»، تسجيل الخروج.
- **شريط أوفلاين** فوق، و**شارة الطابور** بالرأس.
- **PWA**: `manifest.webmanifest` (اسم «رواق — الفني»، `start_url: /tech`، `scope: /tech/`، أيقونات، `display: standalone`) و`ngsw-worker.js` (Angular service worker) مسجّل من القشرة بـ scope `/tech/`. كل شي lazy، وحزمة الموقع العام والإدارة ما بتتغيّر.

## 12. انحرافات أثناء التنفيذ
- **ترتيب فحص الترويسات:** الـ `If-Match` **الغايب** بيرجع 428 من طبقة الروابط قبل ما يوصل المفتاح للهاندلر (الواجهة دايماً بتبعته)؛ القاعدة R6 بتغطّي الـ `If-Match` **القديم**: الإعادة بمفتاح معروف بترجع 200 قبل فحص النسخة.
- **فحص النطاق قبل المفتاح:** مهمة انتقلت لفريق تاني بعد ما الفني بعت الطلب ← الإعادة بترجع 404 مش replay (ما عادت مهمته).
- **الإعادة بترجع الحالة الحالية** (مش لقطة الرد الأول): لو المكتب عدّل المهمة بعد الطلب الأول، الإعادة بتعرض آخر نسخة. الملاحظة بترجع نفسها (`result_id`).
- **الأقفال:** المفتاح بيتقفل بـ `pg_advisory_xact_lock('tech-key:{key}')` بنفس المعاملة، فنسختين من نفس الطلب بنفس اللحظة ما بيعدّوا الاتنين.
- **الملاحظات الميدانية ما إلها topic SSE ولا ChangeMap**: بتطلع للمكتب عبر سطر نشاط (`delivery`/`service`) مقصوص 120 حرف، ومربوط بالمهمة (`jobs`) أو التذكرة (`service-tickets`).
- **رابط واتساب:** 8 أرقام ← `wa.me/965…`؛ 10..15 رقم ← متل ما هي (مع شيل `00` بالأول)؛ غير هيك `null`.
- **عنوان الزيارة** = موقع الطلب (`orders.site`) متل تقويم 16؛ هاتف الزيارة = هاتف جهة اتصال التذكرة.
- **الأجندة ما بتنكاش** وبتقرا الصلاحية `aftersales.view` بكل طلب (عبر `IPermissionResolver` المكاش أصلاً).
- **حساب التطوير `bader@rawaq.example`** دوره `installer` (فيه `delivery.view/edit` بس) فبيشوف مهامه بدون زيارات؛ للزيارات لازم حساب دوره `technician` (16). ما غيّرنا البذرة.
- **قياس الفني بفريق مش إله:** التعديل بيقبل الفريق الحالي للقياس حتى لو مش من فرق الفني (قياس عمله هو وبعدين انتقل من الفريق)، والجديد لازم من فرقه.
- **الاختبارات:** الفني بالاختبار مستخدم مجرّد بصلاحيات (`ClientFor`) مربوط بعضو فريق بسطر SQL؛ الأجندة بتتفلتر على المهام اللي عملها الاختبار لأن بذرة التطوير فيها مهام قريبة من اليوم. السيناريوهات الـ 15 كلها بـ `Tech/TechnicianAppTests`.
- **الواجهة:**
  - صفحة دخول خاصة `/tech/login` (بدون Material) بترجع لـ `returnUrl`، فرابط QR `/tech/jobs/{id}` بيرجع للمهمة بعد الدخول؛ وفشل تجديد التوكن (اللي النواة بتحوّله لـ `/admin/login`) بينمسك بالقشرة وبيرجع لـ `/tech/login`.
  - الخروج من التطبيق بيسكّر الجلسة مباشرة وبيمسح الكاش والطابور (بعد تحذير إذا في عناصر ما انبعتت).
  - `@angular/service-worker` انضاف للحزم؛ `ngsw-config.json` بـ `navigationUrls` لـ `/tech/**` بس، والـ worker بيتسجّل من القشرة بـ scope `/tech/`، والـ manifest (`manifest-tech.webmanifest`) بينضاف للصفحة وقت تفتح القشرة (مش بـ `index.html`).
  - تعديل ملفات مشتركة بالإضافة بس: مسار `/tech` بـ `app.routes.ts` (قبل مسار الموقع)، `tech`/`tech/**` كـ Client بـ `app.routes.server.ts`، أيقونتين بآخر `icon.ts` (`map-pin`، `cloud-off`)، و`serviceWorker` بـ `angular.json`.
  - الصور بالطابور بتنبعت لروابط 15 بدون مفتاح إعادة (خارج النطاق): ضياع الرد بعد الرفع ممكن يعمل صورة مكررة نادرة.
  - ما انجرّب على تلفون حقيقي (تثبيت الـ PWA والأوفلاين)؛ الوحدات مفحوصة بـ Vitest والواجهة مبنية.
