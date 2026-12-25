# الجزء 01: المستخدمين والدخول والصلاحيات — المواصفة

> المرحلة 0 من [خط الإنتاج](../MODULE-PIPELINE.md). الحالة: **مُسلَّمة (2026-12-07)**، مُعتمدة مسبقاً (2026-12-06).
> المرجع (للفهم): `rawaq-web/src/app/domain/users/user.ts`، `core/auth/{auth.service,auth.guard,users.stores}.ts`،
> `features/admin/users/{users.facade,users.i18n,user-form,user-detail,audit-tab}.ts`، `data/mock/users.seed.ts`.
> الاختبارات: `tests/Rawaq.Domain.UnitTests/Identity`، `tests/Rawaq.IntegrationTests/Identity`. الأمثلة: `docs/http/01-identity.http`.

## 1. الهدف
دخول حقيقي (JWT + refresh cookie دوّار)، المستخدمين والأدوار، 102 صلاحية مع استثناءات لكل مستخدم، جلسات قابلة للإلغاء، وسجل تدقيق يكتبه الخادم.
**كل جزء بعده** بيعتمد على `IUserContext` (مين) و`.RequireAuthorization("<module>.<action>")` (شو مسموحله). الواجهة بتبطّل الدخول التلقائي كـ `u-owner`.

## 2. الجداول (schema `identity`)
| الجدول | الأعمدة | القيود |
|---|---|---|
| `roles` | `id` uuid، `code` text، `name` (ar)، `name_en`، `description`، `color` char(7)، `is_system` bool + الأختام + xmin | `code` فريد `^[a-z0-9][a-z0-9-]{1,39}$`، ثابت بعد الإنشاء؛ `lower(name)` فريد، 1–60؛ `color ~ '^#[0-9A-Fa-f]{6}$'`؛ **دور نظام واحد** (فريد جزئي `WHERE is_system`) |
| `role_permissions` | `role_id` FK (CASCADE)، `perm` text | PK (`role_id`,`perm`)؛ CHECK `perm ~ '^(dashboard\|quotes\|…\|setup)\.(view\|create\|edit\|delete\|approve\|export)$'` (الـ 17×6 بالضبط) |
| `users` | `id`، `email`، `name`، `name_en`، `phone`، `phone_digits` (generated: أرقام بس)، `avatar_color` char(7)، `role_id` FK RESTRICT، `status`، `status_reason`، `department`، `job_title`، `notes`، `mfa_enabled`، `mfa_required`، `mfa_secret` (مشفّر AES-256-GCM)، `mfa_pending_secret`، `mfa_last_step`، `mfa_recovery_hashes` (SHA-256)، `failed_logins` smallint، `must_change_password`، `password_hash`، `password_changed_at`، `security_stamp`، `last_login_at`، `deleted_at` + الأختام + xmin | `status` CHECK (`active`,`invited`,`suspended`,`locked`)؛ `lower(email)` فريد `WHERE deleted_at IS NULL`؛ `failed_logins BETWEEN 0 AND 5`؛ الاسم 1–100؛ `password_hash`/`security_stamp` مستثناة من التدقيق |
| `user_permission_overrides` | `user_id` FK (CASCADE)، `perm` text، `allow` bool | PK (`user_id`,`perm`)؛ نفس CHECK الصلاحية |
| `sessions` | `id` uuid، `user_id` FK، `device`، `browser`، `user_agent`، `ip` inet، `location` NULL، `started_at`، `last_seen_at`، `expires_at`، `revoked_at`، `revoked_by`، `revoke_reason` | `revoke_reason` CHECK (`logout`,`admin`,`password-change`,`password-reset`,`user-suspended`,`user-deleted`,`reuse-detected`,`mfa-change`) |
| `refresh_tokens` | `id`، `session_id` FK (CASCADE)، `token_hash` bytea (SHA-256)، `created_at`، `expires_at`، `used_at` | `token_hash` فريد |
| `public.audit_log` | معرّف بالجزء 00 | هالجزء بيكتب فئة `security` |

- **تعديل جدول ابن بيلمس الأب**: تغيير `role_permissions` بيحدّث `roles.updated_at`، وتغيير `user_permission_overrides` بيحدّث `users.updated_at`، فالـ ETag بيتغيّر والتدقيق بيسجّل.
- **الحذف = أرشفة**: `deleted_at` + إلغاء الجلسات. المستخدم المؤرشف ما بيظهر بالقوائم وما بيقدر يدخل، والبريد بيرجع متاح.
- كلمة السر: `PasswordHasher<User>` (PBKDF2-HMAC-SHA512، 100k تكرار، من `Microsoft.Extensions.Identity.Core` بدون جداول Identity).

