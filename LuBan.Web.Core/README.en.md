[中文](README.md) | English

# LuBan.Web.Core

> **Author**: yswenli | **Contact**: yswenli@outlook.com | **Repository**: [https://github.com/yswenli/luban-framework](https://github.com/yswenli/luban-framework)

> **Launch enterprise-grade API services with a single line of code — SAEA.Mvc host, JWT, Swagger, multi-tenancy and approval flow all built-in.**

---

**Related Projects**: [LuBan.Framework](../README.md) | [LuBan.Common](../LuBan.Common/README.md) | [LuBan.Logging](../LuBan.Logging/README.md) | [LuBan.Orm](../LuBan.Orm/README.md) | [LuBan.Redis](../LuBan.Redis/README.md) | [LuBan.Service](../LuBan.Service/README.md) | [LuBan.EventBus](../LuBan.EventBus/README.md) | [LuBan.ApprovalFlow](../LuBan.ApprovalFlow/README.md) | [LuBan.Wechat](../LuBan.Wechat/README.md) | [LuBan.AIAgent](../LuBan.AIAgent/README.md) | [LuBan.AIFlow](../LuBan.AIFlow/README.md)

---

## Why Choose LuBan.Web.Core?

Are you tired of repeatedly configuring JWT authentication, Swagger grouping, global exception handling, unified response formats, and multi-tenant database routing for every new project?  
LuBan.Web.Core wraps all this tedious work into a single startup line, letting you focus on business logic.

---

## Quick Preview

```csharp
// Program.cs — Start a complete API service in just two lines
WebApp.RunWebHost(args);

// Or asynchronously
await WebApp.RunWebHostAsync(args);
```

That simple. The framework automatically reads the `HostingOptions` configuration from `appsettings.json`, creates a SAEA.Mvc `SAEAMvcApplication`, and completes DI registration, middleware pipeline setup, database initialization, background job startup, and all other tasks. SignalR has been removed; real-time push uses SSE.

---

## Tech Stack & Dependencies

| Category | Component | Description |
|----------|-----------|-------------|
| Runtime | .NET 10.0 | SAEA.Mvc self-hosted HTTP host (no ASP.NET Core host/Kestrel) |
| Host Adapter | SAEA.Mvc + LuBan.Web.Core.Utils | References `SAEA.Mvc` directly through a cross-repository project reference; `SaeaContext`/`SaeaResultExtensions` live in `LuBan.Web.Core/Utils` |
| API Docs | Swashbuckle.AspNetCore 10.3.1 | Used only for OpenAPI metadata generation and embedded Swagger UI assets; `Swashbuckle.AspNetCore.Newtonsoft` has been removed (JSON uses STJ) |
| Cache | LuBan.Redis | Redis distributed cache & locks |
| System Service | Microsoft.Extensions.Hosting.Systemd / Microsoft.Extensions.Hosting.WindowsServices | Packages retained; the SAEA host does not call `UseWindowsService`/`UseSystemd` automatically |
| Approval Flow | LuBan.ApprovalFlow | Built-in approval flow engine |
| Report Export | LuBan.Reporting | Excel/CSV export |
| Cloud Storage | LuBan.CloudStorage | Object storage integration |
| Logging | LuBan.Logging | File logging provider built on Microsoft.Extensions.Logging, 100MB size / cross-day rolling |
| Common Foundation | LuBan.Common | Unified response (`Result` / `Success` / `Fail`), paging, crypto helpers and general utilities |
| Data Access | LuBan.Orm | Entity and repository base classes that `DbRepository<TEntity>` derives from |
| Background Jobs | LuBan.Service | Job hosting, configuration and logs (server-side backing for `JobsController`) |
| AI Agent | LuBan.AIAgent | Connector abstractions and generic external MCP integration |
| Speech | LuBan.Speech | Speech recognition / synthesis |

---

## Installation

```bash
dotnet add package LuBan.Web.Core
```

> **Building from source and packaging**: `LuBan.Web.Core` references `SAEA.Mvc` (`netstandard2.0`) from the sibling `SAEA` repository through the cross-repository project reference `..\..\..\SAEA\Src\SAEA.MVC\SAEA.MVC.csproj`, so building `LuBan.Web.Core` from source requires a sibling `SAEA` checkout. The former standalone adapter project has been removed and `SaeaContext`/`SaeaResultExtensions` now live in `LuBan.Web.Core/Utils` (namespace `LuBan.Web.Core.Utils`); `LuBan.Orm` still references `SAEA.Mvc` with `PrivateAssets="all"`. The `LuBan.Web.Core` package emits a dependency on `SAEA.Mvc`, so the packaging/publishing story for `SAEA.Mvc` must be settled before publishing or consuming NuGet packages.
>
> **Test project**: Shared MSTest regression tests live in `LuBan.Web.Core.Tests` (the former adapter tests were migrated and expanded with lazy streaming, Range/HEAD, logging and merged-type cases). Run `dotnet test LuBan.Web.Core.Tests/LuBan.Web.Core.Tests.csproj -c Release`.

---

## Configuration

Add core configuration in `appsettings.json`:

```json
{
  "HostingOptions": {
    "ServiceName": "MyAPIService",
    "Domain": "https://api.example.com",
    "EnableRedisCache": true,
    "EnableBackgroundJob": true,
    "EnableHealthCheck": true,
    "EnableVideoThumbnail": false,
    "AppOptions": {
      "Urls": [ "http://0.0.0.0:5000" ],
      "StartPath": "/swagger"
    },
    "NacosConfig": {
      "ServerAddresses": [ "http://nacos:8848" ],
      "Namespace": "production"
    }
  }
}
```

### LuBan Agent Integration

The standard startup chain (`WebApp.RunWebHost`) tries to register LuBan Agent automatically. Configuration is resolved in this order:

1. the `db_config` record with `Code = sys-luban-framework:aiagent`, whose `Value` is a JSON object shaped like the `LuBanAgent` section;
2. when that record is absent, the host configuration (`LuBanAgent` section in `appsettings.json`, environment variables);
3. neither present, or present but incomplete/invalid → **the agent stays disabled**, the web app still starts, and one yellow reason line is printed to the console.

```json
{
  "LuBanAgent": {
    // absolute path, or a path relative to the site content root (ContentRootPath)
    "WorkspaceRoot": ".",
    // optional; defaults to the first entry of Models
    "DefaultModel": "deepseek:deepseek-chat",
    "Models": [
      {
        "Provider": "deepseek",
        "Model": "deepseek-chat",
        "ApiKey": "sk-***",
        // optional, but only safe when the provider has a built-in endpoint (deepseek/openai/kimi/ollama, ...);
        // self-hosted gateways, proxies and providers outside the built-in table must set it explicitly,
        // otherwise the SDK falls back to the OpenAI default endpoint
        "BaseUrl": "https://api.deepseek.com/v1/"
      }
    ]
  }
}
```

Validation:

- `Models` is an array. Each entry needs a non-empty `Provider` (case-insensitive; providers outside the built-in table are allowed as custom providers) and non-empty `Model` / `ApiKey`; `BaseUrl`, when supplied, must be a valid http(s) URL.
- **Built-in providers may omit `BaseUrl`**; the built-in endpoint is then used (see `ProviderDefaults`). Built-in providers that have no built-in endpoint (`azure` / `claude` / `gemini`) get a null `Endpoint`, so the OpenAI SDK falls back to `https://api.openai.com/v1/` and a `ChatClientFactoryWarning` is emitted.
- **Providers outside the built-in table (self-hosted gateways, proxies, vendors not listed) must set `BaseUrl` explicitly**, for example `"Provider": "internal-llm"` with `"BaseUrl": "http://10.10.0.147:11689/v1"`. Without it the agent is reported as disabled at startup instead of silently hitting the OpenAI default endpoint.
- The same provider may appear multiple times for different models, but every entry must share the same `ApiKey` / `BaseUrl`; otherwise that provider is not registered.
- `DefaultModel` is optional (defaults to the first entry). When present it must be `provider:model` and match an entry in `Models`.
- `WorkspaceRoot` accepts absolute or relative paths. A relative value is resolved against the site `ContentRootPath`; non-web hosts (for example unit tests) fall back to the program directory.
  Note that **on Windows a value starting with `/` counts as absolute** (`/aiagent` → the current drive root, e.g. `D:\aiagent`); use `aiagent` or `./aiagent` to keep it inside the site.

> Upgrade note: the legacy flat object form (`"Models": { "Provider": ... }`) is no longer supported — convert it to an array.

To disable: remove the `LuBanAgent` section and leave no `db_config` record (there is no half-on switch). A failing agent initialization degrades to "disabled" and never prevents the web app from starting.

---

## Feature Overview

### Startup Entry Points

| API | Description |
|-----|-------------|
| `WebApp.RunWebHost(args)` | Start web service synchronously (creates `SAEAMvcApplication` internally) |
| `WebApp.RunWebHostAsync(args)` | Start web service asynchronously |
| `WebApp.HostingOptions` | Get global configuration |
| `WebApp.HttpContext` | Statically get current SAEA request context (`SAEA.MVC.Hosting.HttpContext`) |
| `WebApp.WebHostEnvironment` | Get SAEA host environment (`HostEnvironment`) |
| `WebApp.User` | Statically get current JWT user |
| `WebApp.ServiceCache` | Get cache service instance |
| `WebApp.RootPath` | Site root directory path |
| `WebApp.GetPhysicalPath(...)` | Get physical file path |

### Controller Inheritance Hierarchy

The framework provides 6 base controller classes covering different access scenarios:

```
BaseApiController       — JWT auth, route api/, Swagger group default
├── BaseAdminController — Admin, route api/admin/, group admin, role authorization required
├── BaseMobileController— Mobile, route api/mobile/, group mobile
├── BaseInternalController — Internal API, route api/internal/, group internal
└── BaseOpenController  — Open API, route api/open/, group open, anonymous + anti-replay + OpenAPI token

BaseWebController       — Cookie auth, admin web pages
```

### Authentication & Authorization

- **JWT Authentication**: `JwtConfigureService` auto-configuration, `SessionUser` to get current user
- **Role Access Control**: `[ForbiddenAccess]` restricts admin, `[AllowAccess]` allows mobile/internal
- **Open API Authentication**: `[OpenApiAccess]` refresh/access token-based open API authentication
- **Internal Service API Authentication**: `[InternalApiAccess]` only requires Bearer {RefreshToken} for internal service-to-service calls, no need for full AccessToken flow
- **Cookie Web Authentication**: `[WebLoginAuth]` for admin web pages

### Unified Response Format

All APIs return a unified structure (automatically wrapped by `ApiResultConvertionAttribute`):

```json
{
  "code": 200,
  "type": "Success",
  "message": "OK",
  "result": { ... },
  "time": "2026-10-30 16:00:00"
}
```

- `type` is `Success` or `Fail`; `message` is `OK` on success.
- `time` is a **string** in `yyyy-MM-dd HH:mm:ss` format (serialized by `DateTimeJsonConverter`).
- `extras` defaults to `null` and null fields are skipped during serialization, so it usually **does not appear** and may be omitted.

### Core Middleware & Filters

| Component | Description |
|-----------|-------------|
| `ErrorHandlingMiddleware` | Global exception handling, unified error response |
| `OnlineUserMiddleware` | Online user statistics and management |
| `AraParameterFilterAttribute` | Anti-replay attack (timestamp + signature) |
| `DistributedLockAttribute` | Redis distributed lock, prevents concurrent duplicate operations; constructor `(lockName, variableType, variableName, timeout=10000ms, maxRetries=5, dbIndex=0)`, where the variable segment is appended to the lock key by `EnumVariableType` (`Query`/`Form`/`Route`/`Header`/`Cookie` read `VariableName`; `ContextUser` uses the current user ID) |
| `OutputCacheAttribute` | API output caching |
| `CacheableAttribute` | Declarative caching |
| `CacheClearAttribute` | Cache clearing |
| `IPWhiteListFilterAttribute` | IP whitelist filtering |
| `DataScopePermissionFilter` | Data permissions (self/department/organization/all); a **static helper class**, not a filter attribute, used to build and validate the data-scope predicate |
| `IgnoreDataScopePermissionAttribute` | Skips data-scope validation on a class or method |
| `InputArgsValidateActionFilterAttribute` | Automatic input validation |

### Multi-Tenant Database

`DbRepository<TEntity>` automatically parses tenant ID from JWT and routes to the corresponding database:

```csharp
// Automatically selects database connection based on current user's tenant
var repo = new DbRepository<SysUser>();
var users = await repo.GetListAsync();

// Switch entity repository
var userRepo = repo.Change<SysRole>();
```

### Swagger Grouped Documentation

Automatically generates 5 API documentation groups: `default`, `admin`, `mobile`, `internal`, `open`, with Markdown export and JS SDK generation support.

- `/swagger`: self-hosted UI page (serves custom HTML and CSS/JS/images embedded in the Swashbuckle UI assembly, with a group selector; `/swagger/zh_CN.js` is a placeholder script because the repository ships no Chinese script resource).
- `/swagger/{group}/swagger.json`: OpenAPI document; `v1` maps to `default`, unknown groups return 404.
- `/swagger-resources`: `CommonController.SwaggerGroups`, requires a super-administrator login.
- `/download?documents=<group>`, `/jssdk?documents=<group>`: Markdown document and JS SDK generated by `SwaggerController`.

### Other Capabilities

- **Background Jobs**: `JobsController` + `JobServiceLoader` manage scheduled tasks, with runtime dynamic Cron expression updates
- **Health Checks**: `HealthCheckService` supports WeCom robot alerts
- **SSE Streaming**: `SseStream` server-side push; `SseEventWriter` / `SseEventPump` write named event frames (`event: <name>` + single-line JSON `data:`) with idle comment heartbeats and reuse the LuBan-configured `MvcJson.Options` for serialization
- **Agent Session Ownership**: `WebAgentSessionRegistry` (`LuBan.Web.Core.AIAgent`) keeps each signed-in user's "last session" and validates ownership, so the process-wide pointer of the singleton `ISessionManager` is not overwritten across users
- **File Upload/Download**: `UploadFileUtil` / `DownloadFileUtil` / `SaeaResultExtensions` (all in `LuBan.Web.Core/Utils`) / `ExtraFileController`
- **Graphic Captcha**: Built-in captcha generation
- **API Stress Testing**: `CommonController.StressTest`
- **System Service Deployment**: The `Microsoft.Extensions.Hosting.WindowsServices`/`Systemd` packages are retained, but the SAEA host does not wire them automatically and requires custom extension

### Background Job Cron Management

`JobsController` exposes the following endpoints (**all `[HttpPost]`**) for querying and dynamically updating job configuration at runtime:

| Method | Endpoint | Description |
|--------|----------|-------------|
| POST | `api/admin/Jobs/GetJobCron?name=xxx` | Query a job's Cron expression |
| POST | `api/admin/Jobs/GetJobNextOccurrence?name=xxx` | Query a job's next execution time |
| POST | `api/admin/Jobs/GetJobConfigs` | Query all job configurations |
| POST | `api/admin/Jobs/UpdateJobConfig?name=xxx&cron=...&isEnabled=...&remark=...` | Update job configuration: a Cron change takes effect immediately, an `isEnabled` change starts/stops the job |

All parameters bind from query string or form (`UpdateJobConfig(name, cron, isEnabled, remark)`, the last three optional).

Cron expressions use the 6-segment seconds format (`seconds minutes hours day month weekday`), parsed by [Cronos](https://www.nuget.org/packages/Cronos/).

---

## SAEA.Mvc Host, Swagger and Known Limitations

### Host and Startup

- `WebApp.RunWebHost(args)` creates the SAEA.Mvc `SAEAMvcApplication` through `ServiceHost`; the ASP.NET Core minimal host, Kestrel, `AddControllers`, `UseEndpoints`, `UseAuthentication` and SignalR are no longer used.
- Listening address precedence: command-line `--urls` (`;`/`,` separated, multiple addresses supported) > `HostingOptions.AppOptions.Urls`; `OpenUrl` is the last address.
- **HTTPS and certificates**: `https://` addresses enable TLS through SAEA `UseSsl` before `Start`; `http://` and `https://` cannot be mixed (SAEA `UseSsl` applies to every listening port, so a mixed configuration throws `NotSupportedException` at startup). Certificates resolve in order: 1) `Kestrel:Certificates:Default:Path` (optional `Password`; relative paths resolve against the content root; environment variables `Kestrel__Certificates__Default__Path` / `Kestrel__Certificates__Default__Password` and command-line configuration are also supported); if a path is configured but the file is missing or cannot be loaded, startup throws a clear exception without falling back; 2) the newest valid current-user certificate store entry with a private key and subject `CN=localhost` (ASP.NET Core HTTPS development certificate; generate and trust with `dotnet dev-certs https --trust` to avoid browser warnings); 3) if neither exists, startup fails instead of silently serving plaintext on an `https://` port. TLS 1.2 is currently pinned: SAEA's TLS 1.3 RSA certificate signature scheme is rejected by modern clients and will be re-enabled once fixed upstream.
- The content root is the current working directory; static files still come from `wwwroot` and `HostingOptions.AppOptions.StaticPaths`. The request body limit maps `HostingOptions.AppOptions.MaxRequestSize` to `SAEAMvcApplicationConfig.MaxRequestBodySize` (values above `int.MaxValue` are clamped).
- Host environment: `SAEAMvcApplicationConfig.EnvironmentName` is determined only by the `--environment <value>` argument (highest precedence) and `SAEA_ENVIRONMENT`/`DOTNET_ENVIRONMENT`/`ASPNETCORE_ENVIRONMENT`, falling back to `Production`; `HostingOptions:Environment` (the business environment marker) no longer selects `appsettings.{env}.json`. Default startup loads only `appsettings.json`, while an explicit `--environment dev` still loads `appsettings.dev.json`. `EnvironmentUtil.GetEnvironment()` keeps its original precedence (including config fallback) for the upload directory and other business-environment uses.
- Static-file admin protection: the `/admin` login redirect is based on the resolved `StaticFileResponseContext.PhysicalPath` compared with the normalized `wwwroot/admin` directory (separator boundary, case-insensitive on Windows) instead of the raw undecoded URL prefix, so encoded and dot paths such as `/admin%2Findex.html` and `/./admin/index.html` cannot bypass it.
- DI: `StartupUtil.ConfigureServices` and `SAEAMvcApplication.Start()` share a single `IServiceProvider`, exposed through `DiContainer.Instance` after startup (requests prefer the current SAEA request scope). `IHttpContextAccessor` is removed; use `WebApp.HttpContext` or `LuBan.Web.Core.Utils.SaeaContext.Current` for ambient context. Any startup failure rolls back already-started hosted services and background components, stops the host, and resets the global `DiContainer` to a fresh unbuilt container so no disposed provider remains global.
- Hosted services and shutdown: SAEA does not run `IHostedService` automatically; `ServiceHost` starts them after startup and stops them in reverse order on shutdown (including the Nacos configuration initializer). `Console.CancelKeyPress`, `AppDomain.ProcessExit` and, on non-Windows platforms, POSIX `SIGTERM`/`SIGINT` share an idempotent shutdown routine that runs `Stopping -> StopHostedServices -> app.Stop -> Stoped` exactly once and unregisters its handlers; normal shutdown also resets the global `DiContainer`. `UseWindowsService`/`UseSystemd` are still not wired automatically.
- Middleware order mapping: partial request -> Swagger -> `ErrorHandlingMiddleware` -> `ApiLogMiddleware` -> CORS -> static files -> SAEA pipeline (routing/authorization/filters/actions) -> ServerInfo. JWT authentication runs in SAEA `HttpContext.HttpHandleAsync` before all middleware and routing, not after static files.
- Routing: method-level absolute templates (starting with `/` or `~/`) override the class-level `Route` prefix; `UseDefaultMethodConvention()` preserves LuBan's verb inference (GET/POST/PUT/DELETE/PATCH, including two-word verbs such as getlist/getall). `[ApiController]` is removed and validation failures are returned as unified `Fail` JSON by the global `InputArgsValidateActionFilterAttribute`.

