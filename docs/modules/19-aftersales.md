# الجزء 19: الضمان والصيانة وستيكر QR على كل باب — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **مُسلَّم** (المواصفة موافق عليها، والتسليم 2026-12-11). قرار المالك: ضمان 12 شهر افتراضياً لكل عائلة حتى توصل الأرقام الحقيقية (قابل للتعديل من الإعدادات ومن كل عائلة).
> المرجع من الواجهة (للفهم فقط): `features/admin/delivery` (المهام والفرق)، `features/admin/orders/order-detail.*`، `features/site/shell`،
> `domain/orders/order.ts` (`STAGES`). المستندات بنفس أسلوب الجزء 13 (`Rawaq.Infrastructure/Documents`).

## 1. الهدف
اليوم آخر شي بيعرفه النظام عن الطلب إنه صار `installed` (المرحلة 5)، وبعدها الباب بيختفي. هالجزء بيعطي كل **باب فعلي** هوية:
- **وحدة باب** (`door_unit`) لكل باب مركّب (بند كميته 4 = 4 وحدات)، إلها كود مقروء ورمز عام سري بينطبع **ستيكر QR** بينلزق بحلق الباب.
- **الضمان**: مدته من عائلة المنتج أو الافتراضي بالإعدادات، وبيبلش من يوم التركيب.
- **صفحة عامة للباب** (بدون دخول): الزبون بيعمل scan، بيشوف الموديل والضمان وموعد الصيانة الجاية، وبيبعت **طلب صيانة**.
- **تذاكر الصيانة**: مفتوحة ← مجدولة (تاريخ + فترة + فريق) ← منجزة / مغلقة / ملغاة، مع علامة "ضمن الضمان" ومبلغ للزيارة المدفوعة (تسجيل فقط).
- **تذكير صيانة دوري** للزبون كل N شهر من التركيب.
- **ورقة ستيكرات PDF** مصمّمة للطباعة.

بيعتمد على: 00 (الترقيم، `IClock`، الـ outbox)، 02 (الإعدادات والـ lookups)، 03 (المنتجات)، 04 (العميل والهاتف)، 06 (`IOrderStageService`)، 08 (الفرق ومهام التركيب)، 13 (أسلوب الـ PDF)، **18** (`INotifier`، `ICustomerMessenger`، `IDailyTask`).
بيستعمله: 24 (أداء الفرق عبر `IServiceTicketStats`)، 25 (التقييمات بنفس الـ schema)، 15 (الصور لاحقاً)، 16 (تقويم الزيارات لاحقاً).

## 2. الجداول — schema جديد `aftersales`

### 2.1 `aftersales.door_units`
| العمود | النوع | قيود |
|---|---|---|
| `id` | uuid PK | v7 |
| `order_id` | uuid NOT NULL | FK `sales.orders` RESTRICT |
| `line_no` | smallint NOT NULL | رقم البند بالطلب (snapshot، **بدون FK على `order_items`** لأن تعديل الطلب بـ 06 بيبدّل البنود) |
| `unit_no` | smallint NOT NULL | 1..qty |
| `code` | text NOT NULL | UNIQUE — `{orderNo}-{line_no}-{unit_no}` مثل `ORD-2026-00042-1-3` |
| `public_token` | text NOT NULL | UNIQUE، 32 حرف hex صغير (UUID v4 بصيغة `N` = 122 بت عشوائي)؛ CHECK `public_token ~ '^[0-9a-f]{32}$'` |
| `product_id` | uuid NOT NULL | FK `catalog.products` RESTRICT |
| `product_name_ar`، `product_name_en` | text NOT NULL | snapshot وقت الإصدار |
| `family` | text NOT NULL | رمز عائلة المنتج (snapshot) |
| `color` | text NULL | رمز اللون |
| `width`، `height` | smallint NULL | سم |
| `installed_on` | date NOT NULL | يوم التركيب بتوقيت الكويت |
| `installed_by_team_id` | uuid NULL | FK `operations.teams` RESTRICT — فريق آخر مهمة تركيب `done` للطلب |
| `warranty_months` | smallint NOT NULL | CHECK `0..120` (snapshot) |
| `warranty_ends_on` | date NOT NULL | `installed_on + warranty_months` شهر (بيتخزّن، بيتحدّث مع أي تعديل) |
| `next_maintenance_on` | date NULL | NULL = التذكير مطفي |
| `maintenance_cycles` | smallint NOT NULL DEFAULT 0 | كم تذكير انبعت |
| `active` | boolean NOT NULL DEFAULT true | `false` = الباب موقوف (أُزيل أو استُبدل، R22) |
| `inactive_reason` | text NULL | ≤ 200، سبب الإيقاف (داخلي، ما بيطلع بالصفحة العامة) |
| `inactive_since` | timestamptz NULL | وقت الإيقاف؛ CHECK: الفعّال بدون سبب ولا وقت، والموقوف بالاتنين |
| `created_*`، `updated_*`، `version` | | كالعادة (`AuditableEntity`) |

- UNIQUE `(order_id, line_no, unit_no)`؛ فهرس `(order_id)`؛ فهرس جزئي `(next_maintenance_on) WHERE active AND next_maintenance_on IS NOT NULL`؛ فهرس `(installed_by_team_id, installed_on)` (لـ 24).