### الفهارس
| الفهرس | السبب |
|---|---|
| `users`: فريد `lower(email) WHERE deleted_at IS NULL` | الدخول بالبريد + R3 |
| `users`: `(role_id, status) WHERE deleted_at IS NULL` | عدد أعضاء الدور، حذف الدور، فحص "آخر مالك نشط" |
| `roles`: فريد `code`؛ فريد `lower(name)`؛ فريد جزئي `(is_system) WHERE is_system` | R6، دور نظام واحد |
| `sessions`: `(user_id, last_seen_at DESC) WHERE revoked_at IS NULL` | جلسات المستخدم النشطة + "إلغاء الكل" |
| `sessions`: `(expires_at)` | التنظيف الليلي |
| `refresh_tokens`: فريد `token_hash`؛ `(session_id)`؛ `(expires_at)` | التدوير، الإلغاء حسب الجلسة، التنظيف |
| بحث المستخدمين (`q`) بدون فهرس | الجدول صغير (عشرات)؛ scan أرخص من trigram |

## 3. الصلاحيات
- **102 مفتاح** = `PERM_MODULES` (17: `dashboard`…`setup`) × `PERM_ACTIONS` (6: `view`,`create`,`edit`,`delete`,`approve`,`export`)، ثوابت بالكود (`Permissions.cs`).
- **الصلاحيات الفعّالة** = (صلاحيات الدور ∪ استثناءات `allow`) ∖ استثناءات `deny`. دور النظام (`owner`) = **كل الـ 102 دايماً**، حتى لو انضافت وحدة.
- التمثيل: **`UInt128` bitmask**، رقم البت من `FrozenDictionary<string,int>` (`moduleIndex*6 + actionIndex`)، فالفحص O(1).
- الكاش (`AccessService` منقول من erp101): مفتاح `rawaq:v1:perm:g{gen}:{userId}` → `{mask, status, mustChangePassword, deleted}`، 10 د.
  `gen` بيتقرا من `rawaq:v1:perm:gen` (Redis `INCR`، مكاش L1 ومبطّل بالـ backplane).
  - تغيير صلاحيات **دور** أو حذفه/إعادة توزيع أعضائه → `INCR gen` (بيبطّل كل المستخدمين مرة وحدة).
  - تغيير **مستخدم** (دوره، استثناءاته، حالته، أرشفته، `mustChangePassword`) → حذف مفتاحه فقط.
- **مش جوّا الـ JWT**؛ كل طلب بيفحص الكاش، فالإيقاف أو سحب الصلاحية بيسري فوراً. موقوف/مقفول/مؤرشف → 401.
- من بيقدر شو: `users.view` القوائم والسجل والجلسات؛ `users.create` إنشاء؛ `users.edit` تعديل/إيقاف/تفعيل/فك قفل/كلمة سر/MFA/جلسات؛
  `users.delete` أرشفة؛ **`users.approve` إدارة الأدوار والاستثناءات**؛ `users.export` CSV. كل مستخدم بيقرا ملفه وجلساته (`/auth/me`، `/auth/sessions`) بدون صلاحية.

