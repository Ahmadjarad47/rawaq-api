# RAWAQ Backend: خط إنتاج الأجزاء

> كيف نبني النظام: جزء جزء، وكل جزء يمشي نفس المراحل الثابتة.
> اللي منسلّمه هو روابط API موثّقة؛ الواجهة (`../rawaq-web`، Angular) بتنربط عليها جزء جزء.
> الواجهة مرجع للفهم: `src/app/domain/*` (القواعد)، `src/app/data/mock/*` (البذور)، `src/app/features/*`. فهرس المواصفات والعقود المشتركة: [`modules/README.md`](modules/README.md).

## 1. المراحل الثابتة لكل جزء

```
 0. مواصفة ──✋──► 1. المجال ─► 2. التخزين ─► 3. التطبيق ─► 4. الـ API ─► 5. تسليم ──✋
```

| # | المرحلة | الناتج | معيار الانتهاء |
|---|---|---|---|
| 0 | **تحليل ومواصفة** | `docs/modules/NN-<part>.md`: الجداول، القواعد، الصلاحيات، الروابط مع الطلب والرد، سيناريوهات القبول | ✋ موافقة صاحب المشروع |
| 1 | **المجال** | الكيانات وقواعدها في `Rawaq.Domain` + اختبارات وحدة | الاختبارات ناجحة |
| 2 | **التخزين** | إعداد EF Core للجداول، migration، قيود وفهارس، بيانات أولية (seed) | الـ migration بيطبّق على قاعدة فاضية |
| 3 | **التطبيق** | أوامر واستعلامات (Mediator)، FluentValidation، الصلاحية لكل أمر. **كل عملية بمجلد لحالها** تحت `Commands/` أو `Queries/` (القسم 4) | اختبارات الـ handlers واختبارات البنية ناجحة |
| 4 | **الـ API** | رابط واحد بكل مجلد، أخطاء problem+json بالعربي، ETag/If-Match، ترقيم + اختبارات تكامل على Postgres حقيقي | كل سيناريوهات المواصفة بتنجح |
| 5 | **التسليم** | الروابط ظاهرة في صفحة التوثيق (OpenAPI)، ملف `docs/http/NN-<part>.http` فيه مثال لكل رابط، تحديث التوثيق، commit | ✋ موافقة صاحب المشروع، والروابط جاهزة للتسليم |

### قواعد بتنطبق على كل جزء
- **ما في كود قبل الموافقة على المواصفة.** إذا تغيّر شي مهم خلال المراحل 1–4، منرجع للمواصفة ومنعدّلها قبل ما نكمّل.
- المراحل 1 لـ 4 بتمشي مرة وحدة بدون توقف للمراجعة، بس كل مرحلة لازم توصل لمعيار انتهائها قبل اللي بعدها.
- الجزء ما بيعتبر خلصان إلا إذا `dotnet test` ناجح بالكامل، و`docker compose up` بيشغّل الـ API، والروابط بتشتغل من صفحة التوثيق ومن ملف `.http`.
- ترحيل بيانات localStorage القديمة **مش من شغلنا**. بداله كل جزء إله بيانات أولية للتجربة.

## 2. ترتيب الأجزاء

الترتيب حسب الاعتماديات: كل جزء بيعتمد بس على اللي قبله.