### JSON and Results

- `WebApp.EnsureMvcJsonConfigured()` configures `MvcJson.Options` before the first serialization: camelCase, DictionaryKeyPolicy=null, string/number interop, ignore nulls, trailing commas allowed, cycle handling, no Chinese escaping, no indentation, and `yyyy-MM-dd HH:mm:ss` date format.
- Unified wrapping is handled by `ApiResultConvertionAttribute`: `ObjectResult` (`Ok`/`StatusCode`/`BadRequest`, etc.) keeps its status code and is wrapped as `Success`; `JsonResult`/`ContentResult` keep existing status codes; `File`/`Redirect`/`Empty` pass through. A result passes through both class-level and global conversion, and the second pass no longer resets the status code.
- For a SAEA `ActionInvoker`-produced `JsonResult` (the original object is kept in `JsonResult.Value`), when the declared return type is not explicitly `JsonResult`/`IActionResult` the conversion first runs `UrlUpdateHelper.UpdateUrlsAsync(Value)` and re-serialises the body with `MvcJson`, restoring `[NewUrl]` cloud-storage temporary URL refresh while preserving `Status`/`ContentType`; an explicitly returned `JsonResult`/`IActionResult` is not rewritten.
- The global `ApiLogAttribute` exception filter unwraps SAEA's `AggregateException`/`TargetInvocationException` first: `FriendlyException` returns its HTTP status and `Fail` JSON, `JsonException`/`BadHttpRequestException` returns 400, and anything else returns 500 with a fixed message; nothing is written once the response has started. `ErrorHandlingMiddleware` applies the same classification for upper-pipeline exceptions.
- Known limitation: SAEA pre-serialises non-`IActionResult` return values (plain objects, `Stream`, `byte[]`) into `JsonResult`, so controllers should return `Result` or explicit result types; use `File(...)`/`FileStreamResult`/`FileContentResult` for binary content.