### 2.2 `aftersales.service_tickets`
| العمود | النوع | قيود |
|---|---|---|
| `id` | uuid PK | |
| `no` | text NOT NULL | UNIQUE — `SRV-YYYY-NNNNN` (`numbering.counters` scope `service`، سنوي) |
| `order_id` | uuid NOT NULL | FK `sales.orders` RESTRICT |
| `door_unit_id` | uuid NULL | FK `door_units` RESTRICT (الطلب العام دايماً إله وحدة؛ تذكرة الموظف ممكن تكون على الطلب كله) |
| `source` | text NOT NULL | CHECK `IN ('public','staff')` |
| `contact_name` | text NOT NULL | 2..80 |
| `contact_phone` | text NOT NULL | نفس قواعد الهاتف بـ 04 (`PhoneKey`) |
| `description` | text NOT NULL | 10..1000 |
| `status` | text NOT NULL | CHECK `IN ('open','scheduled','done','closed','cancelled')` |
| `visit_date` | date NULL | |
| `visit_window` | text NULL | CHECK `IN ('am','pm')` |
| `team_id` | uuid NULL | FK `operations.teams` RESTRICT |
| `in_warranty` | boolean NOT NULL | بينحسب وقت الإنشاء (R9)، والموظف بيقدر يصحّحه |
| `charge_amount` | numeric(12,3) NULL | CHECK `>= 0`؛ CHECK `charge_amount IS NULL OR charge_amount = 0 OR NOT in_warranty` |
| `resolution_note` | text NULL | ≤ 500 |
| `staff_note` | text NULL | ≤ 500 (داخلي) |
| `done_at`، `closed_at` | timestamptz NULL | |
| `created_*`، `updated_*`، `version` | | |

- CHECK الجدولة: `status <> 'scheduled' OR (visit_date IS NOT NULL AND visit_window IS NOT NULL AND team_id IS NOT NULL)`.
- فهرس جزئي فريد **تذكرة حيّة وحدة لكل باب**: `UNIQUE (door_unit_id) WHERE status IN ('open','scheduled') AND door_unit_id IS NOT NULL`.
- فهارس: `(status, visit_date)`، `(order_id)`، `(team_id, visit_date)`، `(created_at)`.

### 2.3 تعديلات على أجزاء تانية
| الجدول | التغيير |
|---|---|
| `masterdata.lookups` | `warranty_months smallint NULL`؛ CHECK `kind = 'door-family' OR warranty_months IS NULL`؛ CHECK `0..120` |
| `masterdata.settings` | قسم **ما بعد البيع**: `warranty_default_months smallint NOT NULL DEFAULT 12` (0..120)، `maintenance_interval_months smallint NOT NULL DEFAULT 12` (0..60، 0 = مطفي) |

### 2.4 عقد جديد بالجزء 06: `IOrderStageObserver`
`OrderStageService.MoveAsync` بعد ما المرحلة تتغيّر فعلاً بينادي كل `IOrderStageObserver` مسجّل (تسجيلات متعددة):
`Task OnStageChangedAsync(Order order, StageMove move, CancellationToken)` — **بنفس المعاملة، بدون `SaveChanges`**. هيك أي طريق بيوصّل الطلب للمرحلة 5
(مهمة تركيب `done` بـ 08 R18، أو تغيير المرحلة يدوياً بـ 06) بيمرق من نفس المكان. الجزء 25 بيستعمل نفس العقد.

### 2.5 العقود اللي بيعرضها الجزء
- `IServiceTicketStats.ForTeamsAsync(DateOnly from, DateOnly to, ct)` ← `TeamServiceStats(TeamId, InstalledUnits, Tickets, InWarrantyTickets)`:
  `InstalledUnits` = وحدات `installed_on ∈ [from,to]` لهالفريق؛ `Tickets` = تذاكر `created_at` (يوم الكويت) `∈ [from,to]` على وحدات ركّبها هالفريق، بدون `cancelled`.
- عدّادات استعمال: `IUsageCounter<Order>` ← `door-units`، `service-tickets`؛ `IUsageCounter<Team>` ← `door-units`، `service-tickets`؛ `IUsageCounter<Product>` ← `door-units`.

### 2.6 الكاش والأحداث
- `ChangeMap`: `DoorUnit` ← topic `door-units`، tags `door-units`، `door-units:{id}`، `orders:{orderId}`؛ `ServiceTicket` ← topic `service-tickets`، tags `service-tickets`، `service-tickets:{id}`، `door-units:{unitId}`.
- بث الـ topics: `door-units` و`service-tickets` بصلاحية `aftersales.view`.
- الصفحة العامة **ما بتنكاش** (`Cache-Control: no-store`) لأنها بتعرض حالة التذكرة الحيّة؛ القراءة بالفهرس الفريد على `public_token`.

## 3. الصلاحيات
موديول جديد `aftersales` بآخر `Permissions.Modules` (البتات 102..107). **ملاحظة مهمة:** النظام بيبني 6 مفاتيح لكل موديول تلقائياً (`moduleIndex*6+action`)،
فإضافة الموديول بتاكل 6 بتات حتى لو منستعمل 4. منستعمل بس:

