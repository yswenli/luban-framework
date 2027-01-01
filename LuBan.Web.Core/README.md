[English](README.en.md) | 中文

# LuBan.Web.Core

> **作者**: yswenli | **联系邮箱**: yswenli@outlook.com | **代码仓库**: [https://github.com/yswenli/luban-framework](https://github.com/yswenli/luban-framework)

> **一行代码启动企业级 API 服务——SAEA.Mvc 宿主、JWT、Swagger、多租户、审批流全内置。**

---

**Related Projects**: [LuBan.Framework](../README.md) | [LuBan.Common](../LuBan.Common/README.md) | [LuBan.Logging](../LuBan.Logging/README.md) | [LuBan.Orm](../LuBan.Orm/README.md) | [LuBan.Redis](../LuBan.Redis/README.md) | [LuBan.Service](../LuBan.Service/README.md) | [LuBan.EventBus](../LuBan.EventBus/README.md) | [LuBan.ApprovalFlow](../LuBan.ApprovalFlow/README.md) | [LuBan.Wechat](../LuBan.Wechat/README.md) | [LuBan.AIAgent](../LuBan.AIAgent/README.md) | [LuBan.AIFlow](../LuBan.AIFlow/README.md)

---

## 为什么选择 LuBan.Web.Core？

你是否厌倦了每个新项目都要重复配置 JWT 认证、Swagger 分组、全局异常处理、统一响应格式、多租户数据库路由？  
LuBan.Web.Core 把这些"脏活累活"全部封装为一行启动代码，让你专注于业务逻辑。

---

## 快速预览

```csharp
// Program.cs — 只需两行即可启动完整 API 服务
WebApp.RunWebHost(args);

// 或异步方式
await WebApp.RunWebHostAsync(args);
```

就这么简单。框架会自动读取 `appsettings.json` 中的 `HostingOptions` 配置，创建 `SAEA.Mvc` 的 `SAEAMvcApplication`，完成 DI 注册、中间件管道搭建、数据库初始化、后台任务启动等全部工作。SignalR 已移除，实时推送统一使用 SSE。

---

## 技术栈 & 依赖

| 类别 | 组件 | 说明 |
|------|------|------|
| 运行时 | .NET 10.0 | SAEA.Mvc 自托管 HTTP 宿主（不再使用 ASP.NET Core 宿主/Kestrel） |
| 宿主适配 | SAEA.Mvc + LuBan.Web.Core.Utils | 通过 NuGet 包引用 `SAEA.MVC 27.1.1.1`；`SaeaContext`/`SaeaResultExtensions` 位于 `LuBan.Web.Core/Utils` |
| API 文档 | SAEA.Mvc 原生 OpenAPI 生成 + Microsoft.OpenApi 2.7.5 | OpenAPI 文档由 `SaeaOpenApiGenerator` 基于 `ApiMetadataProvider` 生成，仅依赖纯模型库 `Microsoft.OpenApi 2.7.5`；Swagger UI 页面引用 jsDelivr 上 `swagger-ui-dist@5.29.5` 的 CSS/JS（可用 `SwaggerUiAssetsBaseUrl` 改基址，离线内网可指向自建镜像） |
| 缓存 | LuBan.Redis | Redis 分布式缓存 & 锁 |
| 系统服务 | Microsoft.Extensions.Hosting.Systemd / Microsoft.Extensions.Hosting.WindowsServices | 保留依赖包；SAEA 宿主不会自动调用 `UseWindowsService`/`UseSystemd` |
| 审批流 | LuBan.ApprovalFlow | 内置审批流引擎 |
| 报表导出 | LuBan.Reporting | Excel/CSV 导出 |
| 云存储 | LuBan.CloudStorage | 对象存储集成 |
| 日志 | LuBan.Logging | 基于 Microsoft.Extensions.Logging 的文件日志 Provider，支持 100MB/跨天滚动 |
| 公共基础 | LuBan.Common | 统一响应（`Result` / `Success` / `Fail`）、分页、加解密与通用工具 |
| 数据访问 | LuBan.Orm | 实体基类与仓储基类，供 `DbRepository<TEntity>` 继承使用 |
| 后台任务 | LuBan.Service | 作业宿主、配置与日志（`JobsController` 的服务端支撑） |
| AI Agent | LuBan.AIAgent | 连接器抽象与通用外部 MCP 接入 |
| 语音 | LuBan.Speech | 语音识别/合成能力 |

---

## 安装

```bash
dotnet add package LuBan.Web.Core
```

> **源码构建与打包说明**：`LuBan.Web.Core` 通过 NuGet 包 `SAEA.MVC`（27.1.1.1，`netstandard2.0`，来自私有源）引用 `SAEA.Mvc`，从源码构建 `LuBan.Web.Core` 无需再检出同级 `SAEA` 仓库。原独立适配层项目已移除，`SaeaContext`/`SaeaResultExtensions` 已合并到 `LuBan.Web.Core/Utils`（命名空间 `LuBan.Web.Core.Utils`）；`LuBan.Orm` 以 `PrivateAssets="all"` 引用同一 `SAEA.MVC` 包。`LuBan.Web.Core` 打包产物会生成对 `SAEA.MVC` 的包依赖。
>
> **测试工程**：共享的 MSTest 回归用例位于 `LuBan.Web.Core.Tests`（原独立适配层测试已迁移并补充延迟流式、Range/HEAD、日志与合并类型用例），运行 `dotnet test LuBan.Web.Core.Tests/LuBan.Web.Core.Tests.csproj -c Release`。

---

## 配置

在 `appsettings.json` 中添加核心配置：

```json
{
  "HostingOptions": {
    "ServiceName": "我的API服务",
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

### LuBan Agent 接入

框架在标准启动链（`WebApp.RunWebHost`）中会自动尝试注册 LuBan Agent，配置按以下顺序解析：

1. `db_config` 表中 `Code = sys-luban-framework:aiagent` 的记录，`Value` 为与 `LuBanAgent` 节结构一致的 JSON；
2. 上述记录不存在时，回退宿主配置（`appsettings.json` 的 `LuBanAgent` 节、环境变量）；
3. 两处都没有、或内容不完整/不合法 → **不启用**，站点照常启动，控制台输出一条黄字原因。

```json
{
  "LuBanAgent": {
    // 绝对路径，或相对站点内容根（ContentRootPath，即网站根目录）的路径
    "WorkspaceRoot": ".",
    // 可省略；省略时取 Models 数组第一项
    "DefaultModel": "deepseek:deepseek-chat",
    "Models": [
      {
        "Provider": "deepseek",
        "Model": "deepseek-chat",
        "ApiKey": "sk-***",
        // 可省略，但仅当 Provider 有内置默认地址时安全（deepseek/openai/kimi/ollama 等）；
        // 自建网关、代理或内置表外的 Provider 必须显式配置，否则会落到 OpenAI 默认端点
        "BaseUrl": "https://api.deepseek.com/v1/"
      }
    ]
  }
}
```

校验口径：

- `Models` 为数组，每项 `Provider` 非空（大小写不敏感；内置表之外的自定义 Provider 也允许），`Model` / `ApiKey` 非空，`BaseUrl` 若给出必须是合法 http(s) 地址；
- **内置 Provider 可省略 `BaseUrl`**，省略时取内置地址（见 `ProviderDefaults`）；内置项本身没有内置地址（如 `azure` / `claude` / `gemini`）时 `Endpoint` 为 null，OpenAI SDK 会落到 `https://api.openai.com/v1/`，并输出一条 `ChatClientFactoryWarning`；
- **内置表之外的 Provider（自建网关、代理、未收录厂商）必须显式配置 `BaseUrl`**，如 `"Provider": "internal-llm"` 配 `"BaseUrl": "http://10.10.0.147:11689/v1"`；缺 `BaseUrl` 的会在启动期判定「不启用」并给出原因，不会静默打到 OpenAI 默认端点；
- 同一 Provider 可配置多个模型，但 `ApiKey` / `BaseUrl` 必须一致，否则该 Provider 不注册；
- `DefaultModel` 可省略（省略取数组第一项）；一旦给出，必须是 `provider:model` 且命中 `Models` 中某项；
- `WorkspaceRoot` 支持绝对路径与相对路径：相对值以站点 `ContentRootPath` 为基准，非 Web 宿主（如单元测试）回退到程序目录；
  注意 **Windows 上以 `/` 开头的值算绝对路径**（`/aiagent` → 当前盘根 `D:\aiagent`），要落站点内请写 `aiagent` 或 `./aiagent`；

> 升级提示：旧版的扁平对象写法（`"Models": { "Provider": ... }`）不再支持，需改为数组。

关闭方式：删除 `LuBanAgent` 节且不配置 `db_config` 记录即可（不存在"只关一半"的开关）。Agent 初始化失败只降级为不启用，不会导致 Web 应用启动失败。

---

## 功能全景

### 启动入口

| API | 说明 |
|-----|------|
| `WebApp.RunWebHost(args)` | 同步启动 Web 服务（内部创建 `SAEAMvcApplication`） |
| `WebApp.RunWebHostAsync(args)` | 异步启动 Web 服务 |
| `WebApp.HostingOptions` | 获取全局配置 |
| `WebApp.HttpContext` | 静态获取当前 SAEA 请求上下文（`SAEA.MVC.Hosting.HttpContext`） |
| `WebApp.WebHostEnvironment` | 获取 SAEA 宿主环境（`HostEnvironment`） |
| `WebApp.User` | 静态获取当前 JWT 用户 |
| `WebApp.ServiceCache` | 获取缓存服务实例 |
| `WebApp.RootPath` | 站点根目录路径 |
| `WebApp.GetPhysicalPath(...)` | 获取物理文件路径 |

### 控制器继承体系

框架提供 6 种基类控制器，覆盖不同接入场景：

```
BaseApiController       — JWT 认证，路由 api/，Swagger 分组 default
├── BaseAdminController — 管理端，路由 api/admin/，分组 admin，需角色授权
├── BaseMobileController— 移动端，路由 api/mobile/，分组 mobile
├── BaseInternalController — 内部接口，路由 api/internal/，分组 internal
└── BaseOpenController  — 开放接口，路由 api/open/，分组 open，匿名 + 防重放 + OpenAPI 令牌

BaseWebController       — Cookie 认证，管理后台 Web 页面
```

### 认证 & 授权

- **JWT 认证**：`JwtConfigureService` 自动配置，`SessionUser` 获取当前用户
- **角色访问控制**：`[ForbiddenAccess]` 限制管理端、`[AllowAccess]` 放行移动端/内部接口
- **Open API 认证**：`[OpenApiAccess]` 基于 refresh/access token 的开放接口鉴权
- **内部服务接口认证**：`[InternalApiAccess]` 只需传入 Bearer {RefreshToken}，供内部服务间调用，无需走完整 AccessToken 流程
- **Cookie Web 认证**：`[WebLoginAuth]` 用于管理后台页面

### 统一响应格式

所有 API 返回统一结构（由 `ApiResultConvertionAttribute` 自动包装）：

```json
{
  "code": 200,
  "type": "Success",
  "message": "OK",
  "result": { ... },
  "time": "2026-10-30 16:00:00"
}
```

- `type` 取 `Success` / `Fail`，`message` 成功时为 `OK`；
- `time` 为 `yyyy-MM-dd HH:mm:ss` 格式的**字符串**（由 `DateTimeJsonConverter` 统一序列化）；
- `extras` 默认为 `null`，序列化时忽略 null 字段，因此通常**不会出现**，可省略。

### 核心中间件 & 过滤器

| 组件 | 说明 |
|------|------|
| `ErrorHandlingMiddleware` | 全局异常捕获，统一错误响应 |
| `OnlineUserMiddleware` | 在线用户统计与管理 |
| `AraParameterFilterAttribute` | 防重放攻击（时间戳 + 签名） |
| `DistributedLockAttribute` | Redis 分布式锁，防止并发重复操作；构造参数 `(lockName, variableType, variableName, timeout=10000ms, maxRetries=5, dbIndex=0)`，变量段由 `EnumVariableType`（`Query`/`Form`/`Route`/`Header`/`Cookie` 按 `VariableName` 取值，`ContextUser` 取当前用户 ID）拼到锁 Key 后 |
| `OutputCacheAttribute` | 接口输出缓存 |
| `CacheableAttribute` | 声明式缓存 |
| `CacheClearAttribute` | 缓存清除 |
| `IPWhiteListFilterAttribute` | IP 白名单过滤 |
| `DataScopePermissionFilter` | 数据权限（本人/部门/组织/全部），**静态辅助类**，非过滤器特性，用于生成/校验数据权限范围 |
| `IgnoreDataScopePermissionAttribute` | 挂在类或方法上跳过数据权限校验 |
| `InputArgsValidateActionFilterAttribute` | 入参自动校验 |

### 多租户数据库

`DbRepository<TEntity>` 自动从 JWT 中解析租户 ID，路由到对应数据库：

```csharp
// 自动根据当前用户租户选择数据库连接
var repo = new DbRepository<SysUser>();
var users = await repo.GetListAsync();

// 切换实体仓储
var userRepo = repo.Change<SysRole>();
```

### Swagger 分组文档

自动生成 5 组 API 文档：`default`、`admin`、`mobile`、`internal`、`open`，支持 Markdown 导出和 JS SDK 生成。

- `/swagger`：自托管 UI 页面（输出 HTML，引用 jsDelivr 上 `swagger-ui-dist@5.29.5` 的 CSS/JS/图标，含分组下拉；`SwaggerUiAssetsBaseUrl` 可改资源基址，离线内网可指向自建镜像；`/swagger/zh_CN.js` 为占位脚本，仓库未提供原中文化脚本）。
- `/swagger/{group}/swagger.json`：OpenAPI 文档；`v1` 映射到 `default`，未知分组返回 404。
- `/swagger-resources`：`CommonController.SwaggerGroups`，需超级管理员登录。
- `/download?documents=<group>`、`/jssdk?documents=<group>`：由 `SwaggerController` 生成 Markdown 文档与 JS SDK。

### 其他能力

- **后台任务**：`JobsController` + `JobServiceLoader` 管理定时任务，支持运行时动态更新 Cron 表达式
- **健康检查**：`HealthCheckService` 支持企业微信机器人告警
- **SSE 流式输出**：`SseStream` 服务端推送；`SseEventWriter` / `SseEventPump` 写命名事件帧（`event: <name>` + 单行 JSON `data:`）并在空闲时发注释心跳，序列化复用 LuBan 配置的 `MvcJson.Options`
- **Agent 会话归属**：`WebAgentSessionRegistry`（`LuBan.Web.Core.AIAgent`）按登录用户维护「最后一次会话」并校验会话归属，避免单例 `ISessionManager` 的进程级指针被多用户互相覆盖
- **文件上传下载**：`UploadFileUtil` / `DownloadFileUtil` / `SaeaResultExtensions`（均在 `LuBan.Web.Core/Utils`）/ `ExtraFileController`
- **图形验证码**：内置验证码生成
- **API 压测**：`CommonController.StressTest`
- **系统服务部署**：保留 `Microsoft.Extensions.Hosting.WindowsServices`/`Systemd` 依赖包，SAEA 宿主未自动挂接，需要自行扩展

### 后台任务 Cron 管理

`JobsController` 提供以下端点（**全部为 `[HttpPost]`**），支持运行时查询和动态更新任务配置：

| 方法 | 端点 | 说明 |
|------|------|------|
| POST | `api/admin/Jobs/GetJobCron?name=xxx` | 查询任务的 Cron 表达式 |
| POST | `api/admin/Jobs/GetJobNextOccurrence?name=xxx` | 查询任务的下一次执行时间 |
| POST | `api/admin/Jobs/GetJobConfigs` | 查询全部作业配置 |
| POST | `api/admin/Jobs/UpdateJobConfig?name=xxx&cron=...&isEnabled=...&remark=...` | 更新作业配置：Cron 变更即时生效，`isEnabled` 变更会启停作业 |

参数均为查询串/表单绑定（`UpdateJobConfig(name, cron, isEnabled, remark)`，后三个可空）。

Cron 表达式为 6 段秒级格式（`秒 分 时 日 月 周`），使用 [Cronos](https://www.nuget.org/packages/Cronos/) 解析。

---

## SAEA.Mvc 宿主、Swagger 与已知限制

### 宿主与启动

- `WebApp.RunWebHost(args)` 通过 `ServiceHost` 创建 `SAEA.Mvc` 的 `SAEAMvcApplication`，不再使用 ASP.NET Core 最小宿主、Kestrel、`AddControllers`、`UseEndpoints`、`UseAuthentication` 或 SignalR。
- 监听地址优先级：命令行 `--urls`（`;`/`,` 分隔，可多地址）> `HostingOptions.AppOptions.Urls`；`OpenUrl` 取最后一个地址。
- **HTTPS 与证书**：`https://` 地址会在 `Start` 前通过 SAEA `UseSsl` 启用 TLS；`http://` 与 `https://` 不能混配（SAEA `UseSsl` 对所有监听端口生效，混配会在启动期抛出 `NotSupportedException`）。证书按顺序解析：1) `Kestrel:Certificates:Default:Path`（可选 `Password`，相对路径基于内容根；也支持环境变量 `Kestrel__Certificates__Default__Path` / `Kestrel__Certificates__Default__Password` 或命令行配置），配置了路径但文件缺失/无法加载时启动期抛出明确异常且不回退；2) 当前用户证书库中有效、带私钥、主题为 `CN=localhost` 的最新开发证书（可用 `dotnet dev-certs https --trust` 生成并信任，避免浏览器证书告警）；3) 都找不到时启动失败，不会静默按明文监听 `https://` 端口。当前固定 TLS 1.2：SAEA 的 TLS 1.3 对 RSA 证书的签名方案会被现代客户端拒绝，待 SAEA 修复后再开放 TLS 1.3。
- 内容根为当前工作目录，静态目录仍为 `wwwroot` 与 `HostingOptions.AppOptions.StaticPaths`；请求体上限由 `HostingOptions.AppOptions.MaxRequestSize` 映射为 `SAEAMvcApplicationConfig.MaxRequestBodySize`（超过 `int.MaxValue` 的值会被截断到上限）。
- 宿主环境：`SAEAMvcApplicationConfig.EnvironmentName` 只由命令行 `--environment <值>`（优先级最高）与 `SAEA_ENVIRONMENT`/`DOTNET_ENVIRONMENT`/`ASPNETCORE_ENVIRONMENT` 决定，都未设置时为 `Production`；不会用 `HostingOptions:Environment`（业务环境标识）反向选择 `appsettings.{env}.json`，默认启动只加载 `appsettings.json`，显式 `--environment dev` 仍加载 `appsettings.dev.json`。`EnvironmentUtil.GetEnvironment()` 保持原优先级（含配置回退）供上传目录等业务环境使用。
- 静态文件后台目录校验：`/admin` 登录跳转基于 SAEA 解析后的 `StaticFileResponseContext.PhysicalPath` 与规范化的 `wwwroot/admin` 目录比较（目录分隔符边界、Windows 忽略大小写），不再用原始未解码 URL 前缀判断，`/admin%2Findex.html`、`/./admin/index.html` 等编码/点路径不能绕过。
- DI：`StartupUtil.ConfigureServices` 与 `SAEAMvcApplication.Start()` 共用同一个 `IServiceProvider`；启动后以 `DiContainer.Instance` 暴露（请求内优先解析当前 SAEA 请求作用域服务）。移除了 `IHttpContextAccessor`，静态上下文请使用 `WebApp.HttpContext` 或 `LuBan.Web.Core.Utils.SaeaContext.Current`。启动任一阶段失败会回滚已启动的托管服务与后台组件、停止宿主，并把全局 `DiContainer` 复位为新的未构建容器，不保留已释放的 provider。
- 托管服务与停止：SAEA 不会自动运行 `IHostedService`，`ServiceHost` 在启动后手动启动、停止时逆序停止（包括 Nacos 配置初始化器）。`Console.CancelKeyPress`、`AppDomain.ProcessExit` 与非 Windows 平台的 POSIX `SIGTERM`/`SIGINT` 共用幂等停止流程，保证 `Stopping -> StopHostedServices -> app.Stop -> Stoped` 只执行一次并注销处理器，正常停止后同样复位全局 `DiContainer`；`UseWindowsService`/`UseSystemd` 仍未自动挂接。
- 中间件顺序映射：partial request -> Swagger -> `ErrorHandlingMiddleware` -> `ApiLogMiddleware` -> CORS -> 静态文件 -> SAEA 管线（路由/授权/过滤器/动作）-> ServerInfo。JWT 认证在 SAEA `HttpContext.HttpHandleAsync` 中先于全部中间件与路由执行，不是位于静态文件之后。
- 路由：支持方法级绝对模板（以 `/` 或 `~/` 开头覆盖类级 `Route` 前缀）；启用 `UseDefaultMethodConvention()` 保持 LuBan 的动词推断（GET/POST/PUT/DELETE/PATCH，含 getlist/getall 等双词动词）。`[ApiController]` 已移除，参数校验失败由全局 `InputArgsValidateActionFilterAttribute` 返回统一 `Fail` JSON。