### Swagger Implementation and Limitations

- `Swashbuckle.AspNetCore` is retained for OpenAPI document generation (the package itself declares the `Microsoft.AspNetCore.App` framework reference and the project csproj keeps the same explicit framework reference; removing the explicit reference still compiles but does not reduce the version warnings, so it is kept for clarity). `Swashbuckle.AspNetCore.Newtonsoft` (no longer calling `AddSwaggerGenNewtonsoftSupport`; JSON uses STJ) and the legacy `Microsoft.AspNetCore.Authentication.JwtBearer` / `Microsoft.AspNetCore.OpenApi` / `Microsoft.AspNetCore.Mvc.NewtonsoftJson` / `nacos-sdk-csharp.AspNetCore` packages have been removed. In addition, `UAParser.Core 4.0.7` (referenced by `LuBan.Common`) also declares the `Microsoft.AspNetCore.App` framework reference, so projects referencing `LuBan.Common` still receive that framework reference transitively (without using the ASP.NET Core host or MVC runtime). `SaeaApiDescriptionProvider` adapts SAEA's `ApiMetadataProvider` to the metadata Swashbuckle needs. Existing `Swagger/*` filters, XML comments, grouping and security definitions continue to work.
- The UI does not use ASP.NET Core's `UseSwaggerUI` middleware; a SAEA middleware serves custom HTML and embedded Swashbuckle UI assets (gzip assets decompressed automatically). `/swagger/zh_CN.js` is a 200 placeholder script. The inline initializer uses the quoted legal JS key `"urls.primaryName"` and JSON-serialised group names/titles, and works over both HTTP and HTTPS (for example `https://localhost:7000/swagger`; trust the development certificate in the browser or bypass the warning if it is not trusted).
- `/swagger/{group}/swagger.json` supports `default`/`admin`/`mobile`/`internal`/`open`, maps `v1` to `default`, and returns 404 for unknown groups; `/swagger-resources` requires a super-administrator login; `/download` and `/jssdk` are provided by `SwaggerController`. Document-generation failures log the full exception and return a generic 500 text without echoing the exception message.