| العملية | المفتاح |
|---|---|
| قراءة الوحدات والتذاكر وتنزيل الستيكرات | `aftersales.view` |
| إنشاء تذكرة من الإدارة | `aftersales.create` |
| تعديل/جدولة/تغيير حالة التذكرة، تصحيح وحدة، تبديل رمز QR، إيقاف باب وإعادة تفعيله | `aftersales.edit` |
| حذف تذكرة | `aftersales.delete` |
| إعدادات الضمان والصيانة، مدة ضمان العائلة | `setup.edit` |
| الصفحة العامة وطلب الصيانة | مجهول (`public-read` / `public-write`) |

`aftersales.approve` و`aftersales.export` بينبنوا تلقائياً بس ما إلهم استعمال بهالجزء.

## 4. قواعد العمل
| # | القاعدة | الخطأ |
|---|---|---|
| R1 | **إصدار الوحدات:** لما الطلب يوصل للمرحلة 5 (عبر `IOrderStageObserver`) بتنعمل وحدة لكل `(line_no, unit_no)` ناقصة، `unit_no = 1..qty`. idempotent: الموجود ما بيتغيّر | — |
| R2 | `installed_on` = `completed_at` (يوم الكويت) لآخر مهمة تركيب `done` للطلب، وإلا `IClock.Today`. `installed_by_team_id` = فريق نفس المهمة أو NULL | — |
| R3 | `warranty_months` = `lookups.warranty_months` لعائلة المنتج إذا موجودة، وإلا `warranty_default_months`. `warranty_ends_on = installed_on + months`. `next_maintenance_on = installed_on + interval` إذا `interval > 0`، وإلا NULL | — |
| R4 | رجوع الطلب من المرحلة 5 أو إلغاؤه **ما بيحذف** الوحدات. طلب ملغى: الصفحة العامة بتشتغل بس طلب الصيانة مرفوض، والتذكير ما بينبعت | `DoorUnit.OrderCancelled` (409) |
| R5 | رمز عام غير موجود ← 404. وحدة `active = false` (R22) ← الصفحة بتشتغل وبتقول إن الباب ما عاد فعّال (`active: false`، `canRequest: false`، بدون موعد صيانة)، وطلب الصيانة العام مرفوض | `DoorUnit.NotFound` (404) / `DoorUnit.Inactive` (409) |
| R6 | الصفحة العامة **ما بتعرض** سعر ولا اسم الزبون ولا هاتفه ولا عنوانه ولا رقم الطلب. بتعرض: الكود، المنتج، اللون، المقاس، تاريخ التركيب، الضمان، الصيانة الجاية، حالة التذكرة الحيّة (رقم + حالة + تاريخ الزيارة)، تلفون وواتساب الشركة | — |
| R7 | طلب صيانة عام: `name` 2..80، `phone` حسب `PhoneKey`، `description` 10..1000؛ فخ `website` مليان ← 204 بدون حفظ | `ServiceTicket.Invalid` (400، `failedRules`) |
| R8 | إذا في تذكرة حيّة (`open`/`scheduled`) للباب: الطلب العام ما بيعمل تذكرة جديدة، بيرجّع 200 `{ ticketNo, existing: true }` وبيضيف الوصف الجديد على `staff_note` (مع التاريخ) | — |
| R9 | `in_warranty` = `today <= warranty_ends_on` وقت الإنشاء؛ تذكرة على الطلب كله (بدون وحدة) = `true` إذا أي وحدة بالطلب لسا بالضمان | — |
| R10 | `charge_amount > 0` بس إذا `in_warranty = false` | `ServiceTicket.ChargeInWarranty` (409) |
| R11 | الانتقالات: `open → scheduled`، `scheduled → scheduled` (إعادة جدولة)، `scheduled → open` (إلغاء الموعد)، `open/scheduled → done/closed/cancelled`. `done`/`closed`/`cancelled` نهائية | `ServiceTicket.InvalidTransition` (409) |
| R12 | الجدولة: `visit_date >= today`، يوم عمل حسب الإعدادات، الفريق فعّال | `ServiceTicket.ScheduleInvalid` (400) / `Team.Inactive` (409) |
| R13 | `done` بيطلب `resolution_note` (3..500)؛ `closed` بيطلب سبب بنفس الحقل | `ServiceTicket.ResolutionRequired` (400) |
| R14 | تذكرة من الإدارة: الطلب موجود ومش ملغى وبالمرحلة 5 أو إلو وحدات؛ إذا في `doorUnitId` لازم تكون تابعة للطلب وفعّالة؛ الاسم والهاتف الافتراضيين من العميل | `ServiceTicket.OrderNotInstalled` (409) / `DoorUnit.NotInOrder` (400) / `DoorUnit.Inactive` (409) |
| R15 | الحذف بس للتذاكر `open` أو `cancelled` اللي ما إلها زيارة | `ServiceTicket.NotDeletable` (409) |
| R16 | تصحيح الوحدة: `installed_on ≤ today`، `warranty_months 0..120`، `next_maintenance_on ≥ installed_on` أو NULL؛ `warranty_ends_on` بيتعاد حسابه | `DoorUnit.Invalid` (400) |
| R17 | **تبديل الرمز:** بيولّد `public_token` جديد، القديم بيوقف فوراً (لستيكر ضايع أو مُساء استعماله)؛ سطر تدقيق | — |
| R18 | **تذكير الصيانة** (`IDailyTask` "aftersales.maintenance"): الوحدات `active` و`next_maintenance_on ≤ today` وطلبها مش ملغى ← **رسالة وحدة لكل طلب** (مش لكل باب) عبر `ICustomerMessenger.Queue("aftersales.maintenance-reminder", phone, lang, {customerName, doorCount, link}, orders:{id}, "maint:{orderId}:{minNextDate}")`، بعدها `next_maintenance_on += interval` و`maintenance_cycles++`. العميل بدون هاتف صالح ← بيتخطّى ويتسجّل | — |
| R19 | طلب صيانة عام جديد ← `INotifier.Notify(aftersales.view, "aftersales.request", {no, code}, "/admin/aftersales?ticket={id}", "srv:{ticketId}")` بنفس المعاملة | — |
| R20 | الستيكرات: `layout` = `a4-24` (افتراضي) أو `label-100x60`؛ أي قيمة تانية | `Document.InvalidLayout` (400) |
| R21 | ستيكرات لطلب ما إلو وحدات | `DoorUnit.NoneForOrder` (409) |
| R22 | **إيقاف باب** (أُزيل أو استُبدل): سبب 3..200 حرف إلزامي؛ ممنوع إذا للباب تذكرة حيّة (`open`/`scheduled`) — أنهيها أو ألغيها أول؛ الباب الموقوف أصلاً ← تعارض. بعد الإيقاف: الصفحة العامة بتقول إنه ما عاد فعّال وما بتقبل طلبات (R5)، تذكرة الإدارة عليه مرفوضة (R14)، والتذكير (R18) والستيكرات (R20) بيتخطّوه. سطر تدقيق `deactivate` | `DoorUnit.ReasonRequired` (400) / `DoorUnit.HasLiveTicket` (409) / `DoorUnit.AlreadyInactive` (409) |
| R23 | **إعادة التفعيل** (انوقف بالغلط): السبب والوقت بينمسحوا والباب بيرجع يقبل طلبات؛ الباب الفعّال أصلاً ← تعارض. سطر تدقيق `reactivate` | `DoorUnit.AlreadyActive` (409) |

