# الجزء 02: البيانات الأساسية — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **مُعتمدة مسبقاً (2026-12-06)**.
> المرجع (للفهم): `rawaq-web/src/app/domain/lookups/lookup.ts`، `domain/site/site-content.ts`، `domain/quotes/pricing.ts` (المقاسات والإكسسوارات)،
> `domain/production/production.ts` (`ProductionSettings`)، `domain/quality/quality.ts` (`ALL_ITEMS`)، `features/admin/setup/*`.
> الاختبارات: `tests/Rawaq.Domain.UnitTests/MasterData`، `tests/Rawaq.IntegrationTests/MasterData`. الأمثلة: `docs/http/02-master-data.http`.

## 1. الهدف
القوائم الصغيرة اللي بيختار منها كل النظام (9 أنواع)، مستند الإعدادات الوحيد (المقاسات، المقاسات الجاهزة، التواصل، **أيام وساعات العمل للإنتاج**)،
ومشاريع الموقع العام. مع حزمة عامة مجهولة `GET /public/master-data` مكاشة وبـ ETag، بيقراها الموقع (SSG والمتصفح) ولوحة الإدارة عند الإقلاع.
**بيعتمد عليه:** 03 (نوع/عائلة/لون المنتج)، 04 (نوع العميل)، 05 (المقاسات والإكسسوارات بالتسعير)، 06 (لون البند)، 07 (فئة المخزون)، 08 (بنود الفحص، أيام العمل)، 09 (ETA).

## 2. الجداول (schema `masterdata`)
### `lookups` (جدول واحد لكل الأنواع)
| العمود | النوع | ملاحظات |
|---|---|---|
| `id` | uuid PK | |
| `kind` | text | CHECK (`door-type`,`door-family`,`door-color`,`accessory`,`customer-type`,`stock-category`,`defect-category`,`check-item`,`sector`) |
| `code` | text | `^[A-Za-z0-9][A-Za-z0-9_-]*$`، 1–40، **ثابت بعد الإنشاء** |
| `name_ar` / `name_en` | text | ar إلزامي 1–80؛ en ≤ 80 (فاضي = ar بالعرض) |
| `active` | bool | |
| `sort_order` | int | ≥ 0 |
| `material` | text NULL | `door-type`: CHECK (`PVC`,`WPVC`) |
| `shape` | text NULL | `door-family`: CHECK الأشكال الثمانية (`plain`,`engraved`,`modern`,`decorative`,`concealed`,`sliding`,`luxury`,`glass`) |
| `hex` | char(7) NULL | `door-color`: `^#[0-9A-Fa-f]{6}$` |
| `price` | numeric(12,3) NULL | `accessory`: ≥ 0 |
| `acc_kind` | text NULL | `accessory`: CHECK (`handle`,`lock`,`hinges`,`frame`,`glass`,`other`) |
| `glass_only`، `default_on` | bool NULL | `accessory` |
| `category` + `category_kind` | text NULL + text DEFAULT `'defect-category'` CHECK (= `'defect-category'`) | `check-item` → **FK (`category_kind`,`category`) → `lookups(kind, code)` RESTRICT** |
| `door_types` | text[] NULL | `check-item`: أكواد `door-type` (فاضي = كل الأبواب)؛ بيتفحص بالـ handler |
| `icon`، `desc_ar`، `desc_en` | text NULL | `sector` (icon ≤ 30، الوصف ≤ 300) |
| الأختام + xmin | | |

**قيود لكل نوع (CHECK):** `kind<>'door-type' OR material IS NOT NULL`؛ `kind<>'door-family' OR shape IS NOT NULL`؛ `kind<>'door-color' OR hex IS NOT NULL`؛
`kind<>'accessory' OR (price IS NOT NULL AND acc_kind IS NOT NULL)`؛ `kind<>'check-item' OR category IS NOT NULL`. الـ handler بيصفّر حقول الأنواع التانية.