## 4. قواعد العمل
| # | القاعدة | الخطأ |
|---|---|---|
| R1 | دخول: بريد مش موجود أو مؤرشف أو كلمة سر غلط → رسالة وحدة | `Auth.InvalidCredentials` 401 |
| R2 | كلمة سر غلط بتزيد `failed_logins`؛ عند **5** → `status=locked`، `status_reason='too-many-failures'`، ورد `Auth.AccountLocked` | 403 |
| R3 | البريد صالح (`EMAIL_RE`) وفريد بين غير المؤرشفين | `User.EmailInvalid` 400 / `User.EmailTaken` 409 |
| R4 | حساب `suspended` أو `locked` ما بيدخل (بيتفحص قبل كلمة السر، مع hash وهمي لتوحيد الزمن) | `Auth.AccountSuspended` / `Auth.AccountLocked` 403 |
| R5 | أول دخول ناجح لـ `invited` → `active`؛ النجاح بيصفّر `failed_logins` وبيضبط `last_login_at` | — |
| R6 | اسم الدور فريد؛ `code` ما بيتغيّر | `Role.NameTaken` 409 |
| R7 | دور النظام ما بينحذف، وصلاحياته ثابتة (الاسم والوصف واللون بيتعدّلوا) | `Role.SystemRoleLocked` 422 |
| R8 | حذف دور عليه أعضاء بدو `reassignTo` لدور تاني موجود؛ بيتنقلوا بنفس المعاملة | `Role.ReassignRequired` 422 |
| R9 | **لازم يضل مالك نشط واحد على الأقل**: ممنوع إيقاف/أرشفة/تخفيض دور آخر مالك نشط (مع `IDbLocks("identity:owners")`) | `User.LastActiveOwner` 422 |
| R10 | ما بتقدر توقف أو تأرشف حسابك أو تغيّر دورك إنت | `User.CannotTargetSelf` 422 |
| R11 | **ما حدا بيعطي صلاحية مش معه**: دور جديد/معدّل، إسناد دور، استثناء `allow`، كلها لازم تكون ضمن صلاحيات المنفّذ (المالك مستثنى) | `Identity.BeyondOwnPermissions` 403 |
| R12 | ما في استثناءات على مستخدم دوره النظام (حتى ما ينقفل مالك عن شي) | `User.OwnerOverridesNotAllowed` 422 |
| R13 | سياسة كلمة السر (`validatePassword`): ≥ 8، حرف كبير، صغير، رقم، رمز؛ الرد فيه `failedRules: ["length","upper",…]` | `User.WeakPassword` 400 |
| R14 | تغيير كلمة السر: الحالية صحيحة، والجديدة غير الحالية؛ بيصفّر `must_change_password` وبيلغي **باقي** الجلسات | `User.WrongPassword` 400 / `User.PasswordReused` 400 |
| R15 | إعادة تعيين من المدير: كلمة مؤقتة (`generateTempPassword`، 12 حرف) **بترجع مرة وحدة**، `must_change_password=true`، `failed_logins=0`، `locked`→`active`، تدوير `security_stamp`، إلغاء كل جلسات الهدف | — |
| R16 | طول ما `must_change_password=true`، كل الروابط بترفض إلا `/auth/me|change-password|logout|refresh|sessions` | `Auth.PasswordChangeRequired` 403 |
| R17 | فك القفل بس لحساب `locked` → `active`، `failed_logins=0` | `User.NotLocked` 422 |
| R18 | التفعيل من `suspended`/`locked`/`invited` → `active`، `failed_logins=0`، `status_reason=NULL` | `User.AlreadyActive` 422 |
| R19 | الإيقاف بدو سبب (1–200)، بيلغي كل جلسات المستخدم + `session-revoked` | — |
| R20 | ما بتقدر تلغي **جلستك الحالية** من إدارة الجلسات (استعمل الخروج) | `Session.CannotRevokeCurrent` 422 |
| R21 | refresh token مستعمل: ضمن 10 ث من أول استعمال = سباق تبويبات (بيتدوّر عادي)؛ بعدها = سرقة → إلغاء الجلسة `reuse-detected` + تدقيق | `Auth.RefreshInvalid` 401 |
| R22 | الاستثناء بيتخزّن بس إذا خالف الدور (`inherit` بيمسح الصف) | — |
| R23 | تحقق بخطوتين فعلي (TOTP، RFC 6238: 6 أرقام / 30 ثانية / ±1 خطوة). كلمة سر صحيحة بلا رمز = 401 `Auth.MfaRequired` (مش محاولة فاشلة)؛ رمز غلط أو مستعمل = `Auth.MfaInvalid` وبينحسب بعدّاد القفل. إجباري لدور النظام و`manager` وكل من معه `users.edit` ومن طلبه له المدير (`mfa_required`)؛ لحد ما يربط: 403 `Auth.MfaSetupRequired`. 10 رموز احتياطية، كل واحد مرة | `Auth.Mfa*` |

## 5. الدخول والجلسات
- `POST /auth/login` → `{accessToken, expiresIn: 900, user: Me}` + cookie `rawaq_rt` (`HttpOnly; Secure; SameSite=Strict; Path=/api/v1/auth; Max-Age=7d`).
  بينشئ `session` (الجهاز والمتصفح من User-Agent، الـ IP، `location` فاضي لأنه ما في geo-IP).
- JWT HS256 (`Jwt:SigningKey` ≥ 32 بايت): `sub`، `sid`، `jti`، `iat`، `exp` (15 د). **بدون صلاحيات.**
- فحص الجلسة لكل طلب: `OnTokenValidated` بيقرا `rawaq:v1:auth:session:{sid}` من FusionCache (15 د، بيتمسح عند الإلغاء → الـ backplane)؛ ملغاة → 401.
- `POST /auth/refresh` (cookie) → تدوير: الرمز القديم `used_at=now`، رمز جديد بنفس الجلسة، `last_seen_at` بيتحدّث (هون بس، مش بكل طلب)، `expires_at` منزلق 7 أيام.
- `POST /auth/logout` → إلغاء الجلسة الحالية (`logout`) ومسح الـ cookie.
- **إلغاء جلسة** (مدير، إيقاف، إعادة تعيين، أرشفة، سرقة) → `revoked_at` + مسح مفتاح الجلسة بالكاش + حدث outbox `session-revoked` **موجّه للمستخدم** (`targetUserId`) بمعرّف الجلسة
  (أو `null` = كل الجلسات). الواجهة بتعمل خروج إذا المعرّف جلستها أو `null`. الـ broker بيسكّر بثوث الجلسة الملغاة.
- تنظيف ليلي (advisory lock): رموز منتهية، وجلسات ملغاة/منتهية أقدم من 30 يوم.