### Middleware, Auth and Logging Limitations

- SAEA middleware executes before routing and has no endpoint metadata on `HttpContext`: `OnlineUserMiddleware` and `LuBanOrmMiddleware` are implemented as global Resource filters, preserving `AllowAnonymous`/`IgnoreDataScopePermission` semantics.
- `ApiLogMiddleware` prefers SAEA `HttpContext.FinalResult` after `await next` to record the final status code and response summary, covering normal action results, 401/403/404/405/400, exception-filter 4xx/5xx results, static-file redirects and Range 206/416 or HEAD 200 on file/big-data results (`FinalResult.Status` is synchronised with the actual final response status, so download log `statusCode` matches the real response while keeping the file name and `Length` text); when `FinalResult` is null (middleware short-circuit or outer uncaught exception) it falls back to the `HttpContext.Items` markers and `Response.Status`. An outermost uncaught exception may still fall back to the current 200 during the middleware `finally` and is covered by the outer `ErrorHandlingMiddleware` error log. The response stream is not wrapped: SSE/direct `ResponseBody` writes log `[stream]`; lazy streaming `FileStreamResult` logs the file name and construction-time `Length` (`下载文件：name，大小：N bytes` for seekable streams, `下载文件：name（流式，大小未知）` when the stream is not seekable), while `FileContentResult`/`FileResult`/`BigDataResult`/`DataResult` log the file name/length or `[file]` without reading large bodies into the log.
- `ApiLogMiddleware` defers reading the request body until after `await next` and only in the non-`[NoApiLog]` branch, so `[NoApiLog]` actions do not read or buffer the request body; normal requests read it as text and reset the stream position (multipart/binary record metadata only). If a `[NoApiLog]` request is short-circuited by an authorization/resource filter before the action, the marker is not set yet and that rejected request may still be logged.
- Logs include full request headers and bodies (including login passwords and bearer tokens), a pre-existing security debt that is not yet redacted.
- JWT: `ConfigureJwtBearer` configures SAEA `UseJwtBearer`; a `base64:`-prefixed secret is stripped and passed as UTF-8 plaintext to SAEA so it stays interoperable with `JwtEncryption`; 30-second clock skew; unauthenticated requests get 401 JSON and authenticated-but-missing/disabled users get 403 JSON from `AuthorizationResultHandler`.
- Cookie login `WebLoginAuth` uses the adapter's `GetCookie/AppendCookie/DeleteCookie`; `SignatureAuthentication*` keeps option/context skeletons only (the original `SignatureAuthenticationHandler` implementation is not present in this repository).