## 5. الروابط
| الرابط | الصلاحية | الطلب | الرد |
|---|---|---|---|
| `GET /api/v1/public/doors/{token}` | مجهول، `public-read` | — | `{ code, product:{nameAr,nameEn,family}, color, width, height, installedOn, warranty:{months, endsOn, active, daysLeft}, nextMaintenanceOn, openTicket?:{no, status, visitDate?, visitWindow?}, canRequest, contact:{phone, whatsapp}, active }`؛ `no-store` + `X-Robots-Tag: noindex` |
| `POST /api/v1/public/doors/{token}/service-requests` | مجهول، `public-write` + فخ + 32KB | `{ name, phone, description, website }` | 201 `{ ticketNo, existing:false }` أو 200 `{ ticketNo, existing:true }` (R8)؛ 204 للفخ |
| `GET /api/v1/door-units` | `aftersales.view` | `orderId?`، `q?` (كود/عميل/هاتف)، `warranty=active\|expired?`، `teamId?`، `active=true\|false?` (R22، الافتراضي الكل)، paging | صفحة `{ id, code, orderId, orderNo, customerName, productName, installedOn, warrantyEndsOn, warrantyActive, nextMaintenanceOn, openTickets, active }` |
| `GET /api/v1/door-units/{id}` | `aftersales.view` | — | التفاصيل + `publicUrl` + آخر التذاكر + `ETag` |
| `PUT /api/v1/door-units/{id}` | `aftersales.edit` + `If-Match` | `{ installedOn, warrantyMonths, nextMaintenanceOn? }` | 200 + `ETag` (R16) |
| `POST /api/v1/door-units/{id}/rotate-token` | `aftersales.edit` + `If-Match` | — | 200 `{ publicUrl }` + `ETag` (R17) |
| `POST /api/v1/door-units/{id}/deactivate` | `aftersales.edit` + `If-Match` | `{ reason }` | 200 التفاصيل (`active: false`، `inactiveReason`، `inactiveSince`) + `ETag` (R22) |
| `POST /api/v1/door-units/{id}/reactivate` | `aftersales.edit` + `If-Match` | — | 200 التفاصيل + `ETag` (R23) |
| `GET /api/v1/orders/{id}/door-units/stickers.pdf` | `aftersales.view` | `layout?`، `unitIds?` (طباعة جزء) | `application/pdf`، `stickers-ORD-2026-00042.pdf` (R20، R21) |
| `GET /api/v1/service-tickets` | `aftersales.view` | `status?`، `teamId?`، `from?`، `to?` (تاريخ الزيارة)، `inWarranty?`، `q?`، paging | صفحة `{ id, no, status, orderNo, customerName, doorCode?, contactPhone, visitDate?, visitWindow?, teamName?, inWarranty, createdAt }` |
| `GET /api/v1/service-tickets/{id}` | `aftersales.view` | — | التفاصيل + `ETag` |
| `POST /api/v1/service-tickets` | `aftersales.create` | `{ orderId, doorUnitId?, contactName?, contactPhone?, description }` | 201 + `Location` + `ETag` (R14) |
| `PUT /api/v1/service-tickets/{id}` | `aftersales.edit` + `If-Match` | `{ contactName, contactPhone, description, inWarranty, chargeAmount?, staffNote? }` | 200 (R10؛ ممنوع على الحالات النهائية) |
| `POST /api/v1/service-tickets/{id}/schedule` | `aftersales.edit` + `If-Match` | `{ visitDate, visitWindow, teamId }` | 200 (R11، R12) |
| `POST /api/v1/service-tickets/{id}/status` | `aftersales.edit` + `If-Match` | `{ status: open\|done\|closed\|cancelled, resolutionNote?, chargeAmount? }` | 200 (R11، R13) |
| `DELETE /api/v1/service-tickets/{id}` | `aftersales.delete` + `If-Match` | — | 204 (R15) |
| `PUT /api/v1/settings/aftersales` | `setup.edit` + `If-Match` | `{ warrantyDefaultMonths, maintenanceIntervalMonths }` | `SettingsResponse` + `aftersales:{…}` |
| lookups `door-family` (موجود بـ 02) | `setup.edit` | يضاف `warrantyMonths?` | يضاف `warrantyMonths` |
| `GET /api/v1/orders/{id}` (06) | `orders.view` | — | يضاف `doorUnits: { count, warrantyEndsOn?, openTickets }` (ملخص فقط) |