## 6. سجل التدقيق
- `IAuditTrail.Record(action, target, details, entity?, entityId?)` بنفس معاملة الأمر، فئة `security`، مع `actor_name` و`ip`. ما في رابط كتابة للعميل.
- الأفعال (من `users.i18n.ts`): `login`، `login.failed`، `logout`، `user.create`، `user.invite`، `user.update`، `user.delete`، `user.suspend`، `user.activate`، `user.unlock`،
  `perm.override`، `password.reset`، `password.force`، `password.change` (جديد)، `mfa.enable`، `mfa.disable`، `mfa.require`، `mfa.reset`، `mfa.recovery-codes`، `mfa.change.failed`، `session.revoke`، `role.create`، `role.update`، `role.delete`.
  `user.switch` **ملغى** (ما في انتحال بالخادم).
- `login.failed` لبريد مجهول: `actor_id=NULL`، `target`=البريد. **ما في كلمة سر بأي تفصيل أبداً.**
- القراءة بالمؤشر (`CursorPage`) مع فلاتر: `actorId`، `action`، `category` (التبويب بيبعت `security`)، `entity`+`entityId`، `from`/`to` (أيام الكويت، شاملة)، `q` (ILIKE على `target`/`details` ضمن النطاق).

## 7. الروابط (`/api/v1`)
| الرابط | الصلاحية | الطلب | الرد / ملاحظات |
|---|---|---|---|
| `POST /auth/login` | مجهول، `login` | `{email, password}` | 200 `{accessToken, expiresIn, user}` + cookie؛ R1/R2/R4/R5 |
| `POST /auth/refresh` | cookie، `public-read` | — | 200 `{accessToken, expiresIn, user}` + cookie جديد؛ R21 |
| `POST /auth/logout` | مسجّل | — | 204 |
| `GET /auth/me` | مسجّل | — | `Me {id,name,nameEn,email,phone,avatarColor,status,role{id,code,name,nameEn,color,system},permissions[],mustChangePassword,mfaEnabled,mfaMandatory,sessionId}` |
| `POST /auth/mfa/setup` | مسجّل | `{password, code?}` | `{secret, otpauthUri, qrSvg}`؛ `code` لازم إذا في تطبيق مربوط (نقل لهاتف ثاني) |
| `POST /auth/mfa/confirm` | مسجّل | `{code}` | `{recoveryCodes[10]}` مرة وحدة؛ بيلغي باقي الجلسات |
| `POST /auth/mfa/recovery-codes` | مسجّل | `{password, code}` | `{recoveryCodes[10]}` |
| `POST /auth/mfa/disable` | مسجّل | `{password, code}` | 204؛ 422 `Auth.MfaMandatory` إذا إجباري |
| `POST /auth/change-password` | مسجّل، `login` | `{currentPassword, newPassword}` | 204؛ R13/R14 |
| `GET /auth/sessions` | مسجّل | — | جلساتي النشطة مع `current: true` |
| `GET /permissions` | مسجّل | — | `{modules[], actions[]}` (ترتيب الواجهة) |
| `GET /users` | `users.view` | `q, roleId, status, department, sort(name\|role\|status\|lastLogin\|createdAt), page, pageSize` | `PagedList<UserListItem>` مع `version` |
| `GET /users/departments` | `users.view` | — | `string[]` مرتّبة |
| `GET /users/{id}` | `users.view` أو نفسه | — | `UserDetail` (+ `overrides{perm: bool}`، `effectivePermissions[]`) + ETag |
| `POST /users` | `users.create` | `{name,nameEn?,email,phone,department,jobTitle,roleId,notes?,avatarColor?,invite}` | 201 `{user, tempPassword}`؛ `invite` → `invited` وإلا `active`؛ دايماً `mustChangePassword=true`؛ R3/R11 |
| `PUT /users/{id}` | `users.edit` (+ `users.approve` إذا تغيّر الدور) | نفس الحقول بدون `invite` | If-Match؛ R3/R9/R10/R11 |
| `DELETE /users/{id}` | `users.delete` | — | If-Match؛ أرشفة؛ R9/R10 |
| `POST /users/{id}/suspend` | `users.edit` | `{reason}` | If-Match؛ R9/R10/R19 |
| `POST /users/{id}/activate` | `users.edit` | — | If-Match؛ R18 |
| `POST /users/{id}/unlock` | `users.edit` | — | If-Match؛ R17 |
| `POST /users/{id}/reset-password` | `users.edit` | — | If-Match؛ 200 `{tempPassword}`؛ R15 |
| `PUT /users/{id}/force-password-change` | `users.edit` | `{value}` | If-Match |
| `PUT /users/{id}/mfa` | `users.edit` | `{enabled}` | If-Match؛ R23. true = إلزام، false = إعادة ضبط (هاتف ضائع)؛ لنفسه 422 `Auth.MfaOwnReset` |
| `PUT /users/{id}/permission-overrides` | `users.approve` | `{perm, state: inherit\|allow\|deny}` | If-Match؛ R11/R12/R22 |
| `GET /users/export` | `users.export` | نفس فلاتر القائمة | `text/csv` UTF-8 BOM بأعمدة `usersCsv` |
| `GET /sessions` | `users.view` | `userId?` | جلسات نشطة (مع اسم المستخدم) |
| `DELETE /sessions/{id}` | `users.edit` | — | 204؛ R20 |
| `POST /users/{id}/sessions/revoke-all` | `users.edit` | — | `{revoked: n}`؛ بيستثني جلسة المنفّذ |
| `GET /roles` | `users.view` | — | كل الأدوار مع `permissions[]`، `memberCount`، `version` |
| `GET /roles/{id}` | `users.view` | — | + ETag |
| `POST /roles` | `users.approve` | `{name,nameEn,description,color,permissions[]}` | 201؛ `code` من `nameEn` (`makeCode`)؛ R6/R11 |
| `PUT /roles/{id}` | `users.approve` | نفس الحقول | If-Match؛ R6/R7/R11 |
| `POST /roles/{id}/duplicate` | `users.approve` | — | 201؛ الاسم + " (نسخة)"، `is_system=false`؛ R11 |
| `DELETE /roles/{id}` | `users.approve` | `?reassignTo=` | If-Match؛ R7/R8/R11 |
| `GET /audit` | `users.view` | فلاتر القسم 6 + `after`, `limit` | `CursorPage<AuditEntry {id,at,actorId,actorName,action,target,details,category}>` |
| `GET /audit/export` | `users.export` | نفس الفلاتر، `from`/`to` إلزاميين، حد 10000 صف | `text/csv` بأعمدة `auditCsv` |

