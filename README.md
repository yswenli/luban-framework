[English](README.en.md) | 中文

# LuBan.Framework

> **作者**: yswenli | **代码仓库**: [https://github.com/yswenli/luban-framework](https://github.com/yswenli/luban-framework)

> **一站式 .NET 10.0 企业级 API 开发框架 —— 从 ORM 到 AI Agent，开箱即用。**

LuBan.Framework 是基于 SAEA.Mvc 托管的 .NET 10 企业级 API 框架（保留 Microsoft.Extensions.*，OpenAPI 文档由 SAEA.Mvc 原生生成器基于 Microsoft.OpenApi 生成），集成了企业开发中最常用的基础设施，让你把时间花在真正的业务上，而不是重复造轮子。

---

**Related Projects**: [LuBan.Common](LuBan.Common/README.md) | [LuBan.Threading](LuBan.Threading/README.md) | [LuBan.DI](LuBan.DI/README.md) | [LuBan.Linq](LuBan.Linq/README.md) | [LuBan.Orm](LuBan.Orm/README.md) | [LuBan.EventBus](LuBan.EventBus/README.md) | [LuBan.Service](LuBan.Service/README.md) | [LuBan.Redis](LuBan.Redis/README.md) | [LuBan.Logging](LuBan.Logging/README.md) | [LuBan.CloudStorage](LuBan.CloudStorage/README.md) | [LuBan.EMailKit](LuBan.EMailKit/README.md) | [LuBan.PdfKit](LuBan.PdfKit/README.md) | [LuBan.Office](LuBan.Office/README.md) | [LuBan.VideoKit](LuBan.VideoKit/README.md) | [LuBan.Lives](LuBan.Lives/README.md) | [LuBan.Speech](LuBan.Speech/README.md) | [LuBan.Wechat](LuBan.Wechat/README.md) | [LuBan.Qingflow](LuBan.Qingflow/README.md) | [LuBan.Web.Core](LuBan.Web.Core/README.md) | [LuBan.ApprovalFlow](LuBan.ApprovalFlow/README.md) | [LuBan.Reporting](LuBan.Reporting/README.md) | [LuBan.AIFlow](LuBan.AIFlow/README.md) | [LuBan.AIAgent](LuBan.AIAgent/README.md)

---

## 为什么选择 LuBan.Framework？

| 痛点 | LuBan 的解法 |
|------|-------------|
| 每个项目都要搭一遍 JWT + Swagger + 统一返回值 | `LuBan.Web.Core` 一行代码启动完整 Web 基础设施 |
| 多数据库、多租户搞到头秃 | `LuBan.Orm` 内置多租户支持，属性标注自动路由 |
| Redis 分布式锁、缓存、队列写一遍又一遍 | `LuBan.Redis` 封装 Lua 脚本可重入锁、发布订阅、Stream 队列 |
| 审批流程从零开发 | `LuBan.ApprovalFlow` 图论模型审批引擎，JSON 定义流程 |
| AI 能力接入混乱 | `LuBan.AIAgent` + `LuBan.AIFlow` 统一 Agent 框架 + 多平台 AI 接入 |
| 微信、邮件、直播、语音各自为战 | 统一工厂模式，一个接口对接所有平台 |
| Excel 导入导出、PDF 操作、Office 自动化 | `LuBan.Common` + `LuBan.PdfKit` + `LuBan.Office` 全覆盖 |

---

## 框架组件全景

按依赖层级排列，从底层工具到上层应用：

### 基础设施层

| 组件 | 说明 |
|------|------|
| **LuBan.Common** | 通用工具库：HTTP 客户端、Excel/CSV、缓存、日志、加密、图像、二维码、IP 归属地、拼音、短信等 100+ 工具类 |
| **LuBan.Threading** | 线程池、命名锁、阻塞队列、Task 超时控制 |
| **LuBan.DI** | 约定式依赖注入自动注册 + AOP 代理 |
| **LuBan.Linq** | 动态 LINQ：字符串字段名查询、表达式组合、树形转换 |

### 数据与服务层

| 组件 | 说明 |
|------|------|
| **LuBan.Orm** | 多租户 ORM：CodeFirst 建表、雪花 ID、软删除、审计字段、数据 Diff 日志、代码生成器、27 个内置系统实体、日志收集器（LoggerCollector/DbLogCleaner） |
| **LuBan.EventBus** | 进程内事件总线：发布/订阅、一次性订阅、Channel 驱动 |
| **LuBan.Service** | 业务服务基类 + 后台任务调度（间隔/定时/Cron），支持运行时动态更新 Cron 表达式 |
| **LuBan.Redis** | Redis 全功能 SDK：分布式锁（Lua 可重入）、缓存、发布订阅、Stream 队列、过期监听 |
| **LuBan.Logging** | 文件日志 Provider：基于 Microsoft.Extensions.Logging，100MB/跨天滚动，按 category 路由到 5 个文件，STJ 序列化 |

### 功能集成层

| 组件 | 说明 |
|------|------|
| **LuBan.CloudStorage** | 多云存储统一接口：阿里云 OSS / Azure Blob / MinIO |
| **LuBan.EMailKit** | 邮件收发套件：SMTP 发送 / IMAP / POP3 接收 |
| **LuBan.PdfKit** | PDF 工具包：文本替换、图片替换、HTML 转 PDF、图片合并 |
| **LuBan.Office** | Office 文档自动化：PPT/Word/PDF 创建与编辑（Windows） |
| **LuBan.VideoKit** | 视频缩略图提取 |
| **LuBan.Lives** | 多平台直播 SDK：拓麦 / 微赞 / 一百 / 会畅 / 微吼 |
| **LuBan.Speech** | 语音识别集成 |
| **LuBan.Wechat** | 微信全生态：公众号 / 企业微信 / 微信支付 / 腾讯位置 |
| **LuBan.Qingflow** | 轻流 Open API 客户端：用户、应用数据、审批流、图表 |

### 应用与引擎层

| 组件 | 说明 |
|------|------|
| **LuBan.Web.Core** | 核心 Web 框架：SAEA.Mvc 宿主、JWT、Swagger 分组与自托管 UI、统一返回值、防重放、分布式锁、数据权限、在线用户、文件上传下载、健康检查、SSE 流、API 压测 |
| **LuBan.ApprovalFlow** | 审批流引擎：图论模型、条件网关、会签聚合、任务委派、HTTP 回调、事件驱动 |
| **LuBan.Reporting** | 数据导出：泛型列表导出 Excel/CSV + 动态报表 + Lua 脚本转换 |
| **LuBan.AIFlow** | AI 平台统一接入：RagFlow / Dify / Coze |
| **LuBan.AIAgent** | AI Agent 框架：工具调用、技能系统、多模型 Provider、会话管理、中间件管线、多 Agent 编排 |

---

## 项目依赖关系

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
LuBan.Logging ── LuBan.Redis ── LuBan.CloudStorage ── LuBan.EMailKit
LuBan.PdfKit ── LuBan.Office ── LuBan.VideoKit             │
LuBan.Lives ── LuBan.Speech ── LuBan.Wechat ── LuBan.Qingflow
                        ↑                                   │
LuBan.Reporting ── LuBan.ApprovalFlow                       │
LuBan.AIFlow ── LuBan.AIAgent                               │
                        ↑                                   │
              ┌─────────────────────────────────────────────┘
              │
        LuBan.Web.Core ← 整合以上所有组件，一行启动
              ↑
      WebApplication1 / 你的项目
```

---

## 快速开始

### 1. 创建项目并引用

```bash
dotnet add package LuBan.Web.Core
```

### 2. 程序入口

```csharp
public class Program
{
    public static void Main(string[] args)
    {
        WebApp.OnStarted += () => Logger.Info($"{WebApp.ServiceName} 已启动");
        WebApp.OnStopped += () => Logger.Info($"{WebApp.ServiceName} 已停止");
        WebApp.RunWebHost(args);
    }
}
```

### 3. 扩展配置

`WebApp.RunWebHost(args)` 会在内部创建 `SAEA.Mvc` 的 `SAEAMvcApplication`，完成配置、DI、JWT、Swagger、过滤器、静态文件与中间件装配。需要自定义启动类时可继承 `BaseStartup`：

```csharp
public class Startup : BaseStartup
{
    public Startup(IConfiguration configuration) : base(configuration) { }

    public override void ConfigureServices(IServiceCollection services)
    {
        base.ConfigureServices(services);
        // 添加你的自定义服务
    }

    public override void Configure(SAEAMvcApplication app, HostEnvironment env)
    {
        base.Configure(app, env);
        // 添加自定义中间件/过滤器，例如 app.Use(...) 或 app.Filters.Add<T>()
    }
}
```

### 4. 编写控制器

```csharp
public class UserController : BaseApiController
{
    [HttpGet, DisplayName("获取用户列表")]
    public async Task<Result> GetUserList([FromQuery] UserQueryInput input)
    {
        var users = await _userService.GetUserListAsync(input);
        return SuccessResult(users);
    }

    [AllowAnonymous, HttpPost, DisplayName("登录")]
    public async Task<Result> Login([FromBody] UserLoginInput input)
    {
        var user = await _userService.ValidateUserAsync(input.UserName, input.Password);
        if (user == null) return ErrorResult("用户名或密码错误");
        var token = await CreateToken(user);
        return SuccessResult(token);
    }
}
```

框架自动提供：
- 统一返回值格式 `{ code, type, message, result, extras, time }`
- JWT 认证 / 防重放攻击 / 全局异常处理 / API 日志
- Swagger 分组文档（default / admin / mobile / internal / open）
- 数据权限过滤 / 在线用户管理

### 5. SAEA.Mvc 宿主、Swagger 与已知限制

- **宿主**：HTTP 宿主已从 ASP.NET Core 迁到 `SAEA.Mvc`，启动入口仍为 `WebApp.RunWebHost(args)` / `WebApp.RunWebHostAsync(args)`；不再使用 Kestrel、`WebApplication.CreateBuilder`、ASP.NET Core 中间件/端点路由。`Microsoft.Extensions.*`（DI/配置/日志/Options）保留。启动失败会回滚已启动托管服务/后台组件并复位全局 `DiContainer`；`Console.CancelKeyPress`、`ProcessExit` 与非 Windows POSIX `SIGTERM`/`SIGINT` 共用幂等优雅停止流程。
- **环境配置**：宿主环境名只由 `--environment <值>` 或 `SAEA_ENVIRONMENT`/`DOTNET_ENVIRONMENT`/`ASPNETCORE_ENVIRONMENT` 决定（默认 `Production`），`HostingOptions:Environment` 不再用于选择 `appsettings.{env}.json`；默认启动只加载 `appsettings.json`，显式 `--environment dev` 仍加载 `appsettings.dev.json`。
- **监听地址**：命令行 `--urls` 优先，其次 `HostingOptions.AppOptions.Urls`；支持 `;`/`,` 分隔的多个地址。`https://` 地址会在 `Start` 前启用 TLS；`http://` 与 `https://` 不能混配（SAEA `UseSsl` 对所有监听端口生效，混配会在启动期抛出 `NotSupportedException`）。
- **HTTPS 与证书**：优先读取 `Kestrel:Certificates:Default:Path`（可选 `Password`，相对路径基于内容根；也支持环境变量 `Kestrel__Certificates__Default__Path` / `Kestrel__Certificates__Default__Password` 或命令行配置），配置了路径但文件缺失/无法加载会在启动期抛出明确异常，不回退；未配置时回退当前用户证书库中有效、带私钥、主题为 `CN=localhost` 的最新开发证书（可用 `dotnet dev-certs https --trust` 生成并信任，避免浏览器证书告警）；都找不到则启动失败，不会静默按明文监听 `https://` 端口。当前固定 TLS 1.2：SAEA 的 TLS 1.3 对 RSA 证书的签名方案会被现代客户端拒绝，待 SAEA 修复后再开放 TLS 1.3。
- **SignalR 已移除**：实时推送使用 SSE（`SseStream` / `SseEventWriter` / `SseEventPump`）。
- **Swagger 端点**：`/swagger` 为自托管 UI 页面（HTML 引用 jsDelivr 上 `swagger-ui-dist@5.29.5` 的 CSS/JS/图标，含分组下拉与 `/swagger/zh_CN.js` 占位脚本；可用 `HostingOptions:AppOptions:SwaggerUiAssetsBaseUrl` 修改资源基址，离线内网可指向自建镜像），`/swagger/{group}/swagger.json` 输出 OpenAPI 文档（`default`/`admin`/`mobile`/`internal`/`open`，`v1` 映射到 `default`，未知分组 404）；`/swagger-resources` 需管理员登录；`SwaggerController` 保留 `/download?documents=` 与 `/jssdk?documents=`。HTTPS 下同样可访问（如 `https://localhost:7000/swagger`，开发证书未信任时需先在浏览器信任或放行）。
- **包与依赖**：OpenAPI 文档由 SAEA.Mvc 的 `SaeaOpenApiGenerator` 基于 `ApiMetadataProvider` 原生生成，`LuBan.Web.Core` 仅依赖 `Microsoft.OpenApi 2.7.5`（纯模型库），已移除 `Swashbuckle.AspNetCore`（连同项目 csproj 的 `Microsoft.AspNetCore.App` 框架引用）以及 `Swashbuckle.AspNetCore.Newtonsoft` 和 `Microsoft.AspNetCore.Authentication.JwtBearer` / `Microsoft.AspNetCore.OpenApi` / `Microsoft.AspNetCore.Mvc.NewtonsoftJson` / `nacos-sdk-csharp.AspNetCore` / `nacos-sdk-csharp.Extensions.Configuration` 旧宿主与配置扩展包（Nacos 仅保留 `nacos-sdk-csharp` 核心包）；`LuBan.Common` 的 UA 解析改用 `UAParser 3.1.47`（不声明 `Microsoft.AspNetCore.App` 框架引用），因此框架内工程及其 NuGet 包消费者均不再传递获得 `Microsoft.AspNetCore.App`。`LuBan.Web.Core` 通过 NuGet 包 `SAEA.MVC 27.1.1.1` 引用 `SAEA.Mvc`，源码构建无需再检出同级 `SAEA` 仓库；原独立适配层项目已移除，`SaeaContext`/`SaeaResultExtensions` 位于 `LuBan.Web.Core/Utils`（命名空间 `LuBan.Web.Core.Utils`），回归测试工程为 `LuBan.Web.Core.Tests`（详见 [LuBan.Web.Core/README.md](LuBan.Web.Core/README.md)）。
- **路由**：支持方法级绝对路由模板（以 `/` 或 `~/` 开头时覆盖类级 `Route` 前缀），并保持 LuBan 的默认谓词约定（getlist/getall 等）。
- **中间件、认证与日志**：JWT 认证在 SAEA `HttpContext.HttpHandleAsync` 中先于全部中间件与路由执行；SAEA 中间件阶段无端点元数据，在线用户/数据范围校验改为全局 Resource 过滤器。`ApiLogMiddleware` 通过 SAEA `HttpContext.FinalResult` 记录正常管线（含 401/403/404/405/400、异常过滤器 4xx/5xx、静态文件重定向）的真实状态与摘要，`FinalResult.Status` 已同步 Range 206/416 与 HEAD 200 等实际最终响应状态，下载日志中的 `statusCode` 与真实响应一致且保留文件名与 `Length` 摘要，`FinalResult` 为空（中间件短路/外层未捕获异常）时回退当前响应状态；SSE/直接写 `ResponseBody` 记 `[stream]`，延迟流式 `FileStreamResult` 记录文件名与 `Length`（无法定位时标记流式大小未知），其它文件/大数据/数据流结果记录文件名与长度；`[NoApiLog]` 请求不读取请求体。SSE、静态文件与直接写 `ResponseBody` 的响应不进入统一 JSON 包装。日志仍保留完整请求头/正文（含凭据），尚未脱敏。
- **文件与上传**：文件上传使用 SAEA `IFormFile`/`IFormCollection`；宿主级请求体上限由 `HostingOptions.AppOptions.MaxRequestSize` 映射到 `MaxRequestBodySize`（无 `[RequestSizeLimit]`/`[DisableRequestSizeLimit]` 特性）；直接返回裸 `Stream`/`byte[]` 会被提前 JSON 序列化，请使用 `File(...)`/`FileStreamResult`/`FileContentResult`。`BaseController.PhysicalFile`/`DownloadAsync`、`SaeaResultExtensions`/`DownloadFileUtil` 与示例控制器下载统一为延迟流式 `FileStreamResult`：不整文件入内存、不进入静态缓存、写出后释放流，支持 Range 206/416、HEAD 无正文、`Content-Length` 与 `Content-Disposition`。`/admin` 静态资源登录校验按解析后的物理路径判断，已修复编码/点路径绕过；SSE 不再声明 `Connection: keep-alive`。
- **请求上下文与绑定**：SAEA 请求结束时使 `AsyncLocal` 租约失效并清理当前异步流，后台任务中的旧上下文返回 null，不再串味；WebSocket/EventStream 连接期间保持上下文可用。模型绑定已支持 `Guid`/`DateTimeOffset`/`TimeSpan`、`ValueTask`/`ValueTask<T>` action、jQuery `a[]`/重复键数组查询与 `?flag` 空值解析。
- **尚未处理的迁移遗留项**：`[FromBody]` 简单类型（String/Number 等）原始 JSON 根值绑定，以及既有非迁移业务问题（`ExtraFileController.Download`、`IPWhiteListFilterAttribute` 空名单、`OnlineUser`/`AraData`、接口日志未脱敏等）。
- 更多实现细节与限制见 [LuBan.Web.Core/README.md](LuBan.Web.Core/README.md)。

---

## 配置示例

### 主配置 (appsettings.json)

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

### 数据库配置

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

### 日志配置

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

> `EnableDb` 控制是否将 API/错误日志写入数据库（需配合 `DbConnectionOptions.DbLogOptions` 使用）。

### Redis 配置

```json
"RedisOptions": {
  "Password": "your-password",
  "Masters": "127.0.0.1:6379",
  "DefaultDatabase": 0,
  "ConnectTimeout": 10000
}
```

> 更多配置（微信、邮件、直播、语音、轻流、云存储等）请参考各子项目的 README。

---

## 统一返回值规范

所有 API 自动返回统一格式：

**成功响应** (HTTP 200)：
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

**业务异常**（HTTP 状态码由错误分类自动推导）：
```json
{
  "code": 11007,
  "type": "Fail",
  "message": "记录不存在",
  "result": null,
  "extras": null,
  "time": "2026-07-11 12:00:00"
}
```

错误分类与 HTTP 状态码映射：
| 分类 | HTTP 状态码 | 场景 |
|------|------------|------|
| Validation | 400 | 参数校验失败 |
| Authentication | 401 | 未登录/认证失败 |
| Authorization | 403 | 无权限 |
| NotFound | 404 | 资源不存在 |
| Conflict | 409 | 数据冲突/重复 |
| Business | 422 | 业务逻辑错误 |
| System | 500 | 系统内部错误 |

**系统异常** (HTTP 500)：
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

## 版本信息

[![NuGet version](https://img.shields.io/nuget/v/LuBan.Web.Core.svg?style=flat-square)](https://www.nuget.org/packages?q=LuBan)
[![License](https://img.shields.io/badge/license-Apache%202-4EB1BA.svg)](https://www.apache.org/licenses/LICENSE-2.0.html)

- **作者**：yswenli
- **联系邮箱**：yswenli@outlook.com
- **目标框架**：.NET 10.0
- **更新频率**：持续迭代

---

## 许可证

本项目采用 Apache License 2.0 授权，详见 [LICENSE](LICENSE)。