نشاط (`IActivityLog`) نوع جديد `service`: إنشاء تذكرة، جدولة، إنجاز، إغلاق.

## 6. تصميم ورقة الستيكرات (إلزامي)
نفس هوية الجزء 13 (`DocumentTheme`، الخطوط المضمّنة، الشعار). الستيكر **ثنائي اللغة دايماً** (عربي فوق وإنجليزي تحت) لأن اللي بيعمل scan ممكن يكون الزبون أو عامل عنده.
1. **`a4-24`**: A4 بـ 3×8 ستيكرات 63.5×33.9 مم (مقاس ورق ستيكرات شائع)، هوامش مضبوطة للورق الجاهز، وخطوط قص رمادية رفيعة جداً اختيارية.
2. **`label-100x60`**: صفحة لكل ستيكر 100×60 مم لطابعات الستيكرات الحرارية.
3. **محتوى الستيكر**: QR بجهة (≈ 26 مم، تصحيح أخطاء `M`، **فحمي على أبيض** للقراءة، هامش هادي حوله)، وبالجهة التانية: رمز الشعار + «رواق»، سطر «امسح للضمان والصيانة / Scan for warranty & service»، كود الوحدة بخط أرقام ثابت، اسم المنتج والمقاس بسطر صغير، تلفون الشركة.
4. الـ QR بيحمل `{PublicSite:BaseUrl}/d/{token}` بس، بدون أي بيانات تانية.
5. ترتيب الستيكرات حسب البند والوحدة، وأول ستيكر لكل بند بخط فاصل خفيف.

## 7. البيانات الأولية
- دايماً: إعدادات `warranty_default_months = 12`، `maintenance_interval_months = 12`؛ قوالب الرسائل `aftersales.maintenance-reminder` (عربي وإنجليزي) بجدول قوالب الجزء 18.
- الـ migration: **بتعمل وحدات لكل الطلبات الحالية بالمرحلة 5** (`installed_on` = يوم `stage_changed_at` بتوقيت الكويت، الرمز من `gen_random_uuid()` بدون شَرطات)، حتى ما تضيع الطلبات القديمة.
- تطوير فقط: 6 تذاكر بحالات مختلفة على طلبات الـ seed المركّبة، ووحدة ضمانها خالص ووحدة صيانتها مستحقة اليوم.