## 8. الكاش والأحداث
| الأمر | tags تُبطَل | SSE topic / action | كاش الصلاحيات |
|---|---|---|---|
| إنشاء/تعديل/أرشفة مستخدم، إيقاف/تفعيل/فك قفل/MFA/إجبار/إعادة تعيين/استثناء | `users`، `users:{id}` | `users` / created\|updated\|deleted | مسح مفتاح المستخدم |
| الدخول (حالة، `last_login_at`، `failed_logins`) | `users:{id}` فقط | `users` / updated | مسح مفتاح المستخدم |
| إنشاء/تعديل/نسخ/حذف دور | `roles`، `roles:{id}` (+ `users` عند إعادة التوزيع) | `roles` / … (+ `users` / updated لكل منقول) | `INCR gen` |
| إنشاء/تدوير/إلغاء جلسة | `sessions` | `sessions` / … + `session-revoked` موجّه عند الإلغاء | مسح `auth:session:{sid}` |
- مكاش: `GET /roles` (مفتاح ثابت، tag `roles`)، `GET /users/{id}` (`users:{id}`)، `GET /users` بدون `q` (`users`)، `GET /permissions` (ثابت). السجل والجلسات **ما بينكاشوا**.
- التدقيق نفسه ما إله topic (صفوف `audit_log` مش بالـ ChangeMap).

## 9. البيانات الأولية
**دايماً (idempotent حسب `code`/البريد):**
- الأدوار السبعة بصلاحيات `seedRoles()` بالضبط: `owner` (نظام، الكل)، `manager` (كل شي ما عدا `users` + `users.view`)، `sales`، `factory`، `accountant`، `installer`، `viewer`
  (بالأسماء العربية والإنجليزية والوصف واللون من الواجهة). ما بتنكتب فوق تعديلات المالك بعد أول seed.
- مالك أولي إذا ما في ولا مالك: `Seed:Owner:Email` و`Seed:Owner:Password` من الإعدادات/الأسرار (**فاضيين بـ `appsettings.json`**؛ الإقلاع بالإنتاج بيفشل برسالة واضحة إذا ناقصين).

**تطوير فقط (`Seed:Demo=true`):** المستخدمين الـ 12 من `seedUsers()` بنفس الأسماء والبريد (`*@rawaq.example`) والأدوار والأقسام والوظائف والألوان والحالات:
`u-turki` مقفول (`failed_logins=5`)، `u-hamad` موقوف مع الملاحظة كسبب، `u-lulwa` مدعو مع `must_change_password`؛ الاستثناءات `yousef: orders.delete=allow`،
`salem: stock.delete=deny`؛ `mfa_required` لـ owner/fahad/mariam؛ `last_login_at`/`created_at` نسبية لليوم.
كلمة السر من `Seed:DemoPassword`؛ القيمة الافتراضية للتطوير موثّقة بـ `appsettings.Development.json` (**`Rawaq#Dev2026`**، بتطابق السياسة). ما في جلسات ولا تدقيق وهمي.