**ليش أعمدة typed مش jsonb:** الحقول قليلة (12) ومعروفة؛ بدنا CHECK على كل وحدة، `numeric` للسعر، وFK مركّب لـ `category`؛ وكل الأجزاء بتقراها بأعمدة.
jsonb كان رح يخسّرنا القيود والـ FK بدون ما يوفّر شي. الكلفة أعمدة NULL كتير، ومقبولة بجدول ~50 صف.

**نمط "عمود النوع المثبّت" (لكل الأجزاء):** أي جدول بيأشّر على lookup بيحمل عمود `<x>_kind text NOT NULL DEFAULT '<kind>' CHECK (<x>_kind = '<kind>')`
مع FK مركّب (`<x>_kind`,`<x>`) → `masterdata.lookups(kind, code)` **ON DELETE RESTRICT / ON UPDATE NO ACTION**. بالـ EF هو shadow property.

### `settings` (صف واحد)
| العمود | النوع | القيود |
|---|---|---|
| `id` | smallint PK | CHECK (`id = 1`) |
| `min_w`،`max_w`،`min_h`،`max_h` | int (سم) | > 0، `min_w < max_w`، `min_h < max_h` (`validateSizes`) |
| `presets` | jsonb | مصفوفة `[{w,h}]` (0–20)، كل وحدة ضمن الحدود؛ قيمة صغيرة بتنقرا كاملة، ما بنستعلم جوّاها |
| `contact_phone` | text | 5–30 |
| `contact_whatsapp` | text | أرقام بس `^\d{8,15}$` |
| `contact_email` | text | `EMAIL_RE` |
| `working_days` | smallint[] | قيم 0–6 (0 = الأحد، مثل `getDay()` بالواجهة)، 1–7 عناصر بدون تكرار |
| `hours_per_day` | numeric(4,1) | 1–24 |
| الأختام + xmin | | |

### `site_projects`
`id`، `sector` (+ `sector_kind` مثبّت `sector`، FK)، `name_ar`، `name_en`، `city_ar`، `city_en`، `doors` int > 0، `year` smallint 2000–2100،
`family` (+ `family_kind` مثبّت، FK)، `color` (+ `color_kind` مثبّت، FK)، `active` bool، `sort_order` int + الأختام + xmin. الأسماء 1–120.

### الفهارس
| الفهرس | السبب |
|---|---|
| `lookups`: **فريد (`kind`,`code`)** | R2، وهو هدف كل الـ FK المركّبة؛ بيخدم كمان القراءة حسب النوع |
| `lookups`: `(category_kind, category) WHERE kind='check-item'` | فحص RESTRICT عند حذف فئة عيب + عدّ استعمالها |
| `site_projects`: `(sector_kind, sector)`، `(family_kind, family)`، `(color_kind, color)` | فحص RESTRICT وعدّاد الاستعمال من غير مسح الجدول |
| `settings`: PK فقط | صف واحد |
لا فهرس ترتيب منفصل: `lookups` ~50 صف، الترتيب بالذاكرة بعد قراءة حسب `kind`.

## 3. الصلاحيات
- القراءة: `GET /public/master-data` مجهول؛ `GET /lookups`، `/settings`، `/site-projects` لأي مستخدم مسجّل (كل الشاشات بتحتاجها).
- الكتابة: `setup.create` (إضافة)، `setup.edit` (تعديل/تفعيل/تعطيل/الإعدادات)، `setup.delete` (حذف). `setup.view` لعدّاد الاستعمال.