### Files, Uploads and SSE

- Uploads use SAEA `IFormFile`/`IFormCollection`/`IFormFileCollection`; `UploadFileUtil` and export/download features are preserved. Physical-file, stream and text exports all use the lazy streaming `FileStreamResult` (written lazily by SAEA.Mvc): construction neither reads nor closes the source stream, never buffers the whole file in memory and never enters the static resource cache; the stream is disposed after the response is written (with `IDisposable` as a fallback when the result is never written). It supports Range 206/416, HEAD without a body, `Content-Length` and `Content-Disposition`. `BaseController.DownloadAsync`/`PhysicalFile`, `SaeaResultExtensions`/`DownloadFileUtil` and `ExtraFileController`/`FileController`/`FileAdminController` share the same semantics: missing physical files return 404 and missing streams/exports return an empty result.
- Request context: SAEA invalidates the `AsyncLocal` lease and clears the current async flow at the end of every request, so background tasks reading the old context get null instead of the reused context or a later request; WebSocket upgrades and `EventStream` keep the context alive for the connection lifetime. Request binding/parsing now covers `Guid`/`DateTimeOffset`/`TimeSpan` simple types, `ValueTask`/`ValueTask<T>` actions, jQuery `a[]`/repeated-key array query binding and `?flag` queries without `=` as empty values.
- Complex `[FromForm]` model binding fills scalar fields only and does not populate `IFormFile`/`List<IFormFile>` properties on the model; such models should read `HttpContext.Form.Files` lazily (see `EMailInput.Files` in the `WebApplication1` sample).
- There are no `[RequestSizeLimit]`/`[DisableRequestSizeLimit]` equivalents; use the host-level `MaxRequestBodySize`. `SseStream`/`SseEventWriter` write directly to SAEA `ResponseBody`/`Response.Headers` with cancellation and heartbeat support. SAEA does not implement chunked/unbounded long-connection framing yet, so SSE no longer declares `Connection: keep-alive` (the base layer sets `close` or omits it according to the connection policy) while keeping `Cache-Control: no-cache` and `X-Accel-Buffering: no`.
- Known audit items not yet addressed: raw JSON root binding for `[FromBody]` simple types (String/Number etc.); NuGet packaging (the direct cross-repository `SAEA.Mvc` project reference in `LuBan.Web.Core`) and the `UAParser.Core` framework reference pulled in by `LuBan.Common`; plus pre-existing non-migration issues (`ExtraFileController.Download` can read arbitrary content-root files, `IPWhiteListFilterAttribute` short-circuits on an empty list, `OnlineUser`/`AraData`, unredacted API logs, etc.).