### JSON 与结果

- `WebApp.EnsureMvcJsonConfigured()` 在首次序列化前配置 `MvcJson.Options`：camelCase、DictionaryKeyPolicy=null、字符串/数字互转、忽略 null、允许尾逗号、忽略循环引用、不转义中文、不缩进、日期格式 `yyyy-MM-dd HH:mm:ss`。
- 统一包装由 `ApiResultConvertionAttribute` 处理：`ObjectResult`（`Ok`/`StatusCode`/`BadRequest` 等）保留状态码并按旧规则包装为 `Success`；`JsonResult`/`ContentResult` 保留已有状态码；`File`/`Redirect`/`Empty` 透传。同一结果会经过类级与全局两层转换，二次转换不会重置状态码。
- 对 SAEA `ActionInvoker` 提前序列化出的 `JsonResult`（原始对象保存在 `JsonResult.Value`），当动作声明返回类型不是显式 `JsonResult`/`IActionResult` 时会先执行 `UrlUpdateHelper.UpdateUrlsAsync(Value)` 再按 `MvcJson` 重新序列化正文，恢复 `[NewUrl]` 云存储临时 URL 刷新，并保留 `Status`/`ContentType`；显式返回 `JsonResult`/`IActionResult` 时不改写调用方结果。
- 异常由全局 `ApiLogAttribute` 异常过滤器处理：会先解包 SAEA 的 `AggregateException`/`TargetInvocationException`；`FriendlyException` 返回对应 HTTP 状态与 `Fail` JSON，`JsonException`/`BadHttpRequestException` 返回 400，其余返回 500 固定文案；响应已开始时不再写出。`ErrorHandlingMiddleware` 对管线上层异常提供同样的分类兜底。
- 已知限制：SAEA 会把非 `IActionResult` 的普通/`Stream`/`byte[]` 返回值提前序列化为 `JsonResult`，因此控制器应返回 `Result` 或显式结果类型；需要返回二进制请使用 `File(...)`/`FileStreamResult`/`FileContentResult`。

