# سجل النقاط المتحقق منها في الكود — الجولة الثانية

**النسخة** `assessment/round2 @ 861060b` · **التاريخ** 9 ديسمبر 2026 · **النطاق** منظمة واحدة، 5,000 مستخدم في نفس الوقت، Kubernetes بأكتر من pod

السجل ده بيفصّل النقاط اللي اتقالت بشكل عام في المراجعة. كل نقطة اتقسمت لادعاء محدد، واتراجعت على الكود سطر بسطر. التقرير الكامل في [ARCHITECTURE-ASSESSMENT.en.md](ARCHITECTURE-ASSESSMENT.en.md).

## المقاييس

| العمود | القيم |
|---|---|
| **الأولوية** (إمتى) | **P0** قبل تشغيل أكتر من pod لأي خدمة أو قبل الإنتاج، أو قرار لازم يتاخد دلوقتي قبل ما تتبني شاشات جديدة · **P1** قبل الوصول لـ 5,000 مستخدم · **P2** بعدين |
| **الخطورة** (الأثر لو حصل) | **حرجة**: ثغرة أمنية أو بيانات بتضيع · **عالية**: تعطّل المستخدمين أو بيانات غلط · **متوسطة**: أداء أو تكلفة صيانة · **منخفضة**: تحسين |
| **نتيجة المراجعة** | العمود ده بيقول هل الكلام العام اللي قلته في الأول طلع صح لما رجعت للكود. ما بيوصفش المشكلة نفسها: المشكلة موجودة في كل البنود، ما عدا C-03 وC-04. **مؤكد:** الكلام طلع صح زي ما اتقال بالظبط · **مؤكد، مع تعديل:** المشكلة موجودة، بس مكان الإصلاح أو حجم الخطر طلع مختلف، والتعديل مكتوب جنبها · **كلامي كان غلط واتصحح:** جزء أساسي من الكلام الأول طلع غلط، والصح مكتوب جنبه |
| **الـ ID** | **A** = إصلاحات قلت إنها رخيصة · **B** = قرارات تكلفتها بتزيد مع الوقت · **C** = ادعاءات عن هيكل النظام |

---

## الجدول (مرتّب حسب الخطورة: الحرج الأول، وبعدين العالي، وبعدين المتوسط، وبعدين المنخفض)

جوه كل مستوى خطورة، الترتيب حسب الأولوية (P0 الأول).