## 4. قواعد العمل
| # | القاعدة | الخطأ |
|---|---|---|
| R1 | `name_ar` إلزامي؛ `code` بالصيغة | `Lookup.NameRequired` / `Lookup.CodeInvalid` 400 |
| R2 | (`kind`,`code`) فريد | `Lookup.CodeTaken` 409 |
| R3 | `code` و`kind` ما بيتغيّروا بالتعديل | `Lookup.CodeImmutable` 422 |
| R4 | حقول النوع: `hex` للون، `price ≥ 0` و`accKind` للإكسسوار، `category` لبند الفحص، `material` للنوع، `shape` للعائلة | `Lookup.<Field>Invalid` 400 |
| R5 | `category` لبند الفحص لازم يكون كود `defect-category` موجود؛ كل `doorTypes[]` أكواد `door-type` موجودة | `Lookup.UnknownReference` 422 |
| R6 | **الحذف محمي بالاستعمال**: إذا مستعمل (عدّادات `IUsageCounter<LookupRef>`) → رفض مع العدد حسب المصدر واقتراح التعطيل؛ غير مستعمل → حذف فعلي | `Lookup.InUse` 409 (+ `usage[{source,n}]`) |
| R7 | ما بينعطّل/بينحذف **آخر عنصر فعّال** من `door-type` أو `door-family` أو `door-color` (المكوّن الثلاثي بيوقف) | `Lookup.LastActive` 422 |
| R8 | `code` لو ما انبعت بيتولّد من `en` ثم `ar` (`makeCode`: latin صغير وشرطات، 24 حرف، لاحقة `-2`… عند التعارض) | — |
| R9 | المقاسات: موجبة، الأدنى < الأعلى، وكل مقاس جاهز ضمن الحدود (`validateSizes`: `range`/`order`/`preset`) | `Settings.SizesInvalid` 400 (+ `failedRules`) |
| R10 | أيام العمل 0–6 بدون تكرار، يوم واحد على الأقل؛ الساعات 1–24 | `Settings.ProductionInvalid` 400 |
| R11 | مشروع الموقع: القطاع والعائلة واللون أكواد موجودة؛ عند الإنشاء لازم تكون فعّالة | `SiteProject.UnknownReference` 422 |
| R12 | حذف مشروع موقع فعلي (ما حدا بيأشّر عليه) | — |

**عدّادات الاستعمال (`IUsageCounter<LookupRef>`، `LookupRef = (kind, code)`؛ نفس آلية 00 الوحيدة للحذف المحمي):** هالجزء بيسجّل: `check-item`→`defect-category`، `site_projects`→`sector`/`door-family`/`door-color`.
الأجزاء اللاحقة بتضيف عدّاداتها: 03 منتجات (`door-type`،`door-family`، ألوان المنتج)، 04 عملاء (`customer-type`)، 06 بنود الطلبات (`door-color`)،
07 مواد (`stock-category`)، 08 نتائج الفحص (`check-item`). إكسسوارات العروض (05) بتنحفظ **لقطة** (الكود + السعر وقت العرض) بدون FK، فما بتمنع الحذف.
كل عدّاد استعلام `GROUP BY` واحد على عمود مفهرس.