### Swagger 实现与限制

- OpenAPI 文档由 SAEA.Mvc 的 `SaeaOpenApiGenerator` 基于 `ApiMetadataProvider` 生成，`LuBan.Web.Core` 仅依赖纯模型库 `Microsoft.OpenApi 2.7.5`；已移除 `Swashbuckle.AspNetCore`（连同项目 csproj 的 `Microsoft.AspNetCore.App` 框架引用，源码不再使用 ASP.NET Core 类型）、`Swashbuckle.AspNetCore.Newtonsoft`（JSON 走 STJ）以及旧 `Microsoft.AspNetCore.Authentication.JwtBearer` / `Microsoft.AspNetCore.OpenApi` / `Microsoft.AspNetCore.Mvc.NewtonsoftJson` / `nacos-sdk-csharp.AspNetCore` 包；`nacos-sdk-csharp.Extensions.Configuration` 也已移除（其 net6.0/net8.0 资产声明了 `Microsoft.AspNetCore.App` 框架引用，实际只用到 `nacos-sdk-csharp` 核心包的 `AddNacosV2Config`），`LuBan.Common` 的 UA 解析由 `UAParser.Core 4.0.7` 改为 `UAParser 3.1.47`（不声明框架引用），因此仓库内工程及其 NuGet 包消费者均不再传递引入 `Microsoft.AspNetCore.App`。原有 `Swagger/*` 过滤器改为实现 SAEA 的 `IOpenApiOperationFilter`，XML 注释、分组、安全定义保持工作。
- UI 不使用 ASP.NET Core 的 `UseSwaggerUI` 中间件，而是由 SAEA 中间件直接输出自定义 HTML，Swagger UI 的 CSS/JS/图标引用 jsDelivr 上 `swagger-ui-dist@5.29.5`（基址取自 `HostingOptions.AppOptions.SwaggerUiAssetsBaseUrl`，为空时回退该默认地址，离线内网可指向自建镜像）；`/swagger/zh_CN.js` 仍为 200 占位脚本。内联初始化脚本中的 `"urls.primaryName"` 使用带引号的合法 JS 对象键，分组名与标题经 JSON 序列化转义；HTTP/HTTPS 下均可用（如 `https://localhost:7000/swagger`，开发证书未信任时需先在浏览器信任或放行）。
- `/swagger/{group}/swagger.json` 支持 `default`/`admin`/`mobile`/`internal`/`open`，`v1` 映射到 `default`，未知分组返回 404；`/swagger-resources` 需要超级管理员登录；`/download`、`/jssdk` 由 `SwaggerController` 提供。文档生成异常只记录完整异常日志，对外返回通用 500 文本，不回显异常消息。