## 10. سيناريوهات القبول
1. **S01.1** دخول `owner@rawaq.example` بكلمة التطوير ← 200، `accessToken`، cookie `HttpOnly`، `user.permissions` فيها الـ 102.
2. **S01.2** بريد مجهول، وكلمة سر غلط لمستخدم موجود ← نفس الرد 401 `Auth.InvalidCredentials`؛ صف `login.failed` (المجهول بـ `actor_id` فاضي).
3. **S01.3** 5 محاولات غلط ← الخامسة 403 `Auth.AccountLocked`، `status=locked`؛ السادسة بكلمة صحيحة كمان 403؛ `unlock` ← الدخول بينجح و`failed_logins=0`.
4. **S01.4** `u-hamad` (موقوف) ← 403 `Auth.AccountSuspended`. `u-lulwa` (مدعو) ← بينجح، الحالة `active`، و`mustChangePassword=true`.
5. **S01.5** `u-lulwa` قبل تغيير كلمة السر: `GET /users` ← 403 `Auth.PasswordChangeRequired`؛ `change-password` بكلمة ضعيفة ← 400 مع `failedRules`؛ بكلمة قوية ← 204 ثم `GET /users` حسب صلاحياتها.
6. **S01.6** refresh ← رمز جديد؛ الرمز القديم بعد 11 ث ← 401 والجلسة ملغاة `reuse-detected`؛ ضمن 10 ث ← بينجح (سباق تبويبات).
7. **S01.7** access token بعد `logout` أو بعد إلغاء الجلسة ← 401 فوراً (مش بعد 15 د).
8. **S01.8** `u-yousef` (مبيعات + `orders.delete=allow`) ← `/auth/me` فيه `orders.delete`؛ `u-salem` (مصنع + `stock.delete=deny`) ← ما فيه `stock.delete`.
9. **S01.9** المالك بيشيل `quotes.view` من دور `sales` ← طلب `u-noura` التالي على رابط `quotes.view` = 403 (بدون إعادة دخول)، والـ `gen` زاد.
10. **S01.10** إيقاف مستخدم ← طلبه التالي 401، اتصاله SSE بيستلم `session-revoked` (`sessionId: null`) وبيتسكّر، وما حدا تاني بيستلمه.
11. **S01.11** إيقاف أو أرشفة أو تخفيض دور **آخر مالك نشط** ← 422 `User.LastActiveOwner`؛ طلبين متوازيين لتخفيض مالكين (من اتنين) ← واحد بس بينجح.
12. **S01.12** المستخدم بيوقف/يأرشف نفسه أو يغيّر دوره ← 422 `User.CannotTargetSelf`.
13. **S01.13** `u-fahad` (مدير، معه `users.view` بس) بيحاول ينشئ دور ← 403؛ لو انعطى `users.approve` وحاول يعطي دور `users.delete` (مش معه) ← 403 `Identity.BeyondOwnPermissions`.
14. **S01.14** حذف `owner` ← 422 `Role.SystemRoleLocked`؛ حذف `sales` بدون `reassignTo` ← 422؛ مع `reassignTo=viewer` ← الأعضاء الثلاثة صاروا `viewer` بنفس المعاملة، وصف `role.delete`.
15. **S01.15** إنشاء مستخدم ببريد مكرر (حالة أحرف مختلفة) ← 409 `User.EmailTaken`؛ بريد مستخدم مؤرشف ← بينجح.
16. **S01.16** `reset-password` ← `tempPassword` بيطابق السياسة، بيرجع مرة وحدة، كل جلسات الهدف ملغاة، والدخول بالمؤقتة بيعطي `mustChangePassword=true`؛ ما في كلمة سر بالتدقيق.
17. **S01.17** إلغاء جلستي الحالية من `DELETE /sessions/{id}` ← 422؛ `revoke-all` ← بيستثني جلستي ويرجّع العدد.
18. **S01.18** `GET /audit?category=security&limit=10` ← 10 صفوف بترتيب تنازلي + `nextCursor`؛ الصفحة التانية ما فيها تكرار؛ فلتر `actorId`+`from/to` شغال.
19. **S01.19** `PUT /users/{id}` بـ ETag قديم ← 412؛ تعديل استثناء بيغيّر `version` المستخدم.
20. **S01.20** `GET /roles` مرتين (التانية من الكاش) → تعديل دور ← `GET /roles` بيرجّع الجديد، ونسخة API تانية كمان (backplane).
21. **S01.21** 11 محاولة دخول بالدقيقة من IP واحد ← 429.
22. **S01.22** استثناء على مستخدم دوره `owner` ← 422 `User.OwnerOverridesNotAllowed`.

## 11. قرارات
**من صاحب المشروع:** 7 أدوار مزروعة، 17×6 + استثناءات، قفل عند 5، JWT 15 د + refresh دوّار 7 أيام، `session-revoked` عبر SSE، حراسة آخر مالك، تدقيق من الخادم، إلغاء الدخول التلقائي.