## 5. الروابط (`/api/v1`)
| الرابط | الصلاحية | الطلب | الرد / ملاحظات |
|---|---|---|---|
| `GET /public/master-data` | مجهول، `public-read` | — | الحزمة (تحت)؛ ETag من hash المحتوى، 304؛ `Cache-Control: public, max-age=60, stale-while-revalidate=600` |
| `GET /lookups` | مسجّل | `kind?`، `active?` | `LookupItem[] {id,kind,code,nameAr,nameEn,active,order,…attrs,version}` مرتّبة (`order` ثم `code`) |
| `GET /lookups/{id}` | مسجّل | — | + ETag |
| `GET /lookups/usage` | `setup.view` | `kind` (إلزامي) | `{ [code]: [{source:'products'\|'orders'\|…, n}] }` (غير مكاش) |
| `POST /lookups` | `setup.create` | `{kind, code?, nameAr, nameEn?, active, order, …attrs}` | 201؛ R1/R2/R4/R5/R8 |
| `PUT /lookups/{id}` | `setup.edit` | نفس الحقول (`code`/`kind` لازم يطابقوا) | If-Match؛ R1/R3/R4/R5/R7 |
| `DELETE /lookups/{id}` | `setup.delete` | — | If-Match؛ R6/R7 |
| `PUT /lookups/reorder` | `setup.edit` | `{kind, ids[]}` | 204؛ بيعيد `sort_order` بالترتيب (ما بدو If-Match: ترتيب بس) |
| `GET /settings` | مسجّل | — | `{sizes{minW,maxW,minH,maxH}, presets[{w,h}], contact{phone,whatsapp,email}, production{workingDays[],hoursPerDay}, version}` + ETag |
| `PUT /settings/sizes` | `setup.edit` | `{sizes, presets}` | If-Match (نسخة المستند)؛ R9 |
| `PUT /settings/contact` | `setup.edit` | `{phone, whatsapp, email}` | If-Match |
| `PUT /settings/production` | `setup.edit` | `{workingDays, hoursPerDay}` | If-Match؛ R10 |
| `GET /site-projects` | مسجّل | `active?` | `SiteProject[]` مع `version` |
| `POST /site-projects` | `setup.create` | `{sector,nameAr,nameEn,cityAr,cityEn,doors,year,family,color,active,order}` | 201؛ R11 |
| `PUT /site-projects/{id}` | `setup.edit` | نفسها | If-Match؛ R11 |
| `DELETE /site-projects/{id}` | `setup.delete` | — | If-Match؛ R12 |

**شكل الحزمة العامة** (بدون `version`، والـ lookups بالكود بدون uuid؛ الحقول camelCase، **ومفاتيح الأنواع kebab-case مثل قيم `kind`**):
`{ lookups: { "door-type":[…], "door-family":[…], "door-color":[…], accessory:[…], "customer-type":[…], "stock-category":[…], "defect-category":[…], "check-item":[…], sector:[…] },
settings: { sizes, presets, contact, production }, projects: [ {id, sector, ar, en, cityAr, cityEn, doors, year, family, color} ] }`.
- عناصر الـ lookups بشكل الواجهة: `{code, ar, en, active, order, material?, shape?, hex?, price?, accKind?, glassOnly?, defaultOn?, category?, types?, icon?, descAr?, descEn?}`.
- **كل** عناصر الـ lookups (الفعّالة وغيرها، لأن السجلات القديمة بتحتاج تسمياتها)، مرتّبة؛ المشاريع **الفعّالة بس**.
- مفاتيح الأنواع بالحزمة **kebab-case** (نفس قيم `kind` بالـ API والقاعدة)؛ الواجهة بتحوّلها لـ `LookupKind` (`doorType`…) بنفس الخريطة الوحيدة اللي بتستعملها لـ `kind`.

## 6. الكاش والأحداث
| الأمر | tags تُبطَل | SSE topic / action |
|---|---|---|
| إنشاء/تعديل/حذف/ترتيب lookup | `lookups`، `lookups:{id}`، **`master-data`** | `lookups` / created\|updated\|deleted |
| تعديل المقاسات أو التواصل أو أيام/ساعات العمل | `settings`، `master-data`، **`eta`** (الـ ChangeMap على نوع الكيان `Settings`، فكل تعديل بيبطّل `eta`؛ رخيص ونادر) | `settings` / updated |
| إنشاء/تعديل/حذف مشروع موقع | `site-projects`، `site-projects:{id}`، `master-data` | `site-projects` / … |
- المكاش: الحزمة العامة (مفتاح `rawaq:v1:masterdata:bundle`، tag `master-data`، ساعة؛ القيمة = بايتات JSON + الـ ETag، فالـ 304 ما بيلمس Postgres)،
  `GET /lookups?kind=` (tag `lookups`)، `GET /settings` (tag `settings`)، `GET /site-projects` (tag `site-projects`).
- الأجزاء 05 (التسعير) و08/09 (أيام العمل) بيقروا الإعدادات والإكسسوارات عبر `IMasterDataReader` المكاش (tag `master-data`)، مش من الجداول مباشرة.
- البث: الـ topics الثلاثة لأي مستخدم مسجّل. الواجهة: `lookups`/`settings`/`site-projects` → `refresh()` للـ facade المعني ثم `publish()`.