## 8. سيناريوهات القبول
1. **S19.1** مهمة تركيب `done` لطلب فيه بندين (كمية 2 و3) ← 5 وحدات، كل وحدة إلها كود ورمز فريد و`installed_by_team_id` = فريق المهمة (R1، R2).
2. **S19.2** نقل الطلب يدوياً للمرحلة 5 بدون مهمة ← وحدات بـ `installed_on = today` وبدون فريق (R2).
3. **S19.3** رجوع للمرحلة 4 وبعدين 5 ← ما في وحدات مكرّرة (R1، R4).
4. **S19.4** عائلة إلها `warrantyMonths = 60` ← ضمان 60 شهر؛ عائلة بدون ← الافتراضي (R3).
5. **S19.5** `GET /public/doors/{token}` ← الرد ما فيه أي من: `price`، اسم الزبون، هاتفه، `orderNo` (اختبار على مفاتيح الـ JSON) (R6).
6. **S19.6** رمز غلط ← 404؛ بعد تبديل الرمز، القديم ← 404 والجديد ← 200 (R5، R17).
7. **S19.7** طلب صيانة عام صالح ← 201 ورقم `SRV-2026-00001`، وفي إشعار للموظفين بصلاحية `aftersales.view` (R19).
8. **S19.8** طلب تاني لنفس الباب والأول مفتوح ← 200 `existing:true` بنفس الرقم، وما في تذكرة جديدة (R8).
9. **S19.9** `website` مليان ← 204 وما في تذكرة (R7).
10. **S19.10** 11 طلب عام بدقيقة من نفس الـ IP ← الحادي عشر 429.
11. **S19.11** وحدة ضمانها خالص ← تذكرة `in_warranty = false`؛ `chargeAmount = 15.000` مقبول؛ على تذكرة ضمن الضمان ← 409 (R9، R10).
12. **S19.12** جدولة بيوم عطلة ← 400؛ بفريق معطّل ← 409؛ صالحة ← `scheduled` (R12).
13. **S19.13** `done` بدون `resolutionNote` ← 400؛ `done → open` ← 409 (R11، R13).
14. **S19.14** طلب صيانة لباب طلبه ملغى ← 409 (R4).
15. **S19.15** المهمة اليومية: طلب فيه 3 وحدات صيانتها مستحقة ← **رسالة وحدة** بالطابور، و`next_maintenance_on` تقدّم 12 شهر؛ تشغيلها مرة تانية نفس اليوم ← ما في رسالة جديدة (R18).
16. **S19.16** `GET /orders/{id}/door-units/stickers.pdf` ← PDF بيبلش بـ `%PDF`، 24 وحدة = صفحة وحدة، 25 = صفحتين؛ `layout=label-100x60` ← صفحة لكل وحدة؛ `layout=x` ← 400 (R20).
17. **S19.17** الـ QR بالـ PDF بيتفكّ (اختبار بمكتبة قراءة QR) لـ `{BaseUrl}/d/{token}` (§6.4).
18. **S19.18** بدون دخول على روابط الإدارة ← 401؛ بدون `aftersales.view` ← 403؛ إنشاء بدون `aftersales.create` ← 403.
19. **S19.19** تعديل تذكرة بدون `If-Match` ← 428؛ بـ ETag قديم ← 412.
20. **S19.20** `IServiceTicketStats` لفترة: فريق ركّب 5 وحدات وعليها تذكرتين (وحدة ملغاة) ← `InstalledUnits=5, Tickets=2`.
21. **S19.21** الـ migration على قاعدة فيها طلبات بالمرحلة 5 ← كل طلب إلو وحدات بعدد أبوابه.
22. **S19.22** حذف فريق إلو وحدات ← 409 `InUse` مع `usage:[{source:"door-units"}]`.
23. **S19.23** إيقاف باب بسبب ← 200 `active:false` والسبب محفوظ وسطر تدقيق `deactivate`؛ الصفحة العامة ← 200 `active:false, canRequest:false` بدون السبب؛ طلب صيانة عام وتذكرة إدارة عليه ← 409 `DoorUnit.Inactive`؛ الباب التاني بنفس الطلب ما بيتأثر (R5، R14، R22).
24. **S19.24** بدون `aftersales.edit` ← 403؛ بدون `If-Match` ← 428؛ سبب فاضي أو أقصر من 3 أو أطول من 200 ← 400 `DoorUnit.ReasonRequired`؛ ETag قديم ← 412؛ إيقاف تاني ← 409 `DoorUnit.AlreadyInactive` (R22).
25. **S19.25** باب إلو تذكرة مفتوحة ← 409 `DoorUnit.HasLiveTicket`؛ بعد إنجاز التذكرة ← الإيقاف بيمرق (R22).
26. **S19.26** إعادة التفعيل ← 200 والسبب انمسح وسطر تدقيق `reactivate`، والصفحة العامة بترجع تقبل طلبات (201)؛ إعادة تفعيل باب فعّال ← 409 `DoorUnit.AlreadyActive` (R23).
27. **S19.27** `GET /door-units?active=false` ← الموقوف بس؛ `active=true` ← الباقي، وكل صف فيه `active` (R22).

## 9. قرارات
**من المالك:** فكرة الضمان والصيانة وستيكر QR (الفكرة 1)؛ كل PDF لازم يكون مصمّم مش خام؛ القناة الافتراضية للرسائل يدوية (رابط واتساب بيبعته الموظف) لحد ما تجي مفاتيح API (الجزء 18).

**قرارات أخدتها (صحّحني):**
1. **الإصدار عند وصول الطلب للمرحلة 5** (أي طريق) مش عند إنجاز مهمة التركيب بس، لأن في طلبات بتنقلب يدوياً للمرحلة 5 بدون مهمة. لهيك عقد `IOrderStageObserver` جديد بالجزء 06.
2. **وحدة لكل باب فعلي** (البند كميته 4 = 4 ستيكرات)، لأن الأعطال بتصير بباب معيّن.
3. **ما في FK على `order_items`** (الـ snapshot برقم البند)، لأن تعديل الطلب بـ 06 بيبدّل البنود وكان FK رح يمنع تعديل طلب مركّب.
4. مدة الضمان **بعائلة المنتج** (عمود جديد بالـ lookups) مع افتراضي 12 شهر. **لازم تأكدلي المدد الحقيقية لكل عائلة.**
5. الرمز العام 32 حرف hex (122 بت عشوائي)، وفي زر تبديل للستيكر الضايع.
6. تذكير الصيانة **رسالة وحدة لكل طلب** مش لكل باب، كل 12 شهر افتراضياً.
7. تذكرة حيّة وحدة لكل باب؛ الطلب المكرّر من الزبون بينضاف عليها.
8. المبلغ المدفوع للزيارة **تسجيل فقط** (بدون فاتورة ولا قيد محاسبي).
9. زيارات الصيانة **منفصلة عن مهام 08** (`jobs` مربوطة بمراحل الطلب)؛ التقويم المشترك بالجزء 16.
10. مكتبة **QRCoder** (MIT) لتوليد الـ QR كـ SVG جوّا QuestPDF.
11. رابط الموقع العام من الإعداد `PublicSite:BaseUrl` (بيئة التشغيل)؛ الجزء 18 و25 بيحتاجوه كمان.
12. الستيكر ثنائي اللغة دايماً، بدون معامل `lang`.

