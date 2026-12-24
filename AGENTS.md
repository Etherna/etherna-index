# Etherna Index

Etherna Index is the service where content uploaded to [Swarm](https://github.com/ethersphere/bee) is indexed and made accessible to all. It is an **ASP.NET Core application**: it exposes a REST API to publish, search, comment, and moderate videos, a minimal Razor Pages site for admin/moderation, and an async task engine (Hangfire) for background operations like video manifest validation. It uses MongoDB for persistence and Elasticsearch as the full-text search backend.

## Build, run, test

Target framework is **.NET 11** with `TreatWarningsAsErrors=true` and `AnalysisMode=AllEnabledByDefault` (and `Nullable=enable`, `EnableNETAnalyzers=true`) on every project — warnings break the build.

```bash
dotnet restore EthernaIndex.sln
dotnet build EthernaIndex.sln -c Release
dotnet test --solution EthernaIndex.sln -c Release   # runs all xUnit test projects
dotnet test --project test/EthernaIndex.Domain.Tests/EthernaIndex.Domain.Tests.csproj                          # single project
dotnet test --solution EthernaIndex.sln --filter "FullyQualifiedName~VideoTest" --ignore-exit-code 8              # single class
dotnet test --solution EthernaIndex.sln --filter "FullyQualifiedName~VideoTest.Create_Video" --ignore-exit-code 8 # single test
dotnet test --solution EthernaIndex.sln -c Release --coverage --coverage-output-format cobertura                  # coverage, one report per test project
dotnet run  --project src/EthernaIndex             # local dev server, http://localhost:42690 (https: 44357)
```

Frontend assets are bundled by esbuild (JS) plus Dart Sass + Autoprefixer (SCSS), driven by the npm scripts of `src/EthernaIndex/package.json` (no bundler config file). The sources live in `src/EthernaIndex/Static/` (`js/site.js` imports the Bootstrap JavaScript, `scss/site.scss` the Bootstrap Sass and the site styles under `scss/custom/`), and the bundle is written to `wwwroot/dist/`, which `Pages/Shared/_Layout.cshtml` loads: it is not versioned, and it is left out of the Docker context, so an image always bundles its own. The targets of `EthernaIndex.csproj` run npm before the SDK resolves the static web assets, and add the bundle to them by themselves: run on `Build`, after that point, they would leave it out of the first build and of the first publish of a clone, and make a rebuild fail. A plain `dotnet build`, in Debug and in Release, produces a working wwwroot, given Node.js on the path (the `Dockerfile` installs Node 26 in its build stage): `npm ci` runs when `package.json` or `package-lock.json` change, the bundle when a source changes, or when one of its files is missing or was written by something else since (a watch leaves them unminified: `obj/npm-bundle.stamp` marks the last bundle of the build), and `dotnet clean` removes it; a new entry point goes both in the npm scripts and in the `NpmBundleOutput` items. To iterate on JS/SCSS against a running host: `cd src/EthernaIndex && npm run watch` (or `npm run watch-css`). Sass stays on the 1.x line: Dart Sass 2 dropped the global built-in functions (`red()`, ...) that Bootstrap 5.3 uses, and fails on it. `allowScripts` denies the install scripts of esbuild and `@parcel/watcher`: both run from their prebuilt platform packages. No page uses jQuery, which is not bundled.

`nuget.config` adds the `ethernaNuget` feed (https://nuget.etherna.io/v3/index.json, Etherna's own NuGet server) next to nuget.org: the Etherna prerelease packages, like `Etherna.Sdk.Tools.Video` and `EthernaACR`, come from there.

Running the app requires a reachable **MongoDB** instance (`ConnectionStrings`: `IndexDb`, `ServiceSharedDb`, `HangfireDb`, `DataProtectionDb`), **Elasticsearch** (`Elastic:Urls`, used both by the Serilog sink and by the search indexes), the **Etherna SSO server** (`SsoServer:*` settings), and a **Swarm gateway** (`Swarm:GatewayUrl`) — see `src/EthernaIndex/appsettings.Development.json` for dev defaults, plus the `ASPNETCORE_ENVIRONMENT` variable. Outside Development the CORS policy admits only the browser origins listed in `Cors:AllowedOrigins` (`appsettings.Production.json` ships `https://etherna.io` and `https://app.etherna.io`, each entry overridable from the environment as `Cors__AllowedOrigins__<n>`), and the host refuses to start when the list is empty or an entry is not a bare web origin (`scheme://host[:port]`, http or https, no path: a trailing slash would never match a browser's `Origin` header) (`Extensions/CorsPolicyBuilderExtensions`); Development allows any origin. To develop without a real Swarm/Bee node, build the `Debug-Mockup-Swarm` solution configuration: it defines `DEBUG_MOCKUP_SWARM` in `EthernaIndex.Services`, switching `SwarmService` to in-memory mockups (`ISwarmService.SetupNewPublishedVideoManifestMockup`).

Docker: `docker build .` (uses `Dockerfile`, which also runs `dotnet test` as part of the build stage and exposes ports 80/443).

## Architecture

Five-project layered solution, plus five test projects. Root namespace is `Etherna.EthernaIndex[.<Layer>]` and the namespace mirrors the folder path under it.

- **`src/EthernaIndex.Domain`** — Pure domain layer. Aggregates live under `Models/` with the `<Name>Agg/` folder convention: `VideoAgg/` (the `VideoManifest` entity, and `VideoManifestMetadata` with its `VideoSource`, `Thumbnail` and `ImageSource`: what the index keeps of a valid manifest, in one model whatever the schema version of the manifest) and `UserAgg/` (`UserSharedInfo`); the other entities live flat under `Models/` (`Video`, `User`, `Comment`, `VideoVote`, `ManualVideoReview`, `UnsuitableVideoReport`). Base classes: `ModelBase`, `EntityModelBase`. Domain events under `Events/` (`ManifestSuccessfulValidatedEvent`, `VideoModeratedEvent`) are dispatched via `Etherna.DomainEvents`. Exposes only the `IIndexDbContext`/`ISharedDbContext` interfaces — no MongoDB types leak here.
- **`src/EthernaIndex.Persistence`** — Scrinium implementations. `IndexDbContext` (main: videos, manifests, comments, votes, users, reports, reviews) and `SharedDbContext` (user info shared with SSO and the other Etherna services), plus `ModelMaps/` (Index, SsoShared) defining how domain entities serialize. `Repositories/DomainRepository` is a generic repository that dispatches domain events on create/delete. `Serializers/` holds custom BSON `SerializerBase<T>` implementations for SwarmSdk value types (`EthAddress`, `PostageBatchId`, `SwarmAddress`, `SwarmReference`, `SwarmUri`), and `ValidationErrorDocumentSerializer` for the validation errors stored until v0.4.0.
- **`src/EthernaIndex.Services`** — Application services and side effects. `Domain/` holds services that orchestrate domain operations (`UserService`, `VideoService`). `Infrastructure/` holds `SwarmService`, which fetches and parses published video manifests from the Swarm gateway through the SDK's `IVideoManifestService`: the manifest files (root, preview, details) are read whole from the gateway's `bzz` endpoint through the SDK's `IUFileProvider` (registered in `ServiceCollectionExtensions` over the authenticated `ISwarmClient`), and the entries are reached at their path in the manifest, without resolving their references. The `SwarmClient` bounds each call by the class of its operation (`SwarmClientTimeouts`, the SDK defaults: a file read from the gateway fails after 2 minutes without an answer, with `SwarmClientTimeoutException`, a `TimeoutException`), so its `HttpClient` instance has no timeout of its own (`Timeout.InfiniteTimeSpan`, set in the factory of the `ISwarmClient`: the client refuses one shorter than any bound); a failure escaping `VideoManifestValidatorTask` is retried by Hangfire, and the task passes its cancellation token down to the gateway read, so that a shutdown of the host interrupts it and puts the job back in the queue, instead of waiting for the read until the Hangfire shutdown timeout. `EventHandlers/` follows the `On<Event>Then<Action>Handler` convention and is auto-discovered by reflection in `ServiceCollectionExtensions.AddDomainServices` — adding a handler in this namespace registers it automatically. `Tasks/` contains the Hangfire tasks (`VideoManifestValidatorTask`, `RebuildElasticIndexesTask`) and `Queues.cs`. `Options/`/`Settings/` hold configuration objects (`SwarmOptions`, `SsoServerSettings`).
- **`src/EthernaIndex.ElasticSearch`** — Elasticsearch integration (`Elastic.Clients.Elasticsearch`). `IElasticSearchService` indexes, removes, and searches the document models under `Documents/` (`VideoDocument`, `CommentDocument`); index names are prefixed by `ElasticSearchOptions.IndexesPrefix`. Registered in DI via `AddElasticSearchServices`.
- **`src/EthernaIndex`** — ASP.NET Core host (Minimal APIs + Razor Pages). `Program.cs` wires everything: authentication against Etherna SSO, authorization policies, Scrinium (scoped db contexts over singleton engines), Hangfire (Mongo storage), Serilog → Elasticsearch, OpenAPI + Scalar API Reference, CORS, data protection. Areas: `Api` (the minimal API), `Admin` (moderation/admin pages plus the external services diagnostics, gated by `RequireAdministratorRolePolicy`), `Account` (login/logout). Cross-cutting host code is under `Configs/`, `Conventions/`, `Extensions/`.
- **`test/`** — xUnit v3 + Moq: `EthernaIndex.Tests` (web project units such as the API `ExceptionHandler` mapping, the error body `ErrorResults` writes and the authorization of the API routes), `EthernaIndex.Domain.Tests` (aggregate behavior), `EthernaIndex.Persistence.Tests` (model-map deserialization tests pinning each map GUID against a stored BSON document — `IndexDbContextDeserializationTest`, `SharedDbContextDeserializationTest`), `EthernaIndex.Services.Tests` (services and tasks, e.g. `VideoManifestValidatorTaskTest`), `EthernaIndex.ElasticSearch.Tests` (`ElasticSearchService` with a real client, against stand-in nodes listening on loopback).

### API design

The API is built with **Minimal APIs**, not MVC controllers — this is the central pattern to follow when adding endpoints:

- Routes are registered in the static `IndexApiMapper` class and mounted from `Program.ConfigureApplication` via `app.MapIndexApi()`, which builds a `RouteGroupBuilder` on `/api/v0.3` tagged with the `IndexApiMarker` metadata.
- Every route declares who can call it, right after its handler: `.AllowAnonymous()`, or `.RequireAuthorization(<policy>)` with `CommonConsts.UserInteractApiScopePolicy` (the routes acting on behalf of a user) or `CommonConsts.RequireAdministratorRolePolicy`. Minimal APIs have no default: the authorization middleware checks nothing on a route that declares neither, while the OpenAPI document marks every route that is not anonymous as needing OAuth (`ApiMethodNeedsAuthOperationTransformer`). Don't require a policy on the whole group instead: authorization metadata combine, so the administrator routes would ask for the index scope too. `IndexApiMapperTest` runs every route that doesn't allow anonymous through the authorization of the host, and fails on one that admits a call without token, a user with neither the index scope nor the administrator role, or a banned one.
- Every route delegates to the handler interface `IIndexApiHandler`, implemented by the sealed `IndexApiHandler` (registered `AddScoped` in `Program`). Handler methods return `Task<IResult>` and wrap their body in `ExceptionHandler.RunAsync(async () => { … })`, which logs the exception and maps it to the status code (400 argument/format/invalid entity type, 401 unauthorized, 404 not found, 409 duplicated manifest reference or a Mongo `TransientTransactionError` the db context couldn't retry away, 503 Swarm api errors, 500 anything else).
- Every error the handler answers passes through `ErrorResults.GetErrorResult`, which writes the status code with the plain message as a JSON string for body (`"Not found"`, `application/json`): deliberately minimal, and the same in every Etherna service. A route declares every 4xx it can answer, so the OpenAPI document describes them: `Produces<string>(statusCode)` for the ones the handler answers (400, 404, the 401 of a caller who doesn't own the video or the comment, and 409 on the routes that write: a duplicated manifest reference, or a write conflict the db context couldn't retry away), and a plain `Produces(statusCode)` for the ones only the framework answers, with no body: 403 on the routes under an authorization policy, and 401 on the ones whose handler never answers it (the administrator routes, and the user routes that check no owner). The 5xx are never declared: any route can answer them. Never wrap an MVC action result (`ObjectResult`, ...) into `Results.Json`: minimal APIs don't execute it, they serialize it as data (`{"value": ..., "formatters": [], ...}`). The errors the framework answers on its own carry no body: a route or query binding failure (400), the challenge (401) and the refusal (403) of a route that requires authorization, an unknown route (404).
- JSON serialization is centralized in `Program` via `ConfigureHttpJsonOptions` (camelCase + the SwarmSdk JSON converters) — handlers return plain `Results.Json(dto)`/`Results.Ok()` with no per-call serializer options (the old `IndexV03JsonSerializerOptions` was removed; don't reintroduce per-endpoint options).
- DTOs use the `Dto` suffix (`Areas/Api/DtoModels/`), request bodies use the `Input` suffix (`Areas/Api/InputModels/`). A breaking change to an endpoint gets a new numbered DTO/endpoint (`VideoDto` → `Video2Dto`, `VideoCreateInput` → `VideoCreateInput2`); the superseded handler method stays with an `_old`/`_old2` suffix and `.IsDeprecated(...)` route metadata instead of being removed. The deprecated `VideoManifestDto` gives the thumbnail as a dictionary from the width to one address: the first source of each width, where a manifest has more formats at the same one. A field added to a DTO breaks no reader and needs no new one.
- There is a single OpenAPI document, `index03`, filtered to the marker via `MetadataFilterDocumentTransformer<IndexApiMarker>`, served to Scalar (with OAuth2 against SSO). Transformers live in `Configs/OpenApi/`. `ComponentSchemaTransformer` keeps out of the component of a type what the framework takes from the first property using it: the deprecation of an `[Obsolete]` property, and the `null` of a nullable enum, which makes NSwag write an empty class in place of the enum in the client of the Etherna SDK.

### Key cross-cutting points

- **Search flows through Elasticsearch, not MongoDB.** Search endpoints query `IElasticSearchService`; the ES documents are kept in sync with the domain exclusively by event handlers (index on `ManifestSuccessfulValidatedEvent` and comment creation; remove on video deletion/moderation). `RebuildElasticIndexesTask` rebuilds the indexes from MongoDB (triggered by `POST /api/v0.3/search/rebuild`).
- **Manifest validation is asynchronous.** Publishing a video (or hitting `PUT system/validate/…`) enqueues `VideoManifestValidatorTask` on the `METADATA_VIDEO_VALIDATOR` queue; the task fetches the manifest from the Swarm gateway, validates it, records the messages of its errors on failure, and raises `ManifestSuccessfulValidatedEvent` on success. Don't assume a just-created manifest is valid or searchable. A read that fails (content missing from Swarm, or the gateway down: the task can't tell them apart) is retried by the `AutomaticRetry` declared on `IVideoManifestValidatorTask`, `VideoManifestValidatorTask.MaxRetryAttempts` times over about four and a half hours, with the manifest pending (`IsValid` null) meanwhile. The last attempt, recognized from the `RetryCount` parameter of the job through the `PerformContext` that Hangfire gives the task (callers enqueue `null!` in its place), records a pending manifest as failed, with the message that its content can't be retrieved, while a manifest already validated keeps its outcome and the job fails. A malformed document is no failed read: the SDK gives it as validation errors, which fail the validation at once. A new validation replaces the errors of the previous one.
- **A manifest is read with the Etherna SDK, up to schema 3.0.** The SDK refuses a major version it doesn't know (`UnsupportedManifestVersion`) and reads an unknown minor as its major; the task refuses the 1.x on its own. What 3.0 adds is kept as the manifest gives it: the marker of a video not safe for work (`VideoManifestMetadata.IsNsfw`), and for its HLS source, which is the master playlist alone, the variants and the audio renditions the playlist lists (`VideoSource.Variants`, `AudioRenditions`), each with its path and its size, a variant with its quality and its codecs too. They are false and empty for a 2.x, whose HLS video has a source for each stream playlist instead, and for any source that is not HLS. The api gives them with the manifest (`VideoManifest2Dto.IsNsfw`, and `Variants` and `AudioRenditions` of each of its sources, at their address in the manifest as the source itself); the previews of the listings and the Elasticsearch document don't carry the marker, and nothing filters by it.
- **A validation error is its message.** `VideoManifest.ValidationErrors` holds the messages of the errors that failed the last validation: the ones the SDK gives for the manifest, and the ones of the task (a schema before 2.0, a content that can't be retrieved). The api answers them as they are (`ErrorDetailDto.ErrorMessage`) and the admin page lists them; the index keeps no type of the error, and nothing depends on one. Until v0.4.0 an error was a model of its own, stored as a document with the type of the error (`ValidationErrorType` of the SDK) beside the message: `VideoManifestMap` declares the schemas of the manifests stored then as secondary ones, where `ValidationErrorDocumentSerializer` reads each of those documents into its message. Such a manifest is written in the current shape at its next save, and the migration of the dashboard rewrites them all: nothing requires it, since no query or index reads the errors.
- **The metadata of a manifest have one model, and the persistence alone knows the old ones.** `VideoManifestMetadata` is what the index answers with and builds the search documents from, the same for a manifest of any schema version: no code outside `ModelMaps/` tells the versions apart. Until v0.4.0 each manifest version had models of its own (`ManifestV1`, `ManifestV2`), and their documents are still stored: `VideoManifestMap` declares their schema ids as secondary schemas of the current models, with the fallback schemas of the documents that carry no id. A v2 document has the current shape. A v1 one is repaired on read: the reference of a source is its path (an absolute one, where a manifest from v2.0 has paths relative to its root), its type is `mp4`, the dictionary of the thumbnail sources by width becomes their list, and what the v1 model could store as null is read as the value the api answered for it (0 for the size of a source and for the creation time). `VideoSource.Bitrate` is kept for them alone, for the deprecated routes that give it. The stored discriminator of the removed types (`_t`) is ignored, and a document is written in the current shape at its next save: the migration of the dashboard, which `IndexDbContext.DocumentMigrationList` already declares for `videoManifests`, rewrites them all, and nothing requires it.
- **Scrinium change tracking is snapshot based, with no annotations.** Loaded entities are proxies generated at compile time by the Scrinium source generator (shipped with the `Etherna.Scrinium.Core` package referenced by the Domain project): keep every property and method of a model `virtual`, so the proxy can intercept it for lazy loading and change candidate marking. On save, only the members whose serialization differs from the loaded document are written.
- **Db contexts are scoped.** Every consumer must be scoped or transient: a singleton capturing a db context pins it (and its identity map) for the process lifetime, and scope validation is on in every environment, so it throws at resolve. Startup code touching a db context resolves it from a scope (see `ApplicationBuilderExtensions.CreateElasticIndexes`). Entity models are always referenced, never embedded: a member of an entity type must be serialized with a reference serializer in every schema (secondary ones included), or the engine build fails.
- **Reference delete policies replace cascade handlers.** The reference serializer factories in `ModelMaps/Index/` (`VideoMap.ReferenceSerializer`, `VideoManifestMap.ReferenceSerializer`/`PreviewInfoSerializer`) take an explicit `OriginDeleteMode`, declaring what happens to the referencing documents when the referenced video or manifest is deleted through its repository (propagated in background by Scrinium's `DeleteDocDependenciesTask`): comments and votes cascade (`DeleteReferencingDocument`), moderation reports and reviews keep their reference (`KeepReference`), the manifest references of a video are removed (`RemoveReference`). Declare the policy explicitly for every new reference to a deletable entity: the library default (`RemoveReference`) writes `null` into a non-nullable member.
- **Model map IDs are fresh random GUIDs.** Every `AddModelMap<T>("<guid>")` call in `ModelMaps/` needs a brand-new, randomly generated GUID (e.g. `uuidgen`) that collides with no existing map ID anywhere in the solution — never copy, edit, or hand-craft one. The ID permanently identifies that schema version; a collision silently corrupts serialization. When you add or change a map, add a matching deserialization test in `EthernaIndex.Persistence.Tests` that pins the GUID against a sample document.
- **The deserialization tests notice a wrong schema id through the warning of Scrinium.** A stored document names its schema in the `_s` element (`_m` in the older ones). One whose id no schema of its model declares is read all the same: by the fallback schema of the map when it declares one, and otherwise by the active schema (a reference, as its id alone) with a warning, logged once for each model type and id. Whenever that schema reads the shape, the model that comes out is the expected one, so comparing it says nothing about the id. The test classes of `EthernaIndex.Persistence.Tests` therefore build their db context with the logger of `DbContextMockHelper.CreateLoggerMock`, a strict mock with the warnings enabled and no setup to log one: a sample whose id, or the one of a document embedded in it, is not among the schemas of its model fails its test with the message of Scrinium, which names the model type and the id, and so do the samples of a schema whose id changes in its map. What no test notices: the id of a schema no document carries (the ones of the abstract base types, in the maps and in every reference serializer), an id inside an element that is kept as an extra element and not read as a model, and an id read by a fallback schema, which logs nothing: there a wrong id shows only when the fallback reads the document into a different model, and it doesn't for the manifest v1 schema of `VideoSource`, which its fallback reads the same way.
- **Queries and indexes match documents as stored, not as the maps repair them.** A secondary schema's fix function shapes an old document only in memory: `VideoManifestMap` hoists `ManifestReference` out of the `ManifestHash` / `Manifest.Hash` elements of the documents written before v0.3.15, but a filter on `ManifestReference` (the admin manifest pages, `videos/manifest/{reference}`, the validation endpoints) and the unique index on it never see those documents. Renaming a queried or indexed member therefore needs the documents physically on the active schema: `IndexDbContext.DocumentMigrationList` declares the `videoManifests` rewrite, and a migration runs only at the seeding of a new database or on demand from the Scrinium dashboard (`/admin/db`, dry run first), where it also drops the old indexes and builds the current ones. The same rename reached the **denormalized copy** of the manifest inside `videos`: the preview reference schema of `VideoManifestMap` reads the `ManifestHash` element of the summaries written before v0.3.15 with a secondary schema, while the oldest ones (the nested `Manifest.Hash`, before v0.3.12) complete the member from the manifest document at their first read or write. The deprecated schema rewrite (the migration option of the dashboard) is what puts every video document on the current shape.
- **Index definitions are strongly typed.** In `IndexDbContext`/`SharedDbContext` index builders, always select fields with lambda expressions, never magic strings — this keeps compile-time safety against renames.
- **Domain events fire from persistence.** `DomainRepository` dispatches `EntityCreatedEvent`/`EntityDeletedEvent` (plus custom events) on create/delete; handlers in `Services/EventHandlers/` are auto-discovered by reflection — no manual registration.
- **Hangfire queues and tasks.** Queues are declared in `Services/Tasks/Queues.cs` (`DB_MAINTENANCE`, `ELASTIC_SEARCH_MAINTENANCE`, `METADATA_VIDEO_VALIDATOR`) and pinned in `Program.AddHangfireServer` alongside `"default"`. The Hangfire **server is not started in Staging** (see the `!env.IsStaging()` guard). There are no recurring jobs: all tasks are enqueued on demand via `IBackgroundJobClient`. A job is stored with the signature of its method: changing the parameters of a `RunAsync` makes the jobs still queued or waiting for a retry fail at load, so the deploy must find the queue empty, or enqueue them again. Dashboards: Hangfire at `/admin/hangfire`, Scrinium at `/admin/db` (both admin-gated).
- **Hangfire tasks get their own db scope and execution contexts.** Each job runs in its own DI scope (a fresh db context: no stale models shared across jobs) with an async-local execution context opened by the Scrinium Hangfire filter, plus the one of the Etherna.DomainEvents library opened by `Configs/Hangfire/DomainEventsExecutionContextFilter` (its event dispatcher throws `ExecutionContextNotFoundException` without it, and a job inherits none from a request), so there is nothing to open by hand in a task. A task cursoring over a whole collection opens a transient models scope per cursor batch (`dbContext.StartTransientModelsScope()`, see the Elastic reindex tasks): the batch and what it preloads are evicted at the scope end, so the identity map doesn't grow with the collection, while the models stay tracked for the explicit preloads (the no-cache serializer modifier would break them: no-cache models never merge a load).
- **Implicit lazy loads throw.** Both db contexts run with `ImplicitLazyLoad = ReactionMode.Throw` (`Program.cs`): reading a member a summary doesn't carry throws `ScriniumLazyLoadingException` instead of querying silently. The denial covers the reads: a write completing a summary it has to persist always loads, and fails when the origin document is missing. Summaries carry: `User` references only `SharedInfoId`; `Video` references nothing; `Video.LastValidManifest` carries `IsValid`, `ManifestReference`, `CreationDateTime`; `Video.VideoManifests` items and `UnsuitableVideoReport.VideoManifest` only the id. Before reading anything else, preload explicitly with `dbContext.LoadValuesAsync(models, m => m.Member, ...)` (one `$in` query per repository): the API handler helpers `LoadLastValidManifestsAsync`/`LoadVideoManifestsAsync`, `ElasticSearchService.AddVideoAsync` and `VideoManifestValidatorTask` show the pattern. The `Video` aggregate methods `AddManifest`, `FailedManifestValidation` and `SucceededManifestValidation` read `ManifestReference`, `IsValid` and `CreationDateTime` of every `VideoManifests` item: preload them before calling those methods on a loaded video.
- **The admin panel reports the external services the index calls.** `/admin/services` (`Areas/Admin/Pages/Services/`) shows, for the SSO server and the Etherna Gateway, the configured address, whether it answers and whether the index is accepted as an authenticated client: `Areas/Admin/Services/ExternalServiceChecker` probes the SSO discovery document and asks it for a client credentials token, and probes the gateway health endpoint and reads back the credit of the paying account through the authenticated `CommonConsts.GatewayHttpClientName` client. Every probe is live, with a 10 seconds timeout, so the page tells the state now and never that of a cached answer; the page re-runs them while it is open, every 30 seconds by default. A `404` on the gateway api is reported as such, because it is what an address pointing at a bare bee node answers.
- **Authentication uses a policy scheme** (`CommonConsts.UserAuthenticationPolicyScheme`): requests with `Authorization: Bearer …` go to JWT bearer (authority = SSO, audience `userApi`); otherwise fall back to the Identity cookie + OpenID Connect against Etherna SSO. The default policy adds `DenyBannedAuthorizationRequirement`; API endpoints that act on behalf of a user require `UserInteractApiScopePolicy` (the JWT scheme alone, so a cookie session is refused there, the `EthernaScopes.UserApiIndex` scope claim, and the same requirement on the ban). The policies and the handlers of their requirements are registered by `Extensions/ServiceCollectionExtensions.AddIndexAuthorization`.
- **User data is split across two databases**: the index-specific `User` entity (IndexDb) references `UserSharedInfo` (Ether address, ban state — ServiceSharedDb, shared with SSO). Resolve both together via `IUserService.FindUserAsync`. For an address unknown to the shared users the `Find…` methods of `IUserService` throw `KeyNotFoundException` (404 on the API) and the `TryFind…` ones return null: the not found case is decided on the query result, never by catching the driver's exceptions. A route that admits anonymous calls and reads its caller only to add something of theirs (the vote, on the routes that find a video) resolves it with `TryFindUserAsync`: a token whose address no user has gets there the answer of an anonymous call, while the routes under a policy refuse it with 403, because the requirement on the ban finds no user. `SharedDbContext` is registered read-only (`IsReadOnly`): the SSO owns that database, its indexes, seeding and migrations, and any write from the Index throws `UnauthorizedAccessException`. It logs with a logger of its own, like `IndexDbContext`: a db context built without one drops what Scrinium logs for it, the warning about a document the SSO stored under a schema id the index doesn't declare included.
- **Log events carrying a Mongo driver exception are filtered before Elasticsearch.** `Program.ConfigureLogging` enriches every event with its destructured exception through `Extensions/LoggerEnrichmentConfigurationExtensions.WithIndexExceptionDetails`, whose `Configs/Logging/MongoExceptionPropertyFilter` keeps only the scalar properties the driver declares on its exceptions (codes, names, messages, flags, error labels), outer or inner, from either copy of the driver the process loads (the Etherna fork Scrinium uses and the official `MongoDB.Driver` Hangfire.Mongo uses: the Hangfire storage failures are logged with the official driver's exceptions, which a filter knowing the fork's `MongoException` alone lets through whole), and drops its object graphs (`Command`, `Result`, `Query`, `WriteError`, `ConnectionId`, ...): destructured by reflection they expand into hundreds of nested fields that clash with the stream mapping, and Elasticsearch 9 then answers 201 while redirecting the event to the failure store `logs-ethernaindex-<env>::failures`, invisible in the main stream and to the sink. The sink's own failures (transport errors, hard rejections) reach Serilog's self log, enabled on the console.
- **The container checks its liveness on `/livez`.** `Program` registers the health checks service with no check and maps `/livez` bound to the `localhost` host (`RequireHost`): it answers 200 as long as the request pipeline does, and depends on nothing else, so that an outage of the db, of Elasticsearch or of the gateway never restarts a running replica; through any other host it answers 404. Don't register a check there: the state of the external services belongs to `/admin/services`. `AllowedHosts` must admit `localhost` in every environment (`*` in `appsettings.json`), or the host filtering answers 400 before the routing and the container restarts in a loop: `LivenessCheckTest` pins it on the production configuration. The final stage of the `Dockerfile` installs `curl`, missing in the runtime image, and declares the `HEALTHCHECK` on `http://localhost:80/livez`: a deployment where the index doesn't listen on http port 80 overrides the `test` of the check. Kestrel listens only once `Program` has seeded the db contexts and created the Elasticsearch indexes: a start that takes more than about two minutes (the 60 seconds of start period, then 3 failed checks) turns the container unhealthy.
- **The startup waits for Elasticsearch twice, each time within a bound.** Before Kestrel listens, `Program` calls Elasticsearch from the constructor of the Serilog sink, which registers the templates of the log stream, and from `CreateElasticIndexes`. The transport gives a request 10 minutes by default (`RequestConfiguration.DefaultRequestTimeout`), the ping it sends to a node before its first use included (its `PingTimeout` doesn't bound the http call), and it stops trying the other nodes once the max retry timeout is over, which is the request timeout itself when not set: a node that accepts the connection and never answers held the start for that long, with the other nodes healthy. Both calls therefore set a request timeout of 10 seconds and a max retry timeout of as many times as the nodes, so that each node gets its attempt: `Program.LogSinkRequestTimeout` on the transport of the sink, which bounds the exports of the log events too, and `ElasticSearchService.IndexCreationRequestTimeout` on the index creation alone, so that the searches and the reindex tasks keep the default. `CreateIndexesAsync` takes an index that already exists as created and throws on any other failure, so the reindex tasks fail instead of going on without the index; `CreateElasticIndexes` logs it as an error, with the message of the transport alone (for the exception of a call that timed out, the enricher of the exception details writes hundreds of lines on the self log), and the host starts without the indexes: the search alone needs them. With every node hung the start takes about 70 seconds more, 40 in the sink and 30 in the creation with three nodes; with nodes that refuse the connection, or whose name doesn't resolve, it takes no longer than usual.
- **Swarm types use the SwarmSdk libraries** (`Etherna.SwarmSdk`): `SwarmReference`, `SwarmAddress`, `SwarmUri`, `EthAddress`, `PostageBatchId` are value types serialized via the custom BSON serializers in `Persistence/Serializers/` and the JSON converters wired in `Program.ConfigureHttpJsonOptions`.

## Issue tracker

Bugs and features are tracked in Jira project **EID** (https://etherna.atlassian.net/projects/EID). Branch names follow `feature/EID-<id>-<slug>` / `improve/EID-<id>-<slug>` / `fix/EID-<id>-<slug>` — match this when creating branches. Release hotfixes use `hotfix/<version>` (e.g. `hotfix/0.3.16`); `dev` is the integration branch, `main` is production.

# Coding Style

## General Principles

- Keep commits clean: only include changes strictly necessary for the task at hand.
- A security fix keeps its commit message and PR title neutral: the Jira key and what changes, never the vulnerability. The write-up stays in the Jira work item, hidden until the fixed version is released; outside reporters are directed to [SECURITY.md](SECURITY.md).
- Never reference AI agents or assistants in commits or code — no agent names, no `Co-Authored-By` agent trailers, no "generated/assisted by" notes. Commit messages and code must read as the team's own work.
- Exceptions to these conventions are accepted when strictly necessary or when they significantly improve code quality. Justify with a comment where needed.
- All elements (usings, properties, methods, fields, enum members, etc.) are always alphabetically ordered within their respective sections.
- Prefer primary constructors whenever possible — not limited to DI services. A parameter needing a light transformation still qualifies: capture it and derive a field. Fall back to a classic constructor only when the body needs real logic that can't be expressed as a field initializer.
- Keep code clean: remove unused variables, dead code, and redundant imports.
- Don't extract a private helper method for logic used in a single place — inline it. Reserve helpers for code shared by two or more call sites (or when extraction materially clarifies an otherwise long, complex method). The model maps are the exception: in `ModelMaps/` every declaration stays inline in the schema it belongs to (schema initializers, member serializers, fix functions), even when several schemas repeat it.
- Every source file starts with the standard AGPL-3.0 copyright header (`// Copyright 2021-present Etherna SA` … see any existing file).

## Naming

- **Classes/Structs**: PascalCase (`Video`, `Comment`, `VideoManifest`, `VideoManifestMetadata`)
- **Interfaces**: `I` prefix (`IVideoService`, `IElasticSearchService`, `IIndexDbContext`)
- **Async methods**: always `Async` suffix (`DeleteVideoAsync`, `ModerateUnsuitableVideoAsync`)
- **Properties**: PascalCase, boolean `Is` prefix (`IsValid`, `IsFrozen`, `IsEditable`)
- **Private fields**: `_camelCase` only when backing a same-named property; otherwise plain `camelCase`
- **Primary constructor parameters**: `camelCase` without underscore
- **Constants**: PascalCase (`MaxEditHistory`, `MaxLength`, `RemovedByAuthorReplaceText`), except the all-caps underscore style used for Hangfire queue names (`DB_MAINTENANCE`)
- **Enums**: PascalCase type and members (`VoteValue.Up`, `VoteValue.Down`)
- **Namespaces**: `Etherna.EthernaIndex.<Layer>.<Feature>` (e.g. `Etherna.EthernaIndex.Domain.Models.VideoAgg`)
- **DTOs**: `Dto` suffix (`ImageDto`, `ErrorDetailDto`); **API input models**: `Input` suffix (`VideoCreateInput`)
- **Custom exceptions**: `Exception` suffix (`DuplicatedManifestReferenceException`)
- **Event handlers**: `On<Event>Then<Action>Handler`
- **Hangfire tasks**: `<Name>Task` implementing `I<Name>Task`
- **Aggregate folders**: `<Name>Agg` suffix (`VideoAgg/`, `UserAgg/`)

## Code Organization

- One class per file, filename matches class name
- Namespace mirrors folder structure exactly
- Block-scoped namespaces: `namespace X { ... }` — NOT file-scoped
- Using directives before the namespace block (never inside it), always alphabetically ordered and kept to the minimum necessary
- No global usings

## Comments

Principal comments (generally multiline, important):
```csharp
// Capital start, ending period.
// Continued on next line if needed.
```

Secondary/separator comments:
```csharp
//no space, no capital, no ending period
```

## Member Ordering Within a Class

Use principal-style section comments:

```csharp
// Consts.
// Fields.
// Constructors and dispose.
// Properties.
// Methods.
// Helpers.
```

## Class Design

- `internal sealed` for service implementations and event handlers
- Primary constructors everywhere the constructor is a simple assignment
- Reflection-discovered types (event handlers, model-map collectors) are matched by namespace — keep them in the expected namespace

### Domain Entity Classes

- `public abstract` for base classes (`ModelBase`, `EntityModelBase`)
- `virtual` on all properties and methods for Scrinium proxy support (lazy loading and change tracking), except members living in memory only (`EntityModelBase.Events`): those stay non-virtual, so reading them on a summary never triggers a load
- Use `public set` by default; use `protected set` only when the property requires validation or invariant enforcement
- Protected parameterless constructor for ORM:
  ```csharp
  #pragma warning disable CS8618
  protected EntityName() { }
  #pragma warning restore CS8618
  ```
- Collection encapsulation with backing fields
- `null!` and `default!` for ORM-initialized properties: `public virtual string Name { get; protected set; } = null!;`
- Collection expressions for nullable collection setters: `[..value ?? []]`

## Async Patterns

- Always suffix with `Async`
- `CancellationToken cancellationToken = default` as optional last parameter
- No `ConfigureAwait(false)` — ASP.NET Core app

## Null Handling

- Nullable reference types enabled
- `ArgumentNullException.ThrowIfNull()` or `?? throw new ArgumentNullException(nameof(param))`
- `is null` / `is not null` patterns
- Prefer `null` over `default` wherever the type admits it: optional parameter defaults, late-init member initializers (`= null!`, not `= default!`), returns and assignments. Keep `default` only where `null` can't apply: non-nullable value types (e.g. `CancellationToken cancellationToken = default`) and unconstrained generic type parameters.

## Formatting

- Allman braces, 4-space indentation
- Expression-bodied members for computed properties and simple helpers:
  ```csharp
  public bool IsLockedOutNow => LockoutEnabled && LockoutEnd >= DateTimeOffset.UtcNow;
  private void UpdateLastValidManifest() =>
      _lastValidManifest = VideoManifests
          .Where(i => i.IsValid == true)
          .OrderByDescending(i => i.CreationDateTime)
          .FirstOrDefault();
  ```
- LINQ method chains aligned, one operation per line
- Blank line between member sections

## C# Language Features

- Pattern matching: type, null, and property patterns
- Primary constructors everywhere applicable
- Collection expressions: `[]`, `[..spread]`
- Prefer collection expressions over constructors to initialize any collection: `[]` not `new()`, `["a", "b"]` not `new List<string> { "a", "b" }`. Use a constructor only when a collection expression can't express the intent (e.g. presizing capacity with `new List<T>(capacity)`).
- Target-typed `new()` for non-collection types when the type is clear from context
- Lock fields: prefer the dedicated `System.Threading.Lock` type (.NET 9+) over a plain `object` — more expressive, and the compiler enforces correct `lock` usage on it.

## LINQ

- Method syntax preferred
- Query syntax only for reflection-based type discovery (e.g. model maps)
- Async LINQ via Scrinium: `FindAsync`, `QueryElementsAsync`

## Dependency Injection

- Constructor injection exclusively
- Reflection-based event handler discovery
- `AddScoped` for services, `AddSingleton` for stateless
- Hangfire task queue attributes: `[Queue(Queues.ELASTIC_SEARCH_MAINTENANCE)]`

## Testing (xUnit v3 + Moq)

- Test naming: `[MethodName]_[Scenario]` or descriptive (`EditCommentShouldAddHistory`)
- AAA with section comments: `// Arrange.`, `// Action.`, `// Assert.`
- Helper methods for test setup: `CreateManifest(reference, valid)`
- Moq: `new Mock<User>()`, `Setup/Returns` chains
- When adding or changing a `ModelMap`, add a deserialization test that pins the new map GUID against a representative stored document (see `IndexDbContextDeserializationTest`). A test class that builds a db context gives it the logger of `DbContextMockHelper.CreateLoggerMock`: with any other, a sample with a wrong schema id is read all the same and the test passes
- The tests run on xUnit v3 and Microsoft.Testing.Platform (MTP): `global.json` opts `dotnet test` into MTP (`"test": {"runner": "Microsoft.Testing.Platform"}`, no SDK pin), and the test projects are executables (`<OutputType>Exe</OutputType>`) referencing `xunit.v3` and `Microsoft.Testing.Extensions.CodeCoverage`. `dotnet test` takes the solution or the project by option (`--solution`, `--project`): the positional form is refused. A module where no test ran exits with code 8, so a filter over the whole solution adds `--ignore-exit-code 8` (or targets the project holding the class); a failed test exits with 2, which fails the `Dockerfile` build. `--filter` keeps the VSTest syntax, and xUnit adds its own (`--filter-class`, `--filter-method`, `--filter-namespace`); coverage is `--coverage --coverage-output-format cobertura`, one report per test project in its `TestResults` (or `--results-directory`). No VSTest package is referenced (`Microsoft.NET.Test.Sdk`, `xunit.runner.visualstudio`): IDEs and tools run the tests through MTP too. A call that takes a `CancellationToken` gets `TestContext.Current.CancellationToken` (the analyzer rule `xUnit1051` is an error with `TreatWarningsAsErrors`).