### 中间件、认证与日志限制

- SAEA 中间件执行时尚未路由，`HttpContext` 无端点元数据：`OnlineUserMiddleware` 与 `LuBanOrmMiddleware` 改为全局 Resource 过滤器，保留 `AllowAnonymous`/`IgnoreDataScopePermission` 语义。
- `ApiLogMiddleware` 在 `await next` 后优先读取 SAEA `HttpContext.FinalResult` 记录最终状态码与响应摘要，覆盖正常动作结果、401/403/404/405/400、异常过滤器产出的 4xx/5xx、静态文件重定向以及文件/大数据结果的 Range 206/416 与 HEAD 200 等场景（`FinalResult.Status` 已同步实际最终响应状态，下载日志 `statusCode` 与真实响应一致并保留文件名与 `Length` 文案）；`FinalResult` 为空（中间件自行短路或外层未捕获异常）时回退 `HttpContext.Items` 标记与 `Response.Status`，最外层未捕获异常在中间件 `finally` 阶段仍可能回退为当前状态 200，由外层 `ErrorHandlingMiddleware` 错误日志兜底。响应暂不包装响应流：SSE/直接写 `ResponseBody` 记 `[stream]`；延迟流式 `FileStreamResult` 记文件名与构造时 `Length`（可定位流为 `下载文件：name，大小：N bytes`，不可定位流记为 `下载文件：name（流式，大小未知）`），`FileContentResult`/`FileResult`/`BigDataResult`/`DataResult` 记文件名/长度或 `[file]`，不读取大正文到日志。
- `ApiLogMiddleware` 将请求体读取延后到 `await next` 之后且仅在非 `[NoApiLog]` 分支执行，`[NoApiLog]` 动作不会读取/缓冲请求体；普通请求按文本读取后复位流位置（multipart/二进制仅记元信息）。若 `[NoApiLog]` 请求在动作前被授权/资源过滤器短路，标记尚未写入时仍可能记录该次拒绝日志。
- 日志记录包含完整请求头与请求正文（含登录口令、Bearer Token），属于既有安全债务，尚未做脱敏。
- JWT：`ConfigureJwtBearer` 通过 SAEA `UseJwtBearer` 配置；`base64:` 前缀的密钥会剥离前缀后作为 UTF-8 明文交给 SAEA，与 `JwtEncryption` 互认；时钟偏差 30 秒；未认证 401 JSON、已认证但用户不存在/禁用 403 JSON 由 `AuthorizationResultHandler` 返回。
- Cookie 登录 `WebLoginAuth` 通过适配层 `GetCookie/AppendCookie/DeleteCookie` 实现；`SignatureAuthentication*` 仅保留选项/上下文骨架，仓库内没有原 `SignatureAuthenticationHandler` 实现。