## 10. خارج النطاق
صور العطل من الزبون والفني (الجزء 15)، فاتورة الزيارة المدفوعة وقيدها، عقود صيانة سنوية مدفوعة، قطع الغيار المصروفة بالزيارة من المخزون، تقويم الزيارات مع مهام التوصيل (16)، تطبيق الفني (17)، تصدير Excel للتذاكر، إعادة توليد الوحدات بعد تعديل بنود طلب مركّب، توقيع الزبون على إنجاز الزيارة (15).

## 11. الواجهة (rawaq-web) — بعد الباك
- **صفحة إدارة جديدة `aftersales`** («ما بعد البيع / After-sales») بالقائمة، بصلاحية `aftersales.view`، فيها تابات:
  - **طلبات الصيانة**: فلتر بالحالة (أزرار بعدّادات)، جدول مع شارة «ضمن الضمان / مدفوعة»، ونافذة التذكرة (التفاصيل، جدولة بتاريخ وفترة وفريق، إنجاز/إغلاق بملاحظة، المبلغ). رابط `?ticket={id}` بيفتح النافذة مباشرة (من الإشعار).
  - **الأبواب المركّبة**: بحث بالكود أو العميل أو الهاتف، فلتر الضمان، فلتر «فعّالة / موقوفة»، شارة «موقوف» بالجدول، وتفاصيل الوحدة (تصحيح التواريخ، فتح الصفحة العامة، تبديل الرمز، **إيقاف الباب** بسبب ونافذة تأكيد، و**إعادة التفعيل**).
- **صفحة الطلب**: قسم «الأبواب والضمان» (عدد الوحدات، نهاية الضمان، تذاكر مفتوحة)، زر «طباعة ستيكرات QR» بقائمة صغيرة (ورقة A4 / ستيكر حراري)، وزر «تذكرة صيانة».
- **الإعدادات**: صفحة `setup/aftersales` (مدة الضمان الافتراضية، فترة الصيانة)؛ وحقل «مدة الضمان (شهر)» بصفحة عائلات الأبواب.
- **صفحة عامة `/d/:token`** بقشرة الموقع، بدون tab bar الطلب: بطاقة الباب (الصورة العامة للمنتج من الكتالوج، اللون والمقاس)، شارة الضمان (أخضر «ساري لحد …» مع الأيام الباقية / رمادي «منتهي»)، موعد الصيانة الجاية، حالة التذكرة إذا في، فورم «طلب صيانة» قصير، وأزرار اتصال وواتساب. الباب الموقوف (R22): بطاقة الباب مع رسالة «هذا الباب لم يعد فعّالاً» بدل الضمان والفورم، وأزرار الاتصال بتضل. `noindex`، وبتشتغل منيح على الموبايل (هي غالباً من scan).
- `PERM_MODULES` بالواجهة بينضاف إلها `aftersales` بالآخر (نفس ترتيب الباك).