## 7. البيانات الأولية
**دايماً (idempotent: بيضيف الناقص حسب (`kind`,`code`)، ما بيكتب فوق تعديلات المالك):**
- `door-type` 2 (`PVC`→PVC، `WPVC` بالاسم "WPC"→WPVC)؛ `door-family` 8 (الأشكال نفسها، `FAMILY_LABELS`)؛ `door-color` 6 (`DEFAULT_DOOR_COLORS` مع hex)؛
  `accessory` 5 (`DEFAULT_ACCESSORIES`: السعر، النوع، `glassOnly`، `defaultOn`)؛ `customer-type` 4؛ `stock-category` 6؛ `defect-category` 5؛
  `check-item` 10 (`ALL_ITEMS` بالأكواد والتسميات والفئة و`types`)؛ `sector` 4 (`SECTOR_SEED` مع الأيقونة والوصف). المجموع 50، `sort_order` حسب ترتيب الواجهة.
- `settings`: `sizes {60,120,180,260}`، المقاسات الجاهزة الخمسة، التواصل الافتراضي (`DEFAULT_CONTACT`)، `workingDays [0,1,2,3,4]`، `hoursPerDay 8`.
- `site_projects`: المشاريع الستة `DEFAULT_PROJECTS` (فعّالة) إذا الجدول فاضي.

**تطوير فقط:** ما في زيادة.

## 8. سيناريوهات القبول
1. **S02.1** بعد الـ seed: `GET /public/master-data` بدون توكن ← 200 فيه 9 أنواع بمجموع 50 عنصر، 6 مشاريع، والإعدادات؛ و`ETag`.
2. **S02.2** تكرار الطلب مع `If-None-Match` ← 304؛ (اختبار تكامل) بدون أي استعلام SQL.
3. **S02.3** تعديل لون `walnut` (hex جديد) ← الحزمة التالية فيها الـ hex الجديد وETag مختلف، على نفس النسخة وعلى نسخة تانية (backplane).
4. **S02.4** مشترك SSE مسجّل (حتى `viewer`) بيستلم `change` topic `lookups` بعد التعديل.
5. **S02.5** إضافة `door-color` بـ `hex` غلط ← 400؛ بكود موجود لنفس النوع ← 409 `Lookup.CodeTaken`؛ نفس الكود لنوع تاني ← 201.
6. **S02.6** إضافة بدون `code` بالاسم الإنجليزي "Dark Oak" ← الكود `dark-oak`؛ مرة تانية ← `dark-oak-2`.
7. **S02.7** تعديل يغيّر `code` ← 422 `Lookup.CodeImmutable`.
8. **S02.8** حذف `defect-category` `surface` (عليها بنود فحص) ← 409 `Lookup.InUse` مع `[{source:'check-items', n:3}]`؛ تعطيلها ← بينجح، وبتضل بالحزمة `active:false`.
9. **S02.9** حذف `sector` غير مستعمل ← 204 وبيختفي من الحزمة.
10. **S02.10** تعطيل `door-type` `PVC` ثم `WPVC` ← التاني 422 `Lookup.LastActive`.
11. **S02.11** بند فحص بـ `category` مش موجودة أو `types:['XYZ']` ← 422.
12. **S02.12** `PUT /settings/sizes` بـ `minW ≥ maxW` ← 400 `failedRules:['order']`؛ مقاس جاهز برّا الحدود ← `['preset']`.
13. **S02.13** `PUT /settings/production` بـ `workingDays [0,1,1]` ← 400؛ قيمة صحيحة ← tag `eta` انبطل (التحقق عبر قراءة مكاشة بالـ tag).
14. **S02.14** تعديلين متزامنين على الإعدادات (المقاسات والتواصل) بنفس الـ ETag ← التاني 412.
15. **S02.15** مشروع موقع بلون معطّل عند الإنشاء ← 422؛ تعطيل مشروع ← بيختفي من الحزمة وبيضل بـ `GET /site-projects`.
16. **S02.16** `viewer` بيحاول `POST /lookups` ← 403؛ `GET /lookups` ← 200.
17. **S02.17** `PUT /lookups/reorder` ← ترتيب الحزمة بيتغيّر.
18. **S02.18** سباق: حذف لون بينما طلب تاني بيضيف مشروع بنفس اللون ← واحد بينجح، التاني 409 (`Lookup.InUse` أو `Conflict.Reference`)، وما في مشروع بلون محذوف.