| # | الجزء | المحتوى (سطر واحد) | بيعتمد على |
|---|---|---|---|
| 00 | [**الأساس**](modules/00-foundation.md) | الطبقات، Mediator + معاملات، FusionCache بالـ tags، outbox → Redis Streams → SSE، الترقيم، التدقيق، ETag، تحديد المعدل، الصحة، compose | — |
| 01 | [**الهوية والدخول**](modules/01-identity.md) | المستخدمين، 7 أدوار، 17×6 صلاحية + استثناءات، JWT + refresh دوّار، الجلسات، سجل التدقيق | 00 |
| 02 | [البيانات الأساسية](modules/02-master-data.md) | الـ lookups (9 أنواع بالكود)، مستند الإعدادات (المقاسات، التواصل، أيام العمل)، مشاريع الموقع، الحزمة العامة | 00، 01 |
| 03 | [الكتالوج](modules/03-catalog.md) | المنتجات وألوانها، ملفات التكلفة، قوائم المواد (BOM) ودقائق المراحل، القراءة العامة | 02 |
| 04 | [العملاء (CRM)](modules/04-crm.md) | العملاء ببحث trigram، جهات الاتصال، سجل النشاط اللي بيكتبه الخادم | 02 |
| 05 | [عروض الأسعار](modules/05-quotes.md) | استقبال عام بتسعير من الخادم، الإدارة والحالات، التحويل لطلب (بينبنى بآخر 06) | 02، 03، 04 |
| 06 | [الطلبات](modules/06-orders.md) | مجمّع الطلب (بنود، دفعات)، آلة المراحل، الإلغاء/إعادة الفتح، القوائم والعدّادات، CSV | 03، 04، 05 |
| 07 | [المخزون](modules/07-inventory.md) | الأصناف ودفتر الحركات، سندات الصرف، أوامر الشراء والاقتراحات؛ بيكمّل BOM تبع 03 | 03، 04، 06 |
| 08 | [العمليات](modules/08-operations.md) | المحطات والحمل والطابور، فحوصات الجودة، الفرق والمهام؛ تغيير المرحلة عبر 06 | 02، 03، 04، 06 |
| 09 | [المؤشرات](modules/09-insights.md) | تجميعات SQL للوحة والمحاسبة والجودة والتوصيل، و`eta-snapshot` العامة | 02–08 |
| 10 | [تحليلات الموقع](modules/10-analytics.md) | beacon عام، حالة حيّة بـ Redis، COPY دفعات، أقسام شهرية، بث SSE بنفس العقد | 00، 01 |

جزء الأساس (00) ما إله جداول عمل ولا seed، فمراحله 1–4 بتختصر على اللي بيلزمه.

## 3. وين بتنحط الأشياء

| الشي | المكان |
|---|---|
| مواصفة الجزء | `docs/modules/NN-<part>.md` |
| أمثلة الروابط | `docs/http/NN-<part>.http` |
| الكود | حسب الاتفاقية بالقسم 4 تحت، وبالتفصيل في `README.md` (قسم *Adding a use case*) |
| الجداول | schema لكل مجال (`Schemas.cs`: `identity`، `masterdata`، `catalog`، `crm`، `sales`، `inventory`، `operations`، `analytics`، + `outbox`، `numbering`، `public`) |

## 4. بنية الكود لكل جزء (قاعدة ثابتة)

كل عملية (إنشاء، تعديل، حذف، قراءة…) إلها **مجلد لحالها**، والأوامر مفصولة عن الاستعلامات، و**كل ملف فيه نوع واحد بس**.
وطبقة الـ API ماشية على نفس التقسيم: رابط واحد بكل مجلد. المثال المرجعي هو الأدوار بالجزء 01:

```
Rawaq.Application/Features/Identity/Roles/
├── Commands/
│   ├── CreateRole/          CreateRoleCommand.cs · CreateRoleCommandValidator.cs · CreateRoleCommandHandler.cs
│   ├── UpdateRole/          UpdateRoleCommand.cs · UpdateRoleCommandValidator.cs · UpdateRoleCommandHandler.cs
│   ├── SetRolePermissions/  …
│   └── DeleteRole/          DeleteRoleCommand.cs · DeleteRoleCommandHandler.cs   (بدون validator لأنه ما في حقول)
├── Queries/
│   ├── GetRoles/            GetRolesQuery.cs · GetRolesQueryHandler.cs · RoleListItem.cs
│   └── GetRoleById/         GetRoleByIdQuery.cs · GetRoleByIdQueryHandler.cs
└── Common/                  RoleResponse.cs · RoleMapping.cs · RoleRules.cs   (المشترك بين أكتر من عملية)

Rawaq.Api/Endpoints/Identity/Roles/
├── CreateRole/              CreateRoleEndpoint.cs · CreateRoleRequest.cs
├── GetRoles/                GetRolesEndpoint.cs
└── …
```

- **الأسماء:** المجلد هو اسم العملية (`CreateRole`)، وجوّاه `CreateRoleCommand` و`CreateRoleCommandHandler` و`CreateRoleEndpoint`. الاستعلامات بتبلّش بـ `Get`.
- **الرد** اللي بيستعمله استعلام واحد بيقعد جنبه بمجلده. المشترك بين أكتر من عملية بيروح على `Common/`.
- **الـ endpoint ما فيه منطق:** بيقرأ الطلب، وبيبعت الأمر لـ Mediator، وبيرجّع الرد. المنطق بالـ handler والكيان.
- **مفروضة باختبار:** `tests/Rawaq.ArchitectureTests/FeatureStructureTests.cs` بيفشّل البناء إذا انكسرت أي قاعدة من هدول.