### 文件/上传/SSE

- 上传使用 SAEA `IFormFile`/`IFormCollection`/`IFormFileCollection`；`UploadFileUtil` 与文件导出/下载功能保持。物理文件/流/文本导出统一切换到延迟流式 `FileStreamResult`（由 SAEA.Mvc 延迟写出）：构造时不读取也不关闭数据流、不整文件入内存、不进入静态资源缓存，响应写出后自动释放流（未写出时由 `IDisposable` 兜底释放）；支持 Range 206/416、HEAD 无正文、`Content-Length` 与 `Content-Disposition`。`BaseController.DownloadAsync`/`PhysicalFile`、`SaeaResultExtensions`/`DownloadFileUtil`、`ExtraFileController`/`FileController`/`FileAdminController` 走同一语义，物理文件不存在返回 404，流/导出为空返回空结果。
- 请求上下文：SAEA 在每个请求结束时使 `AsyncLocal` 租约失效并清理当前异步流，后台任务中旧上下文读取返回 null，不再读取到被复用的上下文或下一请求；WebSocket 升级与 `EventStream` 在连接期间保持上下文可用。请求体/查询解析补齐 `Guid`/`DateTimeOffset`/`TimeSpan` 简单类型、`ValueTask`/`ValueTask<T>` action、jQuery `a[]`/重复键数组查询绑定以及 `?flag` 无等号查询串空值解析。
- 复杂 `[FromForm]` 模型绑定只填充标量字段，不自动写入模型中的 `IFormFile`/`List<IFormFile>` 属性；这类模型需从 `HttpContext.Form.Files` 懒读取（可参考示例项目 `WebApplication1` 的 `EMailInput.Files`）。
- 没有 `[RequestSizeLimit]`/`[DisableRequestSizeLimit]` 对应特性，使用宿主级 `MaxRequestBodySize`；`SseStream`/`SseEventWriter` 直接写入 SAEA `ResponseBody`/`Response.Headers`，支持取消与心跳。SAEA 当前不实现 chunked/无长度长连接语义，因此 SSE 不再声明 `Connection: keep-alive`（由底座按连接策略填写 `close` 或省略），保留 `Cache-Control: no-cache` 与 `X-Accel-Buffering: no`。
- 尚未处理的已知审计遗留项：`[FromBody]` 简单类型（String/Number 等）原始 JSON 根值绑定；以及既有非迁移问题（`ExtraFileController.Download` 可读内容根任意文件、`IPWhiteListFilterAttribute` 空名单短路、`OnlineUser`/`AraData`、接口日志未脱敏等）。