| ID | الوصف | الخطورة | الأولوية | الدليل في الكود | نتيجة المراجعة |
|---|---|---|---|---|---|
| A-04 | Kafka من غير TLS ولا SASL، وأي حد يوصل له يقدر يدّي نفسه أي صلاحية | **حرجة** | P0 | [KafkaOptions.cs](../../backend/BuildingBlocks/BB.Messaging/KafkaOptions.cs) · [kafka compose:29](../../backend/docker-compose.kafka.yml#L29) · [PermissionCache.cs:37](../../backend/Platform/Authorization/src/Platform.Authorization.Client/Cache/PermissionCache.cs#L37) · 7 أماكن بتعمل Kafka client (التفاصيل تحت) | **مؤكد، مع تعديل:** المشكلة موجودة، بس الإصلاح في 3 مشاريع مش `BB.Messaging` بس |
| A-01 | الـ outbox publisher بيشتغل في كل pod من غير قفل على الصفوف، فكل pod بيبعت نفس الرسايل | عالية | P0 | [OutboxPublisher.cs:24](../../backend/BuildingBlocks/BB.Messaging/Outbox/OutboxPublisher.cs#L24) · [:93-111](../../backend/BuildingBlocks/BB.Messaging/Outbox/OutboxPublisher.cs#L93-L111) · [DependencyInjection.cs:39](../../backend/BuildingBlocks/BB.Messaging/DependencyInjection.cs#L39) · [multipod:102-103](../../backend/docker-compose.multipod.yml#L102-L103) | **مؤكد، مع تعديل:** لو الحل حجز للصفوف (row lease) محتاج migration في 4 schemas |
| A-05 | مفيش حد لحجم الـ Oracle connection pool ولا command timeout | عالية | P0 | `AddDbContext` من غير إعدادات في 5 ملفات: [Inventory:30](../../backend/Services/Inventory/src/Inventory.Infrastructure/DependencyInjection.cs#L30) · [Sales:36](../../backend/Services/Sales/src/Sales.Infrastructure/DependencyInjection.cs#L36) · [Identity:33](../../backend/Platform/Identity/src/Identity.Infrastructure/DependencyInjection.cs#L33) · [AuthZ:35](../../backend/Platform/Authorization/src/AuthZ.Infrastructure/DependencyInjection.cs#L35) · [Audit:37](../../backend/Platform/Audit/src/Audit.Infrastructure/DependencyInjection.cs#L37) | **مؤكد، مع تعديل:** الـ pool إعداد بس، أما الـ timeout فسطر في كل ملف من الـ 5 |
| A-06 | الـ readiness ما بتفحصش Oracle، وما بتكتشفش إن الصلاحيات بقت قديمة | عالية | P0 | [Authorization.Client DI:49,56-57](../../backend/Platform/Authorization/src/Platform.Authorization.Client/DependencyInjection.cs#L49) · [PermissionCache.cs:25](../../backend/Platform/Authorization/src/Platform.Authorization.Client/Cache/PermissionCache.cs#L25) · [SnapshotConsumer.cs:85,104](../../backend/Platform/Authorization/src/Platform.Authorization.Client/Cache/SnapshotConsumer.cs#L104) | **مؤكد، مع تعديل:** اكتشاف الصلاحيات القديمة محتاج تعديل في خدمة AuthZ كمان |
| A-07 | حدود الـ sign-in والـ refresh محسوبة لكل IP، فشبكة الشركة كلها بتتحسب كأنها IP واحد | عالية | P0 (حسب الشبكة) | [AuthRateLimiting.cs:42-44,69-70](../../backend/BFF/Web.Bff/RateLimiting/AuthRateLimiting.cs#L42-L44) · [appsettings.json:56-71](../../backend/BFF/Web.Bff/appsettings.json#L56-L71) · [TrustedProxies.cs:25](../../backend/BuildingBlocks/BB.Security/TrustedProxies.cs#L25) | **مؤكد** |
| A-09 | مفيش Kubernetes deployment خالص، والـ images بتشتغل كـ root | عالية | P0 | 7 فولدرات `deploy/helm/` فيها `.gitkeep` بس · مفيش CI · [Inventory Dockerfile](../../backend/Services/Inventory/deploy/Dockerfile) من غير `USER` | **مؤكد** |
| B-01 | مفيش حماية من التعديل المتزامن (optimistic concurrency)، فآخر واحد يحفظ بيمسح تعديل اللي قبله من غير ما حد يعرف | عالية | P0 (قرار الآن) | [UserAccessConfiguration.cs:36](../../backend/Platform/Authorization/src/AuthZ.Infrastructure/Persistence/Configurations/UserAccessConfiguration.cs#L36) هو المكان الوحيد · 6 أوامر تعديل من غير version · 4 شاشات تعديل · [PlatformExceptionHandler.cs:40](../../backend/BuildingBlocks/BB.Observability/Errors/PlatformExceptionHandler.cs#L40) | **مؤكد** |
| A-03 | مفيش dead-letter topic، والرسالة اللي بتفشل بتتعاد للأبد وبتوقف الـ partition كله | عالية | P1 | [KafkaInboxConsumer.cs:112-125](../../backend/BuildingBlocks/BB.Messaging/Inbox/KafkaInboxConsumer.cs#L112-L125) · [KafkaOptions.cs:27](../../backend/BuildingBlocks/BB.Messaging/KafkaOptions.cs#L27) | **مؤكد** |
| A-02 | الـ background jobs والـ seeders بتشتغل في كل pod | متوسطة | P0 | [Audit DI:66](../../backend/Platform/Audit/src/Audit.Infrastructure/DependencyInjection.cs#L66) · [AuditRetentionJob.cs:39-46](../../backend/Platform/Audit/src/Audit.Infrastructure/BackgroundJobs/AuditRetentionJob.cs#L39-L46) · [AuthZ Program.cs:42,55](../../backend/Platform/Authorization/src/AuthZ.Api/Program.cs#L42) · [Identity Program.cs:60](../../backend/Platform/Identity/src/Identity.Api/Program.cs#L60) | **كلامي كان غلط واتصحح:** المشكلة موجودة، بس الإصلاح في كود 3 خدمات، مش في `BuildingBlocks` زي ما قلت |
| A-08 | مفيش metrics خالص (لا OpenTelemetry ولا Prometheus) | متوسطة | P1 | مفيش `Meter` ولا OpenTelemetry في الريبو · [MessageTracing.cs:11](../../backend/BuildingBlocks/BB.Messaging/MessageTracing.cs#L11) · اختبار معماري `Every_host_program_adds_and_uses_platform_observability` | **مؤكد** |
| B-02 | الـ pagination بالـ offset (`Page` و`TotalCount`)، والـ Audit بس اللي بيستخدم cursor | متوسطة | P1 | `PagedResult` متعرّف 4 مرات منفصلة: [AuthZ](../../backend/Platform/Authorization/src/AuthZ.Application/Features/PagedResult.cs#L4) · [Identity](../../backend/Platform/Identity/src/Identity.Application/Features/Users/UserDto.cs#L22) · [Inventory](../../backend/Services/Inventory/src/Inventory.Application/Features/Warehouses/WarehouseDto.cs#L7) · [Sales](../../backend/Services/Sales/src/Sales.Application/Features/Customers/CustomerDto.cs#L19) · الـ cursor: [SearchAuditTrailQuery.cs:24](../../backend/Platform/Audit/src/Audit.Application/Features/AuditRecords/Queries/SearchAuditTrail/SearchAuditTrailQuery.cs#L24) | **مؤكد** |
| B-03 | مفيش idempotency keys للأوامر اللي بتيجي على HTTP | متوسطة | P1 | مفيش أي معالجة لـ `Idempotency-Key` · فيه 18 `MapPost` · الـ dedupe الموجود بيغطي أحداث Kafka بس (inbox) | **مؤكد** |
| B-04 | عدد الـ partitions في Kafka (3) لازم يتحدد قبل ما تبقى فيه بيانات حقيقية | متوسطة | P1 | [kafka compose:58-86](../../backend/docker-compose.kafka.yml#L58-L86): 8 topics، 3 partitions و RF=1 · الـ topics بتتعمل من script مش من التطبيق | **مؤكد، مع تعديل:** الخطر أقل مما قلت، لأن الـ topic بتاع الصلاحيات محمي بمقارنة رقم الـ version |
| B-05 | مفيش سياسة توافق للـ events، والمستهلك بيـ compile على مشروع الـ Contracts بتاع المنتج | متوسطة | P1 | [MessageHeaders.cs:25](../../backend/BuildingBlocks/BB.Messaging/MessageHeaders.cs#L25) · Sales → `Inventory.Contracts` ([Sales.Application.csproj:15](../../backend/Services/Sales/src/Sales.Application/Sales.Application.csproj#L15)) · Audit وAuthZ → `Identity.Contracts` | **مؤكد** |
| C-01 | حدود الخدمات صح، بس الاختبارات ما بتحميهاش في Sales وInventory | متوسطة | P1 | مفيش أي `AddHttpClient` بين الخدمات · كل خدمة ليها schema · [Sales.ArchitectureTests/UnitTest1.cs](../../backend/Services/Sales/tests/Sales.ArchitectureTests/UnitTest1.cs) و[Inventory](../../backend/Services/Inventory/tests/Inventory.ArchitectureTests/UnitTest1.cs) فاضيين (`Test1`) | **مؤكد، مع تعديل:** الحدود صح، بس مفيش اختبار يحميها، وكل الـ schemas على instance Oracle واحد |
| C-02 | الـ access token متخزن في `localStorage`، ومعزول في ملف واحد | متوسطة | P1 | [tokenStorage.ts:26,44](../../frontend/src/shared/auth/tokenStorage.ts#L26) · [eslint.config.js:98-104](../../frontend/eslint.config.js#L98-L104) · نفس الـ token بيروح للـ hub: [connection.ts:25-42](../../frontend/src/shared/realtime/connection.ts#L25-L42) · `/hubs` بتروح على Notification على طول: [nginx.conf:66-67](../../backend/multipod/nginx.conf#L66-L67) | **مؤكد، مع تعديل:** نقل الـ token للذاكرة رخيص، أما الـ BFF بالـ cookie بس فبيلمس الـ hub كمان |
| B-06 | سكريبتات Lua بتاعة الـ refresh مش شغالة على Redis Cluster | منخفضة | P2 | [RefreshCoordinator.cs:34](../../backend/BFF/Web.Bff/Auth/RefreshCoordinator.cs#L34) · [:59-122](../../backend/BFF/Web.Bff/Auth/RefreshCoordinator.cs#L59-L122) · [:347-351](../../backend/BFF/Web.Bff/Auth/RefreshCoordinator.cs#L347-L351) · قرار Sentinel متاخد فعلاً: [CACHING-REALTIME-PLAN.md:62](../CACHING-REALTIME-PLAN.md) (D14) | **مؤكد** |
| C-03 | الـ generators بتنسخ المشكلة (paging وفورمز من غير version) في كل module جديد | منخفضة | P2 | [Page.tsx.hbs](../../frontend/generators/feature/page/Page.tsx.hbs): صفحة فاضية من 12 سطر، من غير API ولا paging ولا فورمز | **كلامي كان غلط واتصحح:** الـ generators ما بتنسخش حاجة. الخطر الحقيقي إن الفريق ينسخ صفحة `CustomersPage` |
| C-04 | مفيش مفهوم tenant في الكود | لا ينطبق | — | مفيش أي "tenant" في الـ backend ولا الـ frontend · النظام لمنظمة واحدة (اتأكد 9 ديسمبر 2026) | **مؤكد، ومقفول** |

**الإجمالي:** 19 نقطة.
- **حسب الخطورة:** حرجة 1 · عالية 7 · متوسطة 8 · منخفضة 2 · لا ينطبق 1 (C-04، مقفول).
- **حسب نتيجة المراجعة:** مؤكد 10 · مؤكد، مع تعديل 7 · كلامي كان غلط واتصحح 2 (A-02 وC-03).

---

## التفاصيل: إيه المقصود بكل نقطة؟

### A-01 · الـ outbox publisher في كل pod
- **المقصود:** لما بيتحفظ تغيير (زي warehouse)، الحدث بيتكتب في جدول `OUTBOX_MESSAGES` في نفس الـ transaction. وفيه background job في **كل pod** بيقرا أقدم 50 صف لسه ما اتبعتوش (سطر 93-97)، وبيبعتهم واحد ورا التاني ومستني تأكيد Kafka لكل رسالة (سطر 100-109)، وبعدين بيحفظ إنهم اتبعتوا في الآخر (سطر 111). مفيش `FOR UPDATE SKIP LOCKED`، والكلاس نفسه كاتب في سطر 24 إنه مفترض يبقى فيه instance واحد بس. ملف الـ multipod بيشغّل **3 نسخ من Inventory**.
- **الأثر:** نفس الحدث بيتبعت لحد 3 مرات. الـ inbox عند المستهلك بيشيل المكرر، فالبيانات بتفضل صح، بس الحِمل بيتضاعف وترتيب الأحداث ممكن يتلخبط. ولو صف واحد فشل، الـ batch كلها بتقف.
- **مكان الإصلاح (ده اللي اتعدل في كلامي):**
  - لو الحل **pod واحد بس هو اللي ينشر** (leader election بـ Kubernetes Lease أو Redis lock)، الإصلاح كله جوه `BB.Messaging`.
  - لو الحل **حجز الصفوف بـ lease**، محتاج أعمدة جديدة. جدول `OUTBOX_MESSAGES` ليه migrations منفصلة في **4 schemas** (Inventory وSales وIdentity وAuthZ)، فيبقى محتاج 4 migrations.
- **اختبار القبول:** نشغّل 2 pods من Inventory ونعمل 100 تعديل. كل حدث يوصل Kafka **مرة واحدة**، وبنفس الترتيب لكل warehouse.

### A-02 · الـ jobs والـ seeders في كل pod
- **المقصود:**
  - `AuditRetentionJob` بيشتغل أول ما الـ pod يقوم، وبعدين كل فترة (`PeriodicTimer` في سطر 39-46)، وده في كل pod من Audit.
  - `SnapshotReconciler` بيعيد نشر صلاحيات كل المستخدمين مع كل start لكل pod من AuthZ.
  - الـ seeders بتاعة Identity وAuthZ بتشتغل في **كل البيئات** مع كل start (check-then-create).
- **الأثر:** حذف مكرر وتنافس على الـ locks في Oracle. ولما كذا pod يقوموا مع بعض، ممكن الـ seeders تحاول تعمل نفس الصف مرتين، فيحصل unique violation والـ pod يقع.
- **ليه كان غلط:** قلت إن الإصلاح جوه `BuildingBlocks`. الحقيقة إن الـ 3 jobs موجودين في **كود الخدمات نفسها** (Audit وAuthZ وIdentity). الإصلاح صغير (lease أو worker منفصل بـ `replicas: 1`، والـ seeders تنتقل لـ Job في الـ release)، بس بيلمس 3 خدمات.

### A-03 · مفيش dead-letter
- **المقصود:** لو handler رمى exception، الـ consumer بيعمل `Seek` لنفس الرسالة، ويستنى 5 ثواني، ويحاول تاني **للأبد** (سطر 112-125). أي رسالة بعدها على نفس الـ partition ما بتتعالجش.
- **الأثر:** event واحد بايظ ممكن يوقف تحديث الـ projection في Sales أو سجل الـ Audit لثلث البيانات (partition من 3). كمان لو `AfterSaveAsync` (اللي بيمسح الـ cache) فشل، الرسالة بتتعاد وبعدين بتتعدّى كأنها مكررة، فمسح الـ cache بيضيع لحد ما الـ cache ينتهي لوحده (لحد 10 دقايق).
- **مكان الإصلاح:** `KafkaInboxConsumer` في `BB.Messaging` (كل الـ inbox consumers وارثين منه) + topics جديدة في الـ infra.

### A-04 · Kafka من غير تأمين
- **المقصود:** `KafkaOptions` ما فيهاش أي إعداد لـ `SecurityProtocol` أو `Sasl*` أو `Ssl*`، والـ broker شغال PLAINTEXT. كل pod (حتى الـ BFF) بيبني صلاحيات المستخدمين من topic اسمه `authz.effective-permissions.v1`، و`PermissionCache.Apply` بيقبل أي snapshot رقم الـ version بتاعه أكبر (سطر 37).
- **الأثر:** أي حد يقدر يوصل للـ broker على الشبكة يقدر ينشر snapshot برقم version أكبر، **ويدّي لنفسه أي صلاحية في كل الخدمات**. ده أخطر بند في السجل.
- **مكان الإصلاح (اتعدل):** مش `BB.Messaging` بس. فيه **7 أماكن بتعمل Kafka client في 4 ملفات جوه 3 مشاريع:**
  - `KafkaProducer.cs:16` و`KafkaInboxConsumer.cs:68` (في BB.Messaging)
  - `SnapshotConsumer.cs:72,162` (في Platform.Authorization.Client)
  - `RealtimeChangesConsumer.cs:66` و`RealtimeTopicManifestsConsumer.cs:65,163` (في Notification.Api)

  الخدمات التجارية نفسها ما بتتلمسش. الأحسن يبقى فيه helper واحد في `BB.Messaging` يبني الـ config، والـ 7 أماكن يستخدموه. ومعاه ACLs على مستوى الـ topic، بحيث AuthZ بس هو اللي يكتب في topics الصلاحيات.

### A-05 · Oracle pool وtimeout
- **المقصود:** الـ 5 خدمات بيستخدموا `AddDbContext` من غير أي إعدادات. يعني الـ default بتاع الـ driver: لحد 100 connection لكل pod، ومن غير command timeout.
- **الأثر:** 5 خدمات × 3 pods × 100 = **1,500 session ممكنة** على Oracle واحد (FREEPDB1). لو Oracle بطّأ، كل الـ pools بتكبر لحد ما الـ sessions تخلص، والنظام كله يقع مع بعض.
- **مكان الإصلاح (اتعدل):** حجم الـ pool = إعداد في الـ connection string (config بس). الـ command timeout = سطر في كل ملف من الـ 5 ملفات DI، أو helper واحد في BB الخدمات تناديه.

### A-06 · الـ readiness
- **المقصود:** `/health/ready` بيفحص حاجة واحدة بس: إن الـ permission cache اتحمّل (سطر 49). `MarkReady` بيحطها `true` مرة واحدة ومبترجعش تاني (PermissionCache سطر 25، SnapshotConsumer سطر 104). أخطاء Kafka بتتسجل في الـ log وخلاص (سطر 85). ومفيش أي فحص لـ Oracle.
- **الأثر:**
  - pod الـ Kafka consumer بتاعه وقف بيفضل "ready"، **وبيدّي صلاحيات اتسحبت**.
  - pod مش قادر يوصل لـ Oracle بيفضل ياخد traffic ويرجّع 500.
- **مكان الإصلاح (اتعدل):** فحص Oracle = سطر لكل خدمة، أو helper في BB. أما اكتشاف إن الصلاحيات قديمة فمحتاج **AuthZ ينشر heartbeat** (تعديل في خدمة AuthZ) + تعديل في `Platform.Authorization.Client`. يعني مش BB بس.

### A-07 · rate limit لكل IP
- **المقصود:**
  - تسجيل الدخول: 10 في الدقيقة لكل IP
  - خطوات الـ sign-in flow: 30 في الدقيقة لكل IP
  - الـ refresh: 30 في الدقيقة لكل IP

  العدّاد مشترك بين كل الـ pods عن طريق Redis. ولو `KnownNetworks` فاضية، وهي فاضية في الـ default ومفيش validation بيمنع ده، كل المستخدمين هيظهروا بالـ IP بتاع الـ ingress.
- **الأثر:** لو المستخدمين خارجين من NAT أو proxy واحد: 5,000 مستخدم بيعملوا refresh كل 15 دقيقة، يعني حوالي 333 في الدقيقة قصاد حد 30. ده بيطلع **429**، والـ refresh ما بيتعادش، فالمستخدم بيشوف errors.
- **مكان الإصلاح:** `Web.Bff` بس. الـ refresh يتحسب لكل session، والـ sign-in لكل account مع حد أعلى أكبر لكل IP. والتطبيق يرفض يقوم برة الـ Development لو مفيش trusted proxy متعرّف.
- **سؤال لفريق الشبكة:** المستخدمين بيوصلوا للنظام بـ IP لكل جهاز، ولا من خلال proxy أو NAT واحد؟

### A-08 · الـ metrics
- **المقصود:** فيه logs كويسة جداً (ECS وerror id وtrace id). بس مفيش أي أرقام: لا latency ولا عدد requests ولا consumer lag ولا عدد الـ hub connections.
- **مكان الإصلاح:** `BB.Observability` بس. فيه اختبار معماري بيضمن إن كل الـ 8 hosts بيستخدموا الـ observability block، فأي حاجة تتضاف هناك بتوصل للكل.

### A-09 · Kubernetes
- **المقصود:** فيه Dockerfiles بس. مفيش Helm ولا probes ولا resources ولا HPA ولا PDB ولا ingress ولا pipeline، ومفيش image للـ frontend. والـ Dockerfiles ما فيهاش `USER $APP_UID`، فالـ containers بتشتغل كـ root.
- **مكان الإصلاح:** ملفات جديدة + سطر واحد في كل Dockerfile. الكود نفسه ما بيتلمسش.

### B-01 · التعديل المتزامن
- **المقصود:** لو اتنين فتحوا نفس العميل وعدّلوه، التاني لما يحفظ بيمسح تعديل الأول **من غير أي رسالة**. المكان الوحيد اللي فيه حماية هو `UserAccess.PermissionsVersion`، وحتى هناك أي تعارض بيرجع **500** لأن مفيش أي معالجة لـ `DbUpdateConcurrencyException` في الريبو.
- **الحجم النهارده:**
  - 6 أوامر تعديل: UpdateCustomer وUpdateWarehouse وUpdateUser وUpdateRole وAssignRole وChangePassword
  - 4 شاشات تعديل: Customers وWarehouses وUsers وRoles

  كمان الإيميل بتاع العميل بيتشيك الأول إنه مش موجود وبعدين بيتحفظ، من غير unique index. فـ pod-ين ممكن يحفظوا نفس الإيميل في نفس الوقت.
- **ليه دلوقتي:** الإضافة بتغيّر الـ API (الـ client لازم يبعت version أو `If-Match`) وكل فورم تعديل. كل شاشة جديدة بتتبني من غيرها هترجعوا تعدلوها تاني.
- **القرار المطلوب:** عمود `ROW_VERSION` في كل aggregate بيتعدل + `ETag`/`If-Match` + **409** للتعارض. والقرار ده يتحط في الـ BB كـ pattern ثابت.

### B-02 · الـ pagination
- **المقصود:** القوايم بترجع `Items` و`TotalCount` و`Page` و`PageSize`، وكل صفحة بتعمل `COUNT` + `OFFSET`. الـ Audit لوحده بيستخدم `NextCursor`.
- **تفصيلة جديدة:** `PagedResult` **مش** building block مشترك. هو متعرّف 4 مرات منفصلة في 4 خدمات. فتغييره بيلمس 4 خدمات + 6 صفحات في الواجهة + `shared/ui/data/Pagination`.
- **القرار المطلوب:** نحدد أنهي قوايم هتكبر (Audit وsecurity events وأي سجل بيكبر مع الوقت) وتاخد cursor، وأنهي هتفضل بأرقام صفحات. ونعمل `PagedResult` واحد في `BB.Application` بدل 4.

### B-03 · الـ idempotency
- **المقصود:** لو المستخدم ضغط "حفظ" والشبكة قطعت قبل ما الرد يوصل، وبعدين ضغط تاني (أو الـ client عمل retry)، العملية بتتنفذ **مرتين**. الـ inbox بيحمي أحداث Kafka بس، مش الـ HTTP.
- **القرار المطلوب:** header اسمه `Idempotency-Key` على أوامر الإنشاء والعمليات المالية (هيبقى مهم جداً لما Payments يتبني)، والنتيجة تتخزن مدة معينة.

### B-04 · عدد الـ partitions
- **المقصود:** كل topic ليه 3 partitions. الرسايل اللي ليها نفس المفتاح (زي warehouse id) بتروح دايماً لنفس الـ partition، وده اللي بيضمن ترتيبها. لو زودنا العدد بعدين، نفس المفتاح ممكن يروح partition تاني، فيحصل لخبطة في الترتيب وقت النقل. وكمان مفيش أكتر من 3 consumers في الـ group الواحد بيشتغلوا فعلاً.
- **ليه "صح جزئياً":** الـ topic بتاع الصلاحيات **محمي**، لأن `PermissionCache` بيقارن رقم الـ version (سطر 37). يعني الخطر الحقيقي في topics الأحداث (warehouses وusers وaudit) بس، مش في الـ snapshot.
- **القرار المطلوب:** عدد لكل topic حسب الحِمل المتوقع (مثلاً 12 لـ `audit.entries`)، ويتحط في الـ infra قبل أول بيانات حقيقية.

### B-05 · توافق الـ events
- **المقصود:** الأحداث JSON بإعدادات `JsonSerializerDefaults.Web`. لو اتضاف حقل، مفيش مشكلة. لو اتغير اسم حقل أو اتشال، المستهلك بيلاقيه `null` **من غير أي error**. ومفيش schema registry ولا contract tests بين الإصدارات.
- **ربط وقت الـ compile:** Sales بيعمل reference لمشروع `Inventory.Contracts` نفسه، وAudit وAuthZ بيعملوا reference لـ `Identity.Contracts`. فأي تغيير في الـ contract بيتطلب rebuild للمستهلك، ومفيش ضمان إن النسخة القديمة من المستهلك تفضل شغالة.
- **القرار المطلوب:** قاعدة مكتوبة: حقول تتضاف بس، والتغيير اللي بيكسر = `.v2` topic. ومعاها contract test في الـ CI.

### B-06 · Redis Cluster
- **المقصود:** سكريبتات Lua في الـ refresh بتلمس كذا key من غير hash tag، فما تشتغلش على Redis Cluster. الكود كاتب ده بنفسه (سطر 34)، والفريق **اختار Sentinel** فعلاً (قرار D14).
- **المطلوب:** ما نختارش Cluster بعدين من غير ما نعدّل الـ keys. أولوية منخفضة.

### C-01 · حدود الخدمات
- **صح:**
  - مفيش أي HTTP call بين الخدمات (مفيش `AddHttpClient` برة الـ BFF).
  - كل خدمة ليها schema.
  - الـ references بين الخدمات على `*.Contracts` و`Platform.*.Client` بس.
- **الناقص:**
  - كل الـ schemas على **instance Oracle واحد**، فأي مشكلة في Oracle بتوقع الكل.
  - مشاريع الـ ArchitectureTests بتاعة Sales وInventory (وPayments) فيها `Test1` فاضي بس. يعني مفيش اختبار يمنع حد يعمل reference من Sales لـ `Inventory.Domain` بكرة. Identity وAuthZ عندهم اختبارات حقيقية، فممكن ننسخها.

### C-02 · الـ token في المتصفح
- **صح:** ESLint بيمنع أي ملف غير `tokenStorage.ts` إنه يلمس `localStorage` (سطر 104)، وبيحصر استخدام `tokenStorage` في `httpClient` و`app/auth` (سطر 98).
- **اتعدل:** نفس الـ token بيتبعت للـ SignalR hub كـ query parameter، والـ `/hubs` بتروح من nginx **على Notification على طول** من غير ما تعدّي على الـ BFF. فعندنا خيارين:
  1. **الـ token في الذاكرة بس** (من غير localStorage): ملف واحد، ورخيص. التمن إن مع كل reload للصفحة بيتعمل refresh call، والـ cookie موجودة أصلاً.
  2. **BFF بالـ cookie بس** (الـ token ما يوصلش للمتصفح خالص): بيلمس الـ BFF والـ routing بتاع الـ hub والـ auth في Notification. تكلفته متوسطة.

  ولازم يتضاف CSP في الحالتين، لأن مفيش أي security headers دلوقتي.

### C-03 · الـ generators
- **كان غلط:** قلت إن الـ generators بتنسخ الـ pattern بتاع الـ paging والفورمز. الحقيقة إن `feature/page` بيولّد صفحة فاضية من 12 سطر (عنوان وبس)، من غير API ولا جدول ولا فورم.
- **الصح:** الخطر إن الفريق **ينسخ الصفحات المرجعية** (`CustomersPage` و`WarehousesPage`) لما يبني module جديد. فالمطلوب إن الصفحات المرجعية دي هي اللي تتصلح الأول (B-01 وB-02)، وبعدين ممكن نضيف templates حقيقية للـ list وedit-form في الـ generators.

### C-04 · الـ tenant
مفيش أي مفهوم tenant في الكود، والنظام لمنظمة واحدة. **مقفول**، ومفيش أي إجراء مطلوب.

---

## ترتيب الشغل المقترح

1. **أسبوع 1، قرارات** (قبل أي شاشة جديدة): B-01 وB-02 وB-03 وB-04 وB-05. نكتبها كـ ADRs، ونطبّقها على الصفحات المرجعية (Customers وWarehouses).
2. **الأمان:** A-04، ثم C-02 + CSP.
3. **صحة النظام بأكتر من pod:** A-01 وA-02 وA-05 وA-06، ثم اختبار 2 pods لكل خدمة.
4. **النشر والقياس:** A-09 وA-08 وA-07، وبعدهم الـ load test بـ 5,000 مستخدم.
5. **بعدين:** A-03 وC-01 وB-06.