---

## Code Examples

### Custom Business Controller

```csharp
// Admin API
public class UserController : BaseAdminController
{
    [HttpGet]
    public async Task<ApiResult> GetList()
    {
        var repo = new DbRepository<SysUser>();
        var list = await repo.GetListAsync();
        return Success(list);
    }
}

// Mobile API
public class OrderController : BaseMobileController
{
    [HttpPost]
    // Lock key = "order" + "_" + the value of the userId query parameter, e.g. order_1001
    [DistributedLock("order", EnumVariableType.Query, "userId", timeout: 5000)]
    public async Task<ApiResult> CreateOrder([FromBody] OrderInput input)
    {
        // Business logic
        return Success();
    }
}

// Open API (anonymous access + anti-replay + OpenAPI token)
public class DataSyncController : BaseOpenController
{
    [HttpPost]
    public async Task<ApiResult> SyncData([FromBody] SyncInput input)
    {
        return Success();
    }
}

// Internal service API (only requires Bearer {RefreshToken})
public class InternalApiController : BaseInternalController
{
    [InternalApiAccess]
    [HttpPost]
    public async Task<ApiResult> GetData([FromBody] GetDataInput input)
    {
        // No AccessToken needed, directly use RefreshToken for authentication
        return Success();
    }
}
```