**قرارات أخدتها (صحّحني):**
- **الأدوار بـ UUID + `code`** (مش `'owner'` كمعرّف). الواجهة بتعتمد `role.system` (أو `code==='owner'`) بدل `id==='owner'` بـ `isOwnerRole`/`otherActiveOwners`.
- **`role_permissions` جدول منفصل** (حسب الاتفاقية) مع قاعدة "الابن بيلمس الأب" حتى ما نخسر الـ ETag والتدقيق (درس erp101).
- **القفل ما بينفك لحاله بالوقت** (مثل الواجهة): بيحتاج `unlock` أو `reset-password` أو `activate`.
- **حالة الحساب (`locked`/`suspended`) بتنكشف قبل فحص كلمة السر** لأن الواجهة بتعرض السبب؛ المخاطرة (معرفة وجود حساب مقفول) مخففة بسياسة `login`.
- **حذف المستخدم = أرشفة** لأن التدقيق والأختام بتأشّر عليه.
- **`must_change_password` بيقفل باقي الروابط** (R16)؛ الواجهة بدها شاشة تغيير كلمة سر بعد الدخول.
- **R11 (ما حدا بيعطي أكتر من اللي معه)** منقول من مراجعة erp101 الأمنية. تغيير دور مستخدم بيحتاج `users.approve`.
- **`user.switch` (الانتحال) ما إله رابط بالخادم.** `location` فاضي (ما في geo-IP).
- كلمة سر الديمو `rawaq123` بالواجهة **ما بتطابق السياسة**؛ زر "اختيار حساب تجريبي" بنسخة الديمو بس، وبنسخة الـ API بيستعمل `Rawaq#Dev2026` بالتطوير.