---

## 代码示例

### 自定义业务控制器

```csharp
// 管理端接口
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

// 移动端接口
public class OrderController : BaseMobileController
{
    [HttpPost]
    // 锁 Key = "order" + "_" + 查询参数 userId 的值，如 order_1001
    [DistributedLock("order", EnumVariableType.Query, "userId", timeout: 5000)]
    public async Task<ApiResult> CreateOrder([FromBody] OrderInput input)
    {
        // 业务逻辑
        return Success();
    }
}

// 开放接口（匿名访问 + 防重放 + OpenAPI 令牌）
public class DataSyncController : BaseOpenController
{
    [HttpPost]
    public async Task<ApiResult> SyncData([FromBody] SyncInput input)
    {
        return Success();
    }
}

// 内部服务接口（只需 Bearer {RefreshToken}）
public class InternalApiController : BaseInternalController
{
    [InternalApiAccess]
    [HttpPost]
    public async Task<ApiResult> GetData([FromBody] GetDataInput input)
    {
        // 无需 AccessToken，直接使用 RefreshToken 认证
        return Success();
    }
}
```

### 注册启动事件

```csharp
WebApp.OnStarted += () =>
{
    Console.WriteLine("服务已启动，执行自定义初始化...");
};

WebApp.RunWebHost(args);
```