## 9. قرارات
**من صاحب المشروع:** 9 أنواع، الإشارة بالكود عبر FK مركّب، الحذف المحمي → تعطيل، الإعدادات مستند واحد فيه أيام العمل، حزمة عامة مكاشة بـ ETag.

**قرارات أخدتها (صحّحني):**
- **أعمدة typed + CHECK لكل نوع** بدل jsonb (السبب بالقسم 2). **`presets` jsonb** لأنها قيمة صغيرة بتنقرا كاملة.
- **قيم `kind` بالـ API والقاعدة kebab-case** (`door-type`…) حسب قاعدة الـ enums؛ الواجهة بتحوّل بخريطة وحدة (`doorType`⇄`door-type`). **حتى مفاتيح الأنواع بالحزمة العامة kebab-case** (قرار الفريق: kebab بكل مكان بالـ API/القاعدة، والتحويل بالواجهة بس).
- **`material` بيضل `PVC`/`WPVC`** (مش kebab) لأنها قيم بيعرفها محرّك الـ 3D وبنود الفحص بالواجهة حرفياً.
- **المعرّف uuid** بدل `${kind}:${code}`؛ الكود هو المفتاح التجاري. الواجهة بتستعمل `id` للتعديل و`code` لكل شي تاني.
- **R7 (آخر عنصر فعّال)** إضافة مني حتى ما ينكسر المكوّن والكتالوج.
- **روابط إعدادات منفصلة لكل صفحة** بنفس `version` المستند: أبسط للواجهة، والتعارض نادر (مالك واحد عادة).
- **الحزمة العامة فيها كل الأنواع** (حتى فئات المخزون وبنود الفحص): ما فيها شي حساس، وبتوفّر طلب تاني للوحة الإدارة.

## 10. خارج النطاق
ترجمات لغات تالتة، رفع صور للمشاريع (الموقع بيرسم الباب من العائلة واللون)، سجل تاريخ الإعدادات (التدقيق `data` بيكفي)، قوائم إضافية غير التسعة.