**انحرافات/تفاصيل أثناء التنفيذ (المسلَّم، 2026-12-07):**
- **البريد بيتخزّن lower-case** (مع CHECK `email = lower(email)`) والفهرس الفريد على `email WHERE deleted_at IS NULL`؛ بدل فهرس تعبير `lower(email)`. نفس النتيجة (فريد بدون حساسية أحرف). اسم الدور: عمود مُولَّد `name_key = lower(name)` عليه الفريد، `phone_digits` عمود مُولَّد (ظل property).
- **مفتاح عدّاد الصلاحيات:** الـ `INCR` على المفتاح الخام `rawaq:v1:counter:perm-generation` (ما ينفع نفس `rawaq:v1:perm:gen` لأنه FusionCache بيكتب تحت نفس البادئة)، والقيمة بتنكاش بالمفتاح `perm:gen` (L1 + backplane، دقيقة) وبتنمسح عند كل `INCR`. مفتاح المستخدم `perm:g{gen}:{userId}` بالـ tags `users:{id}` و`perm`، فأي تعديل على المستخدم (دور، استثناء، حالة، دخول) بيمسحه تلقائياً بالـ ChangeMap. Redis واقف: الـ gen = 0 مع تحذير.
- **قراءة الأمان صارمة:** `ICacheService.GetOrSetStrictAsync` (جديدة بالجزء 00) بدون fail-safe ولا soft-timeout ولا eager refresh، لمفاتيح الصلاحيات والجلسة والـ gen، حتى ما ينرجع قيمة قديمة بعد الإبطال (سحب الصلاحية/الإلغاء فوري). باقي الكاش (قوائم، تفاصيل) بيضل بإعدادات الجزء 00.
- **`AccessService` و`SessionValidator` singleton** بيقراوا من DB عبر scope خاص (فبيخدموا كمان broker الـ SSE). `AccessPermissionResolver` بيحلّ محل `DenyAllPermissionResolver` (انحذف). سياسات الصلاحية بالاسم (`.RequireAuthorization("users.view")`) عبر `PermissionPolicyProvider`.
- **R16 وR23 كـ middleware** (`AccountSetupGate`) بعد المصادقة وقبل التفويض: 403 `Auth.PasswordChangeRequired` على كل `/api/v1` ما عدا `auth/me|change-password|mfa/*|logout|refresh|sessions`. نفس البوابة بترجع `Auth.MfaSetupRequired` لمن عليه تحقق بخطوتين وما ربط (`Mfa:Enforce`، مطفي بالتطوير والاختبارات).
- **مفتاح تشفير أسرار TOTP:** `Mfa:EncryptionKey`، وإذا فاضي بينشتق من `Jwt:SigningKey`. قبل تغيير مفتاح الـ JWT حط القديم بـ `Mfa__EncryptionKey`، وإلا كل التطبيقات المربوطة بتتوقف.
- **طوارئ (المالك ضيّع الهاتف والرموز وما في مدير ثاني):** `UPDATE identity.users SET mfa_enabled=false, mfa_secret=NULL, mfa_pending_secret=NULL, mfa_recovery_hashes='{}' WHERE lower(email)=lower('...');`
- **الدخول والتجديد مش `ITransactionalCommand`:** الرفض لازم ينحفظ (عدّاد الفشل، القفل، `login.failed`، إلغاء `reuse-detected`). كل محاولة بمعاملتها تحت قفل استشاري (`login:{email}` و`session:{id}`) وبتعمل commit دايماً، والنتيجة بتتحوّل لـ Result بعدها. صف التجديد بيتقرا بعد القفل (سباق تبويبين على نفس الرمز بينجحوا الاتنين).
- **JWT فيه كمان المطالبة `name`** (للتدقيق، بتقراها `IUserContext`) غير `sub`/`sid`/`jti`/`iat`/`exp`؛ مفتاح بـ HS256 فقط (`ValidAlgorithms`).
- **التدقيق:** `failed_logins` و`last_login_at` بالإضافة لـ `password_hash`/`security_stamp` مستثناة من صفوف `data` (الدخول بيتدقق صراحة بـ `login`/`login.failed`، وهيك دخول ناجح ما بيكتب صف `user.update`). صفوف `security` بتكتب `actor_id` الفعلي، و`login.failed` لبريد مجهول `actor_id=NULL` و`target`=البريد (لمعروف: `target`=الاسم).
- **الـ ChangeMap بيخرّط الجذور بس** (`User`، `Role`، `Session`)؛ صفوف الأبناء ما بتنخرّط لأن إضافة ابن كانت بتطلع حدث `created` للأب. بدالها `Role.Touch`/`User.Touch` (بيحدّث `updated_at` فيتغيّر الـ xmin/ETag والتدقيق والحدث `updated`). حدث `sessions` بيطلع كمان مع إنشاء الجلسة وتدويرها (بدون صلاحية إلا `users.view`).
- **R11:** تعديل دور بيفحص **الصلاحيات المضافة** بس (الشيل دايماً مسموح)؛ إسناد دور/نسخ دور/نقل أعضاء بحذف دور بيفحص **كل** صلاحيات الدور المستهدف. تغيير دور المستخدم بيحتاج `users.approve` داخل المعالج (فوق سياسة `users.edit`).
- **حذف دور:** بينقل **كل** من عليه الدور (بما فيهم المؤرشفين، لأن الـ FK RESTRICT) وبيطلب `reassignTo` إذا في أي حامل. `Role.ReassignInvalid` (422) للدور البديل غير الموجود أو نفسه.
- **ردود الكتابة:** `PUT /users/{id}` وإيقاف/تفعيل/فك قفل/إجبار/MFA/استثناء بيرجّعوا `UserDetail` + ETag جديد؛ `reset-password` بيرجّع `{tempPassword, version}` + ETag؛ `POST /users` يرجّع `{user, tempPassword}` + ETag و`Location`؛ `GET /roles` مصفوفة (مش `PagedList`). `GET /users/{id}`: فحص (`users.view` أو نفسه) بالمعالج **قبل** الكاش.
- **رابط `POST /users/{id}/sessions/revoke-all` تحت مجلد `Sessions`**، و`GET /permissions` تحت المورد `PermissionCatalog` (اسم `Permissions` بيتعارض مع الكلاس).
- **`Error` بالجزء 00 صار فيه `Extensions`** (`failedRules` لـ `User.WeakPassword`، `permissions` لـ `Identity.BeyondOwnPermissions`) بيطلعوا بـ problem+json. `AuditLogEntry` انتقل لـ `Rawaq.Domain.Auditing` حتى يقراه التطبيق (استعلام التدقيق).
- **البحث** بـ `lower(x) LIKE` (مش ILIKE: طبقة التطبيق ما بتعرف Npgsql)؛ أرقام الهاتف بعمود `phone_digits` لما q فيها أكتر من رقمين.
- **البذر:** `IdentitySeeder` بيشتغل بنفس شرط `Database:MigrateOnStartup`؛ `Seed:Demo` ممنوع بالإنتاج (استثناء)؛ استثناء `salem: stock.delete=deny` بيتخزّن حرفياً بالبذر (حتى لو R22 ما بتخزّنه بالـ API لأن دور المصنع أصلاً ما عنده `stock.delete`). `created_at` للديمو نسبي لليوم عبر `ExecuteUpdate` بعد الحفظ.
- **تنظيف ليلي:** `SessionCleanupService` (03:00 الكويت، قفل استشاري، ناقل `Events:ProcessorEnabled`): رموز منتهية، وجلسات ملغاة/منتهية أقدم من 30 يوم.
- **الاختبارات:** `TestTokens`/`FakePermissionResolver` انحذفوا. `ApiFactory.SignedInClientAsync(email)` بيدخل مستخدم مزروع بالـ API الحقيقي؛ `ClientFor(Guid)` بيكتب مستخدماً وجلسة (ودوراً بحسب `Permissions.Grant`) مباشرة بـ SQL ويصدر رمزاً حقيقياً لاختبارات الأساس. `ResetIdentityAsync` بيفرّغ ويعيد البذر ويمسح الكاش. المضيف المشترك سقف الدخول فيه 100000/د؛ اختبارات 429 (S00.21 و S01.21) على مضيف خاص بالحد 10. الكيان التجريبي `ProbeOrder` (topic `orders`) ورابط `GET /probe/quotes` (`quotes.view`) لاختبار البث والصلاحية.

## 12. خارج النطاق
إرسال بريد الدعوة، تسجيل ذاتي، استرجاع كلمة السر بالبريد، OAuth/SSO، geo-IP، تقسيم `audit_log`.