### 命令行参数

```bash
# 指定监听地址
dotnet run --urls "http://0.0.0.0:5000;http://0.0.0.0:5001"

# 指定 FFmpeg 路径（启用视频缩略图）
dotnet run --ffmpeg "c:/bin/ffmpeg.exe"

# 指定运行环境
dotnet run --environment Production
```

---

## 小贴士

1. **启动前检查**：确保 `appsettings.json` 中 `HostingOptions` 配置完整，特别是 `ServiceName`、`Domain`、`AppOptions.Urls`
2. **多租户**：JWT 中需包含 `TenantId` Claim，否则默认使用主库
3. **开放接口**：`BaseOpenController` 同时要求 `[AllowAnonymous]` + `[OpenApiAccess]` + `[AraParameterFilter]`，缺一不可
4. **内部服务接口**：使用 `[InternalApiAccess]` 标签时，只需传入 `Bearer {RefreshToken}`，无需获取 AccessToken
5. **后台任务**：通过 `BackgroundJobNames` 可精确控制启用哪些后台任务，空列表则全部启用
6. **审批流联动**：当 `ApprovalFlowOptions.AutoApproval = true` 时，`FlowEngine` 会随服务自动启停

---

## 许可证

Copyright (c) yswenli.

Licensed under the [Apache License 2.0](../LICENSE).