## 12. انحرافات أثناء التنفيذ
- **رموز بدون نقطة:** قيد قاعدة بيانات الجزء 18 على رمز التنبيه والقالب (`^[a-z][a-z0-9-]{1,40}$`) ما بيقبل النقطة، فالأسماء صارت `aftersales-request` (نوع التنبيه) و`aftersales-maintenance-reminder` (القالب) و`aftersales-maintenance` (المهمة اليومية)، بدل `aftersales.request` و`aftersales.maintenance-reminder` و`aftersales.maintenance` بالمواصفة.
- **تذكير الصيانة (R18):** `next_maintenance_on` بيتقدّم **فترة وحدة على الأقل وبعدها لأول يوم بعد اليوم** (باب متأخر سنتين ما بيتذكّر كل يوم)؛ حد أقصى **200 طلب بالتشغيلة** حتى ما ينفجر العملاء أول يوم بعد الـ migration، والباقي باليوم اللي بعده؛ عميل بدون هاتف صالح (أو القالب موقوف) بيتخطّى وبيبقى الباب مستحقاً وبيتعدّ بسطر التشغيل. رابط الرسالة = الصفحة العامة لأول باب بالطلب. المتغيرات: `customerName, doorCount, link, companyName`.
- **وحدة الـ migration (§7):** بتنعمل وحدات لكل طلب بالمرحلة 5 **بما فيها الملغى** (R4: الوحدات ما بتنحذف)، `id` من `gen_random_uuid()` (v4 مش v7)، وإذا ما في سطر إعدادات بتاخد 12 و12. فريق التركيب من آخر مهمة تركيب `done`.
- **أخطاء وحقول زيادة على المواصفة:** `ServiceTicket.AlreadyOpen` (409، طلب الإدارة على باب إله طلب قائم؛ الطلب العام بيضيف عليه حسب R8)، `ServiceTicket.NotEditable` (409، تعديل طلب منتهٍ)، `ServiceTicket.ChargeInvalid` (400، مبلغ سالب أو أكثر من 3 خانات)، `ServiceTicket.OrderNotFound` (422)؛ رابط `GET /service-tickets/counts` لأزرار الحالات؛ بارامتر `cutLines=true` لورقة الستيكرات (خطوط القص الاختيارية بالتصميم)؛ حقل `product.slug` بالصفحة العامة (لصورة الكتالوج)؛ رد القائمة والتفاصيل فيه `productNameEn` و`customerId`... كلها إضافات فقط.
- **`closed_at` للإلغاء:** الإلغاء بيكتب `closed_at` (ما في عمود `cancelled_at`). الطلب الملغى من `scheduled` بيحتفظ بتاريخ الزيارة فما بيتحذف (R15).
- **ChangeMap:** تذكرة الخدمة بتبطّل كمان `orders:{orderId}` (قسم «الأبواب والضمان» بصفحة الطلب بيعرض عدد التذاكر المفتوحة).
- **رابط الموقع:** تجريد جديد `IPublicSiteLinks` (`Application/Abstractions/PublicSite`) فوق الإعداد `PublicSite:BaseUrl` (الافتراضي `https://rawaqkw.com`)؛ الجزء 25 بيستعمله لروابط التقييمات.
- **الصلاحيات:** `aftersales` آخر موديول (البتات 102..107، المجموع 108 من 128). `PermissionMask`/الأدوار: المالك بياخد الكل تلقائياً (المزامنة بالإقلاع)، `manager` (كل الأعمال) و`viewer` (view) بيجيبوا الموديول تلقائياً لأن قوائمهم مشتقة من `Permissions.Modules`، وبقية الأدوار (sales وinstaller...) بدون تغيير مثل ما بالواجهة، والمالك بيمنحها من شاشة الأدوار. قيود `ck_*_perm` على جداول الصلاحيات والتنبيهات تجدّدت بنفس الـ migration.
- **التدقيق:** `public_token` مستثنى من سجل التدقيق (سر)، وتبديله بيكتب سطر `rotate-token` على الوحدة بدون الرمز.
- **ورقة الستيكرات:** الكود بخط ثابت العرض معمول بخلية بعرض موحّد لكل حرف (من Tajawal المضمّن، بدون خط جديد)؛ الصفحة A4 فيها سطر صغير بالهامش (الطلب والصفحة) بعيد عن الستيكرات؛ ملفات العيّنات `samples/stickers-a4.pdf` و`stickers-label-100x60.pdf`. فك الـ QR (S19.17) باختبار بمكتبة ZXing.Net (اختبارات فقط) على صور QuestPDF المرندرة، بدون قاعدة بيانات.
- **أحرف اللغة:** الصفحة العامة والطلب بيرجّعوا `code` الوحدة وهو بيحمل رقم الطلب كبادئة (`ORD-…-1-1`)؛ ما في حقل `orderNo` مستقل (R6).
- **بيئة البناء:** قاعدة `Backup*/` بـ `.gitignore` كانت بتبلع مجلدات `Features/Ops/Backups` و`Endpoints/Ops/Backups` (الجزء 26) فما انحفظت بأي commit؛ أضفنا استثناءً وحفظناها بـ commit منفصل حتى يبني الـ worktree.
- **خارج النطاق (مثل ما حدّدت §10):** المهمة اليومية وقوالبها تُدار من شاشات الجزء 18.
- **إيقاف الباب وإعادة تفعيله (إضافة بعد التسليم، 2026-12-13):** كان `active` عمود بدون أي طريق لتغييره، فانضافت R22 وR23 ورابطين `POST /door-units/{id}/deactivate` و`/reactivate` (`aftersales.edit` + `If-Match`)، وعمودين `inactive_reason` و`inactive_since` بـ migration صغيرة (`DoorUnitDeactivation`) مع CHECK بيربطهم بـ `active`، وفلتر `active` بالقائمة، وحقل `active` بالصفحة العامة. **R5 تغيّرت:** الباب الموقوف ما عاد 404 — صفحته بتشتغل وبتقول إنه ما عاد فعّال (بدون موعد صيانة وبدون السبب)، وطلب الصيانة عليه 409 `DoorUnit.Inactive` (كمان تذكرة الإدارة على الباب). **قرارات أخدتها:** السبب إلزامي (3..200) لأنه الأثر الوحيد ليش الباب اختفى؛ الإيقاف ممنوع مع تذكرة حيّة (`DoorUnit.HasLiveTicket`) حتى ما تضل زيارة معلّقة على باب مش موجود؛ الإيقاف بياخد نفس قفل «تذكرة حيّة وحدة لكل باب» والطلب العام بيعيد فحص `active` بعد القفل؛ ملخّص الأبواب بصفحة الطلب و`IServiceTicketStats` (24) بيعدّوا كل الوحدات لأن التركيب صار فعلاً. سيناريوهات S19.23..S19.27.