**انحرافات/تفاصيل أثناء التنفيذ (المسلَّم، 2026-12-07):**
- **كلاس الإعدادات `AppSettings`** (مش `Settings`) لأن اسم مجلد الـ Application `Settings` بيتعارض مع الكلاس. وهو يرث `AuditableEntity` بمعرّف ثابت `00000000-0000-7000-8000-000000000001` (عمود `id` uuid مع CHECK على القيمة) بدل `smallint id = 1`، حتى يمشي ETag/التدقيق/الـ ChangeMap على نفس الأساس. الـ ChangeMap على النوع `AppSettings` (topic `settings`، tags `master-data` و`eta`).
- **عقد `IUsageCounter<TTarget>`**: `Source` و`CountAsync(TTarget target, ct)`، والمعطى هو الشي المحذوف نفسه (`LookupRef` للقوائم، الكيان للمنتج وغيره). عدّادات القوائم بتنفّذ `ILookupUsageCounter : IUsageCounter<LookupRef>` (بتزيد `CountByCodeAsync(kind)` استعلام `GROUP BY` واحد لشاشة الاستعمال)، وبتتسجّل بـ `AddLookupUsageCounter<T>()` (بتسجّلها تحت الواجهتين). حذف عنصر = مجموع كل `IUsageCounter<LookupRef>` المسجّلة. المسجّل هون: `CheckItemUsageCounter` (مصدر `check-items`) و`SiteProjectUsageCounter` (مصدر `site-projects`).
- **`GET /lookups/usage`** بيرجّع كل رموز النوع (القائمة فاضية لغير المستعمل)، مش المستعمل بس.
- **حقل بند الفحص بالـ API `types`** (مش `doorTypes`)، مثل الواجهة والحزمة العامة؛ العمود `door_types`.
- **كل التحقق بالدومين** (`Lookup.Validate`، `AppSettings.Failed*Rules`، `SiteProject.Validate`) فالأكواد خاصة (`Lookup.HexInvalid`…) بدل `Validation` العام. أكواد زيادة: `Lookup.KindInvalid`، `Lookup.NameInvalid` (الاسم الإنجليزي > 80)، `Lookup.OrderInvalid`، `Lookup.ReorderInvalid` (400)، `Settings.ContactInvalid` (400، `failedRules`: `phone`/`whatsapp`/`email`)، و`SiteProject.NameRequired`/`CityRequired`/`DoorsInvalid`/`YearInvalid`/`OrderInvalid` (400). قاعدة `failedRules` للمقاسات زادت `count` (أكتر من 20 مقاس جاهز).
- **R11:** `SiteProject.UnknownReference` (غير موجود) و`SiteProject.InactiveReference` (معطّل) كلاهما 422. عند التعديل بس القيمة **المتغيّرة** لازم تكون فعّالة (مشروع قائم بيحتفظ بلون انعطّل بعدين).
- **`PUT /lookups/reorder`:** المعرّفات المذكورة بتاخد 1..n بترتيبها، واللي ما انذكر بيلحق بعدها بترتيبه الحالي؛ معرّف مجهول أو من نوع تاني ← 400 `Lookup.ReorderInvalid`. الأحداث: حدث `updated` لكل عنصر تغيّر ترتيبه.
- **R7 (آخر عنصر فعّال)** بقفل استشاري لكل نوع (`lookups:last-active:{kind}`) والعدّ بعد القفل، فطلبين متوازيين يعطّلوا لونين مختلفين ما بينجحوا الاتنين. بينطبق على التعطيل بالتعديل وعلى الحذف.
- **الحزمة العامة:** تُخزَّن كـ DTO (مفتاح `rawaq:v1:masterdata:bundle`، ساعة، tag `master-data`) والـ ETag بيتحسب من محتواها بـ`ToPublicCachedResult` (تسلسل وهاش صغير بالذاكرة)؛ الـ 304 ما بيلمس Postgres (مختبر بعدّاد SQL). `hex` بيتخزّن كما انبعت (بدون تحويل أحرف). مفاتيح الأنواع بترتيب `LookupKinds.All` حتى لو النوع فاضي.
- **`IMasterDataReader`** (`GetBundleAsync`، `GetSettingsAsync`، `GetLookupsAsync(kind)`) فوق نفس الاستعلام المكاش (نفس الـ entry ونفس الـ tag).
- **الـ seed:** بيحفظ الـ lookups على مرحلتين (الباقي ثم بنود الفحص) لأن FK بند الفحص → فئة العيب على نفس الجدول؛ يشتغل مع `Database:MigrateOnStartup` بعد seed الهوية، وبقفل استشاري `masterdata:seed`.
- **أعمدة `*_kind` المثبّتة** shadow properties بـ `HasPinnedLookup` (`Persistence/Configurations/PinnedLookupExtensions.cs`) وCHECK لكل واحد؛ الجداول اللاحقة تستعملها (03 للمنتجات). لعمود `category_kind` بجدول lookups نفس النمط (FK ذاتي جزئي: بيتخطّى لما `category` NULL).
- **الاختبارات:** `ApiFactory.ResetMasterDataAsync()` (يفرّغ `masterdata.*` بـ CASCADE ويعيد البذر)، و`SqlCounter` (يعدّ أوامر SQL).