### Register Startup Events

```csharp
WebApp.OnStarted += () =>
{
    Console.WriteLine("Service started, executing custom initialization...");
};

WebApp.RunWebHost(args);
```

### Command Line Arguments

```bash
# Specify listening address
dotnet run --urls "http://0.0.0.0:5000;http://0.0.0.0:5001"

# Specify FFmpeg path (enable video thumbnails)
dotnet run --ffmpeg "c:/bin/ffmpeg.exe"

# Specify runtime environment
dotnet run --environment Production
```

---

## Tips

1. **Pre-launch Check**: Ensure `HostingOptions` configuration in `appsettings.json` is complete, especially `ServiceName`, `Domain`, `AppOptions.Urls`
2. **Multi-tenancy**: JWT must contain `TenantId` Claim, otherwise the primary database is used by default
3. **Open API**: `BaseOpenController` requires all three: `[AllowAnonymous]` + `[OpenApiAccess]` + `[AraParameterFilter]`
4. **Internal Service API**: Use `[InternalApiAccess]` attribute, only requires `Bearer {RefreshToken}` without obtaining AccessToken
5. **Background Jobs**: Use `BackgroundJobNames` to precisely control which background jobs are enabled; an empty list enables all
6. **Approval Flow Integration**: When `ApprovalFlowOptions.AutoApproval = true`, `FlowEngine` starts and stops with the service automatically

---

## License

Copyright (c) yswenli.

Licensed under the [Apache License 2.0](../LICENSE).
