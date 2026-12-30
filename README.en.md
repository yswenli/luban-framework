[中文](README.md) | English

# LuBan.Framework

> **Author**: yswenli | **Contact**: yswenli@outlook.com | **Repository**: [https://github.com/yswenli/luban-framework](https://github.com/yswenli/luban-framework)

> **One-stop .NET 10.0 Enterprise API Development Framework — From ORM to AI Agent, Ready Out of the Box.**

LuBan.Framework is a .NET 10 enterprise API framework hosted on SAEA.Mvc (keeping Microsoft.Extensions.* and Swashbuckle), integrating the most commonly needed infrastructure for enterprise development, so you can spend your time on real business logic instead of reinventing the wheel.

---

**Related Projects**: [LuBan.Common](LuBan.Common/README.md) | [LuBan.Threading](LuBan.Threading/README.md) | [LuBan.DI](LuBan.DI/README.md) | [LuBan.Linq](LuBan.Linq/README.md) | [LuBan.Orm](LuBan.Orm/README.md) | [LuBan.EventBus](LuBan.EventBus/README.md) | [LuBan.Service](LuBan.Service/README.md) | [LuBan.Redis](LuBan.Redis/README.md) | [LuBan.Logging](LuBan.Logging/README.md) | [LuBan.CloudStorage](LuBan.CloudStorage/README.md) | [LuBan.EMailKit](LuBan.EMailKit/README.md) | [LuBan.PdfKit](LuBan.PdfKit/README.md) | [LuBan.Office](LuBan.Office/README.md) | [LuBan.VideoKit](LuBan.VideoKit/README.md) | [LuBan.Lives](LuBan.Lives/README.md) | [LuBan.Speech](LuBan.Speech/README.md) | [LuBan.Wechat](LuBan.Wechat/README.md) | [LuBan.Qingflow](LuBan.Qingflow/README.md) | [LuBan.Web.Core](LuBan.Web.Core/README.md) | [LuBan.ApprovalFlow](LuBan.ApprovalFlow/README.md) | [LuBan.Reporting](LuBan.Reporting/README.md) | [LuBan.AIFlow](LuBan.AIFlow/README.md) | [LuBan.AIAgent](LuBan.AIAgent/README.md)

---

## Why Choose LuBan.Framework?

| Pain Point | LuBan's Solution |
|------|-------------|
| Every project needs JWT + Swagger + unified response setup | `LuBan.Web.Core` one-line startup for complete web infrastructure |
| Multi-database, multi-tenant headaches | `LuBan.Orm` built-in multi-tenancy with attribute-based auto-routing |
| Redis distributed locks, caching, queues rewritten every time | `LuBan.Redis` wraps Lua script reentrant locks, pub/sub, Stream queues |
| Approval workflows built from scratch | `LuBan.ApprovalFlow` graph-theory approval engine, JSON-defined workflows |
| Chaotic AI integration | `LuBan.AIAgent` + `LuBan.AIFlow` unified Agent framework + multi-platform AI |
| WeChat, email, live streaming, speech each doing their own thing | Unified factory pattern, one interface for all platforms |
| Excel import/export, PDF, Office automation | `LuBan.Common` + `LuBan.PdfKit` + `LuBan.Office` full coverage |

---

## Framework Component Overview

Arranged by dependency hierarchy, from底层 utilities to upper-layer applications:

### Infrastructure Layer

| Component | Description |
|------|------|
| **LuBan.Common** | General utility library: HTTP client, Excel/CSV, caching, logging, encryption, imaging, QR codes, IP geolocation, pinyin, SMS, and 100+ utility classes |
| **LuBan.Threading** | Thread pool, named locks, blocking queues, Task timeout control |
| **LuBan.DI** | Convention-based dependency injection auto-registration + AOP proxy |
| **LuBan.Linq** | Dynamic LINQ: string field name queries, expression composition, tree conversion |

### Data & Service Layer

| Component | Description |
|------|------|
| **LuBan.Orm** | Multi-tenant ORM: CodeFirst table creation, snowflake IDs, soft delete, audit fields, data diff logging, code generator, 27 built-in system entities |
| **LuBan.EventBus** | In-process event bus: publish/subscribe, one-time subscriptions, Channel-driven |
| **LuBan.Service** | Business service base class + background task scheduling (interval/time-point/cron), with runtime dynamic Cron expression updates |
| **LuBan.Redis** | Full-featured Redis SDK: distributed locks (Lua reentrant), caching, pub/sub, Stream queues, expiry listening |
| **LuBan.Logging** | File logging provider: based on Microsoft.Extensions.Logging, 100MB/daily rolling, routes categories to 5 files, STJ serialization |

### Integration Layer

| Component | Description |
|------|------|
| **LuBan.CloudStorage** | Multi-cloud storage unified interface: Aliyun OSS / Azure Blob / MinIO |
| **LuBan.EMailKit** | Email send/receive suite: SMTP send / IMAP / POP3 receive |
| **LuBan.PdfKit** | PDF toolkit: text replacement, image replacement, HTML to PDF, image merge |
| **LuBan.Office** | Office document automation: PPT/Word/PDF creation & editing (Windows) |
| **LuBan.VideoKit** | Video thumbnail extraction |
| **LuBan.Lives** | Multi-platform live streaming SDK: Tuomai / Weizan / Yibai / Huichang / Weihu |
| **LuBan.Speech** | Speech recognition integration |
| **LuBan.Wechat** | WeChat full ecosystem: Official Account / WeCom / WeChat Pay / Tencent Location |
| **LuBan.Qingflow** | Qingflow Open API client: users, app data, approval flows, charts |

### Application & Engine Layer

| Component | Description |
|------|------|
| **LuBan.Web.Core** | Core web framework: SAEA.Mvc host, JWT, Swagger grouping and self-hosted UI, unified responses, anti-replay, distributed locks, data permissions, online users, file upload/download, health checks, SSE streams, API stress testing |
| **LuBan.ApprovalFlow** | Approval workflow engine: graph-theory model, condition gateways, countersign aggregation, task delegation, HTTP callbacks, event-driven |
| **LuBan.Reporting** | Data export: generic list Excel/CSV export + dynamic reports + Lua script conversion |
| **LuBan.AIFlow** | AI platform unified access: RagFlow / Dify / Coze |
| **LuBan.AIAgent** | AI Agent framework: tool calling, skill system, multi-model providers, session management, middleware pipeline, multi-agent orchestration |

---

## Project Dependency Graph

```
LuBan.Threading
      ↑
LuBan.Common ──────────────────────────────────────────────┐
      ↑                                                     │
LuBan.DI ──── LuBan.Linq                                    │
      ↑           ↑                                         │
LuBan.Orm ────────┘                                         │
      ↑                                                     │
LuBan.EventBus ── LuBan.Service                             │
                        ↑                                   │
LuBan.Redis ── LuBan.CloudStorage ── LuBan.EMailKit        │
LuBan.PdfKit ── LuBan.Office ── LuBan.VideoKit             │
LuBan.Lives ── LuBan.Speech ── LuBan.Wechat ── LuBan.Qingflow
                        ↑                                   │
LuBan.Reporting ── LuBan.ApprovalFlow                       │
LuBan.AIFlow ── LuBan.AIAgent                               │
                        ↑                                   │
              ┌─────────────────────────────────────────────┘
              │
        LuBan.Web.Core ← Integrates all components above, one-line startup
              ↑
      WebApplication1 / Your Project
```

---

## Quick Start

### 1. Create Project and Add Reference

```bash
dotnet add package LuBan.Web.Core
```

### 2. Program Entry Point

```csharp
public class Program
{
    public static void Main(string[] args)
    {
        WebApp.OnStarted += () => Logger.Info($"{WebApp.ServiceName} started");
        WebApp.OnStopped += () => Logger.Info($"{WebApp.ServiceName} stopped");
        WebApp.RunWebHost(args);
    }
}
```

### 3. Extending Startup

`WebApp.RunWebHost(args)` creates a SAEA.Mvc `SAEAMvcApplication` internally and wires configuration, DI, JWT, Swagger, filters, static files and middleware. To customise startup, derive from `BaseStartup`:

```csharp
public class Startup : BaseStartup
{
    public Startup(IConfiguration configuration) : base(configuration) { }

    public override void ConfigureServices(IServiceCollection services)
    {
        base.ConfigureServices(services);
        // Add your custom services
    }

    public override void Configure(SAEAMvcApplication app, HostEnvironment env)
    {
        base.Configure(app, env);
        // Add custom middleware/filters, e.g. app.Use(...) or app.Filters.Add<T>()
    }
}
```

### 4. Write Controllers

```csharp
public class UserController : BaseApiController
{
    [HttpGet, DisplayName("Get User List")]
    public async Task<Result> GetUserList([FromQuery] UserQueryInput input)
    {
        var users = await _userService.GetUserListAsync(input);
        return SuccessResult(users);
    }

    [AllowAnonymous, HttpPost, DisplayName("Login")]
    public async Task<Result> Login([FromBody] UserLoginInput input)
    {
        var user = await _userService.ValidateUserAsync(input.UserName, input.Password);
        if (user == null) return ErrorResult("Invalid username or password");
        var token = await CreateToken(user);
        return SuccessResult(token);
    }
}
```

The framework automatically provides:
- Unified response format `{ code, type, message, result, extras, time }`
- JWT authentication / anti-replay attacks / global exception handling / API logging
- Swagger grouped documentation (default / admin / mobile / internal / open)
- Data permission filtering / online user management

### 5. SAEA.Mvc Host, Swagger and Known Limitations

- **Host**: The HTTP host has moved from ASP.NET Core to `SAEA.Mvc`; the entry points remain `WebApp.RunWebHost(args)` / `WebApp.RunWebHostAsync(args)`. Kestrel, `WebApplication.CreateBuilder` and the ASP.NET Core middleware/endpoint pipeline are no longer used. `Microsoft.Extensions.*` (DI/configuration/logging/options) is retained. Startup failures roll back already-started hosted services/background components and reset the global `DiContainer`; `Console.CancelKeyPress`, `ProcessExit` and non-Windows POSIX `SIGTERM`/`SIGINT` share one idempotent graceful-shutdown routine.
- **Environment configuration**: The host environment name is determined only by `--environment <value>` or `SAEA_ENVIRONMENT`/`DOTNET_ENVIRONMENT`/`ASPNETCORE_ENVIRONMENT` (default `Production`); `HostingOptions:Environment` no longer selects `appsettings.{env}.json`. Default startup loads only `appsettings.json`, while an explicit `--environment dev` still loads `appsettings.dev.json`.
- **Listening addresses**: `--urls` on the command line takes precedence, then `HostingOptions.AppOptions.Urls`; multiple addresses separated by `;`/`,` are supported. `https://` addresses enable TLS before `Start`; `http://` and `https://` cannot be mixed (SAEA `UseSsl` applies to every listening port, so a mixed configuration throws `NotSupportedException` at startup).
- **HTTPS and certificates**: First reads `Kestrel:Certificates:Default:Path` (optional `Password`; relative paths resolve against the content root; environment variables `Kestrel__Certificates__Default__Path` / `Kestrel__Certificates__Default__Password` and command-line configuration are also supported). If a path is configured but the file is missing or cannot be loaded, startup throws a clear exception without falling back. Otherwise falls back to the newest valid current-user certificate store entry with a private key and subject `CN=localhost` (ASP.NET Core HTTPS development certificate; generate and trust it with `dotnet dev-certs https --trust` to avoid browser warnings). If none is found, startup fails instead of silently serving plaintext on an `https://` port. TLS 1.2 is currently pinned: SAEA's TLS 1.3 RSA certificate signature scheme is rejected by modern clients and will be re-enabled once fixed upstream.
- **SignalR removed**: Real-time push uses SSE (`SseStream` / `SseEventWriter` / `SseEventPump`).
- **Swagger endpoints**: `/swagger` serves the self-hosted UI page (embedded Swashbuckle UI assets, group selector and a `/swagger/zh_CN.js` placeholder script); `/swagger/{group}/swagger.json` outputs OpenAPI documents (`default`/`admin`/`mobile`/`internal`/`open`, `v1` maps to `default`, unknown groups return 404); `/swagger-resources` requires an administrator login; `SwaggerController` keeps `/download?documents=` and `/jssdk?documents=`. The UI also works over HTTPS (for example `https://localhost:7000/swagger`; trust the development certificate in the browser or bypass the warning if it is not trusted).
- **Packages and cross-repository references**: `Swashbuckle.AspNetCore` is retained (needed for the OpenAPI metadata adapter and embedded UI assets; the package declares the `Microsoft.AspNetCore.App` framework reference and the project csproj keeps the same explicit framework reference). `Swashbuckle.AspNetCore.Newtonsoft` and the legacy `Microsoft.AspNetCore.Authentication.JwtBearer` / `Microsoft.AspNetCore.OpenApi` / `Microsoft.AspNetCore.Mvc.NewtonsoftJson` / `nacos-sdk-csharp.AspNetCore` packages have been removed; `UAParser.Core 4.0.7` (referenced by `LuBan.Common`) also declares the `Microsoft.AspNetCore.App` framework reference (transitive and host-independent). `LuBan.Web.Core` references `SAEA.Mvc` from the sibling `SAEA` repository directly through `../../SAEA/Src/SAEA.MVC/SAEA.MVC.csproj`, so building from source requires checking out `SAEA` alongside this repository; the former standalone adapter project has been removed and `SaeaContext`/`SaeaResultExtensions` now live in `LuBan.Web.Core/Utils` (namespace `LuBan.Web.Core.Utils`), with regression tests in `LuBan.Web.Core.Tests`; the packaging of `SAEA.Mvc` must be settled before publishing or consuming NuGet packages (see [LuBan.Web.Core/README.en.md](LuBan.Web.Core/README.en.md)).
- **Routing**: Method-level absolute route templates (starting with `/` or `~/`) override the class-level `Route` prefix; LuBan's default verb convention (including getlist/getall) is preserved.
- **Middleware, auth and logging**: JWT authentication runs in SAEA `HttpContext.HttpHandleAsync` before all middleware and routing; SAEA middleware runs before endpoint metadata is available, so online-user and data-scope checks are implemented as global Resource filters. `ApiLogMiddleware` uses SAEA `HttpContext.FinalResult` to record the real status and summary of normal pipeline results (including 401/403/404/405/400, exception-filter 4xx/5xx and static-file redirects). `FinalResult.Status` now reflects the actual final response status such as Range 206/416 and HEAD 200, so download log `statusCode` matches the real response while keeping the file name and `Length` summary, and the middleware falls back to the current response status when `FinalResult` is null (middleware short-circuit/outer uncaught exception); SSE/direct `ResponseBody` writes log `[stream]`; lazy streaming `FileStreamResult` logs the file name and `Length` (marking the stream size as unknown when not seekable), while other file/big-data/data results log the file name and length; `[NoApiLog]` requests do not read the request body. SSE, static files and direct `ResponseBody` writes bypass the unified JSON wrapper. Logs still retain full request headers/bodies (including credentials) without redaction.
- **Files and uploads**: Uploads use SAEA `IFormFile`/`IFormCollection`; the host-level limit maps `HostingOptions.AppOptions.MaxRequestSize` to `MaxRequestBodySize` (there are no `[RequestSizeLimit]`/`[DisableRequestSizeLimit]` attributes). Returning a raw `Stream`/`byte[]` is pre-serialised to JSON by SAEA; use `File(...)`/`FileStreamResult`/`FileContentResult` instead. `BaseController.PhysicalFile`/`DownloadAsync`, `SaeaResultExtensions`/`DownloadFileUtil` and the sample controller downloads all use the lazy streaming `FileStreamResult`: no whole-file buffering, no static caching, stream disposal after the response, with Range 206/416, HEAD without a body, `Content-Length` and `Content-Disposition`. `/admin` static-file login checks now use the resolved physical path to close encoded/dot-path bypasses, and SSE no longer declares `Connection: keep-alive`.
- **Request context and binding**: SAEA invalidates the `AsyncLocal` lease and clears the current async flow at request end, so background tasks see null for the old context instead of a reused or later context; WebSocket/EventStream connections keep the context alive. Model binding now supports `Guid`/`DateTimeOffset`/`TimeSpan`, `ValueTask`/`ValueTask<T>` actions, jQuery `a[]`/repeated-key array queries and `?flag` empty-value parsing.
- **Unresolved migration items**: raw JSON root binding for `[FromBody]` simple types (String/Number etc.), NuGet packaging (the direct cross-repository `SAEA.Mvc` project reference in `LuBan.Web.Core`), the `UAParser.Core` framework reference pulled in by `LuBan.Common`, and pre-existing non-migration issues (`ExtraFileController.Download`, `IPWhiteListFilterAttribute` empty list, `OnlineUser`/`AraData`, unredacted API logs, etc.).
- See [LuBan.Web.Core/README.en.md](LuBan.Web.Core/README.en.md) for implementation details and further limitations.

---

## Configuration Examples

### Main Configuration (appsettings.json)

```json
{
  "HostingOptions": {
    "ServiceName": "LuBan.WebApplication1",
    "Domain": "https://your-domain.com/",
    "EnableHealthCheck": true,
    "AppOptions": {
      "Urls": [ "https://127.0.0.1:39654" ],
      "JwtAuthConfig": {
        "Secret": "base64:YOUR_SECRET_KEY",
        "Issuer": "your-issuer",
        "Audience": "LuBan.Framework",
        "AccessExpiration": 315576000
      },
      "MaxRequestSize": 134217728
    },
    "NacosConfig": {
      "Namespace": "dev",
      "ServerAddresses": [ "http://127.0.0.1:8848" ]
    }
  }
}
```

### Database Configuration

```json
"DbConnectionOptions": {
  "EnableConsoleSql": true,
  "DbLogOptions": {
    "ApiLogMaxSize": 10240,
    "ApiLogExpiredSeconds": 604800,
    "ErrorLogMaxSize": 1024,
    "ErrorLogExpiredSeconds": 604800
  },
  "ConnectionConfigs": [
    {
      "ConfigId": "1300000000001",
      "DbType": "Sqlite",
      "ConnectionString": "Data Source=app.db",
      "DbSettings": {
        "EnableInitDb": true,
        "EnableUnderLine": true
      },
      "TableSettings": { "EnableInitTable": true },
      "SeedSettings": { "EnableInitSeed": true }
    }
  ]
}
```

### Logging Configuration

```json
"LuBanLoggingOptions": {
  "Enabled": true,
  "Directory": "logs",
  "MaxFileSizeMB": 100,
  "MaxRollBackups": 5,
  "EnableConsole": false,
  "EnableDb": false
}
```

> `EnableDb` controls whether API/error logs are written to the database (used together with `DbConnectionOptions.DbLogOptions`).

### Redis Configuration

```json
"RedisOptions": {
  "Password": "your-password",
  "Masters": "127.0.0.1:6379",
  "DefaultDatabase": 0,
  "ConnectTimeout": 10000
}
```

> For more configurations (WeChat, email, live streaming, speech, Qingflow, cloud storage, etc.), please refer to each sub-project's README.

---

## Unified Response Specification

All APIs automatically return a unified format:

**Success Response** (HTTP 200):
```json
{
  "code": 200,
  "type": "Success",
  "message": "OK",
  "result": { ... },
  "extras": null,
  "time": "2026-07-11 12:00:00"
}
```

**Business Exception** (HTTP status code auto-derived from error category):
```json
{
  "code": 11007,
  "type": "Fail",
  "message": "Record not found",
  "result": null,
  "extras": null,
  "time": "2026-07-11 12:00:00"
}
```

Error category to HTTP status code mapping:
| Category | HTTP Status | Scenario |
|----------|-------------|----------|
| Validation | 400 | Parameter validation failed |
| Authentication | 401 | Not authenticated |
| Authorization | 403 | Not authorized |
| NotFound | 404 | Resource not found |
| Conflict | 409 | Data conflict/duplicate |
| Business | 422 | Business logic error |
| System | 500 | Internal server error |

**System Exception** (HTTP 500):
```json
{
  "code": 500,
  "type": "Fail",
  "message": "Server API error, please contact administrator.",
  "result": null,
  "extras": null,
  "time": "2026-07-11 12:00:00"
}
```

---

## Version Info

[![NuGet version](https://img.shields.io/nuget/v/LuBan.Web.Core.svg?style=flat-square)](https://www.nuget.org/packages?q=LuBan)
[![License](https://img.shields.io/badge/license-Apache%202-4EB1BA.svg)](https://www.apache.org/licenses/LICENSE-2.0.html)

- **Author**: yswenli
- **Contact**: yswenli@outlook.com
- **Target Framework**: .NET 10.0
- **Update Frequency**: Continuous iteration

---

## License

Licensed under the Apache License 2.0. See [LICENSE](LICENSE) for details.
