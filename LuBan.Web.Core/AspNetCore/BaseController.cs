/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*机器名称：WALLE
*公司名称：yswenli
*命名空间：LuBan.Web.Core.AspNetCore
*文件名： BaseController
*版本号： V1.0.0.0
*唯一标识：647416bb-c6b2-4821-b0bf-c9dd09999052
*当前的用户域：WALLE
*创建人： WALLE
*电子邮箱：yswenli@outlook.com
*创建时间：2021/8/19 11:15:10
*描述：LuBan.Web.Core.AspNetCore 基础控制器类
*
*=================================================
*修改标记
*修改时间：2026/12/30 18:30:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：迁移到 SAEA.Mvc 宿主、过滤器、结果与认证适配
*
*****************************************************************************/

namespace LuBan.Web.Core.AspNetCore;

/// <summary>
/// LuBan.Web.Core.AspNetCore 基础控制器类
/// </summary>
[ApiResultConvertion]
public abstract class BaseController : Controller
{
    /// <summary>
    /// SAEA.Mvc 宿主环境参数
    /// </summary>
    protected HostEnvironment _env;

    /// <summary>
    /// 应用配置参数
    /// </summary>
    protected HostingOptions _hostingOptions;

    /// <summary>
    /// 框架中基础控制器类
    /// </summary>
    public BaseController()
    {
        _env = WebApp.WebHostEnvironment;
        _hostingOptions = HostingOptions.Default;
        if (_hostingOptions == null || _hostingOptions.AppOptions == null)
        {
            throw new Exception("配置文件读取失败");
        }
    }

    /// <summary>
    /// 当前请求的 SAEA.Mvc 上下文
    /// </summary>
    protected SAEA.MVC.Hosting.HttpContext HttpContext => SAEA.MVC.Hosting.HttpContext.Current as SAEA.MVC.Hosting.HttpContext
        ?? throw new InvalidOperationException("当前请求上下文不可用");

    /// <summary>
    /// 当前请求对象
    /// </summary>
    protected SAEA.Http.HttpRequest Request => HttpContext.Request;

    /// <summary>
    /// 当前响应对象
    /// </summary>
    protected SAEA.Http.HttpResponse Response => HttpContext.Response;

    /// <summary>
    /// 当前登录用户
    /// </summary>
    protected ClaimsPrincipal User => HttpContext.User ?? new ClaimsPrincipal();

    /// <summary>
    /// 当前请求模型状态
    /// </summary>
    protected ModelStateDictionary ModelState => HttpContext.ModelState;

    /// <summary>
    /// 当前请求表单
    /// </summary>
    protected IFormCollection Form => HttpContext.Form;

    /// <summary>
    /// 当前过滤器路由数据；由全局日志过滤器在动作执行前捕获
    /// </summary>
    protected RouteData RouteData => HttpContext.Items.TryGetValue("__LuBanRouteData", out var value) && value is RouteData routeData
        ? routeData
        : new RouteData();

    /// <summary>
    /// 目录路径
    /// </summary>
    protected string ContentPath
    {
        get
        {
            return _env.ContentRootPath;
        }
    }

    /// <summary>
    /// 根据相对地址中获取完整路径
    /// </summary>
    /// <param name="filePath"></param>
    /// <returns></returns>
    protected string GetMapPath(string filePath)
    {
        return WebApp.GetPhysicalPath(filePath);
    }

    /// <summary>
    /// 导入数据，支持excel csv tsv等文件
    /// </summary>
    /// <param name="file"></param>
    /// <returns></returns>
    protected DataTable SaveAsDataTable(IFormFile file)
    {
        return file.SaveAsDataTable();
    }

    /// <summary>
    /// 导入数据，支持excel csv tsv等文件
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="file"></param>
    /// <returns></returns>
    protected List<T> SaveAsModels<T>(IFormFile file) where T : class, new()
    {
        return file.SaveAsModels<T>();
    }

    /// <summary>
    /// 导出列表数据
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="data"></param>
    /// <param name="fileName"></param>
    /// <param name="columnNameList"></param>
    /// <param name="splitStr"></param>
    /// <param name="namePairs"></param>
    /// <returns></returns>
    protected IActionResult ExportFile<T>(IEnumerable<T> data,
            string fileName,
            IEnumerable<string>? columnNameList = null,
            string splitStr = ",",
            IEnumerable<NamePair>? namePairs = null) where T : class, new()
    {
        return DownloadFileUtil.ExportFile(_env, data, fileName, columnNameList, splitStr, namePairs);
    }

    /// <summary>
    /// 导出DataTable数据
    /// </summary>
    /// <param name="data"></param>
    /// <param name="fileName"></param>
    /// <param name="columnNameList"></param>
    /// <param name="splitStr"></param>
    /// <returns></returns>
    protected IActionResult ExportFile(DataTable data,
            string fileName,
            IEnumerable<string>? columnNameList = null,
            string splitStr = ",")
    {
        return DownloadFileUtil.ExportFile(_env, data, fileName, columnNameList, splitStr);
    }

    /// <summary>
    /// 客户端ip
    /// </summary>
    protected string ClientIP
    {
        get
        {
            return HttpContext.GetClientIp();
        }
    }

    /// <summary>
    /// 客户端ip和区域
    /// </summary>
    protected IPRegion IPRegion
    {
        get
        {
            return IPRegion.Parse(ClientIP);
        }
    }

    /// <summary>
    /// 判断是否是ajax
    /// </summary>
    /// <returns></returns>
    protected bool IsAjax()
    {
        return Request.IsAjaxRequest();
    }

    /// <summary>
    /// 序列化
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="t"></param>
    /// <returns></returns>
    protected string? Serialize<T>(T t)
    {
        if (t == null) return null;
        return t.ToJson();
    }

    /// <summary>
    /// 反序列化
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="json"></param>
    /// <returns></returns>
    protected new T? Deserialize<T>(string json)
    {
        return SerializeUtil.Deserialize<T>(json);
    }

    /// <summary>
    /// 返回成功的结果
    /// </summary>
    /// <param name="t"></param>
    /// <param name="code"></param>
    /// <returns></returns>
    protected Success SuccessResult(dynamic t, int code = 200)
    {
        return new Success(t);
    }

    /// <summary>
    /// 返回成功的结果
    /// </summary>
    /// <param name="t"></param>
    /// <param name="code"></param>
    /// <returns></returns>
    protected Success SuccessResult(dynamic t, ErrorDescriptor code) => SuccessResult(t, code.Code);

    /// <summary>
    /// 返回成功的结果
    /// </summary>
    /// <returns></returns>
    protected Success SuccessResult()
    {
        return new Success();
    }

    /// <summary>
    /// 返回错误的结果
    /// </summary>
    /// <returns></returns>
    protected Fail ErrorResult()
    {
        return new Fail();
    }

    /// <summary>
    /// 返回错误的结果
    /// </summary>
    /// <param name="msg"></param>
    /// <returns></returns>
    protected Fail ErrorResult(string msg, int code = 999)
    {
        return new Fail(msg, code);
    }

    /// <summary>
    /// 返回错误的结果
    /// </summary>
    /// <param name="msg"></param>
    /// <param name="code"></param>
    /// <returns></returns>
    protected Fail ErrorResult(string msg, ErrorDescriptor code) => ErrorResult(msg, code.Code);

    /// <summary>
    /// 返回错误的结果
    /// </summary>
    /// <param name="ex"></param>
    /// <returns></returns>
    protected Fail ErrorResult(Exception ex, int code = 999)
    {
        return new Fail(ex, code);
    }

    /// <summary>
    /// 返回错误的结果
    /// </summary>
    /// <param name="ex"></param>
    /// <param name="code"></param>
    /// <returns></returns>
    protected Fail ErrorResult(Exception ex, ErrorDescriptor code) => ErrorResult(ex, code.Code);

    #region SAEA.Mvc 其它内容

    /// <summary>
    /// 返回指定内容结果
    /// </summary>
    /// <param name="text"></param>
    /// <param name="contentType"></param>
    /// <param name="statusCode"></param>
    /// <returns></returns>
    protected async Task<IActionResult> ContentAsync(string text, string contentType = "text/plain", int statusCode = 200)
    {
        var contentResult = new ContentResult(text, Encoding.UTF8, contentType)
        {
            Status = (System.Net.HttpStatusCode)statusCode
        };
        return await Task.FromResult<IActionResult>(contentResult);
    }

    /// <summary>
    /// 返回空结果
    /// </summary>
    /// <returns></returns>
    protected async Task<IActionResult> EmptyAsync()
    {
        return await Task.FromResult<IActionResult>(NoContent());
    }

    /// <summary>
    /// 下载文件，
    /// 用于几m以下的小文件
    /// </summary>
    /// <param name="fileDownloadName">下载时的文件名称</param>
    /// <param name="fileContent">内容字节数组</param>
    /// <returns></returns>
    protected async Task<IActionResult> DownloadAsync(string fileDownloadName,
        byte[] fileContent)
    {
        var memoryStream = new MemoryStream(fileContent);
        return await DownloadAsync(fileDownloadName, memoryStream);
    }

    /// <summary>
    /// 下载文件，
    /// 支持range请求头
    /// </summary>
    /// <param name="physicsFullFileName">内容文件地址</param>
    /// <returns></returns>
    protected async Task<IActionResult> DownloadAsync(string physicsFullFileName)
    {
        var fileInfo = new FileInfo(physicsFullFileName);
        if (!fileInfo.Exists) return NotFound();
        var fileStream = new FileStream(physicsFullFileName, FileMode.Open, FileAccess.Read, FileShare.Read);
        return await DownloadAsync(fileInfo.Name, fileStream);
    }

    /// <summary>
    /// 下载文件,
    /// 支持range请求头
    /// </summary>
    /// <param name="fileDownloadName"></param>
    /// <param name="fileStream"></param>
    /// <returns></returns>
    protected async Task<IActionResult> DownloadAsync(string fileDownloadName, Stream fileStream)
    {
        var contentType = FileTypeUtil.GetHttpContentType(fileDownloadName);
        var length = fileStream.CanSeek ? fileStream.Length : -1;
        try
        {
            if (Request.Headers.TryGetValue("Range", out var rangeHeader) && !string.IsNullOrEmpty(rangeHeader))
            {
                var rangeMatch = Regex.Match(rangeHeader, @"bytes=(\d+)-(\d+)?");
                if (!rangeMatch.Success)
                    return BadRequest("Invalid Range header");

                if (!fileStream.CanSeek)
                    throw new Exception("支持range请求的文件流必须启用UploadOptions:CloudStorageOptions:EnableDownloadCache:true");

                long start = long.Parse(rangeMatch.Groups[1].Value);
                long end = rangeMatch.Groups[2].Success ? long.Parse(rangeMatch.Groups[2].Value) : length - 1;
                if (start < 0 || end >= length || start > end)
                    return BadRequest("Invalid range");

                // SAEA.Mvc 在写出 IFileResult 时按 Range 头自动切片并设置 206/Content-Range
                return await Task.FromResult<IActionResult>(new FileStreamResult(fileStream, contentType, Path.GetFileName(fileDownloadName)));
            }

            // 普通下载（强制附件模式）
            return await Task.FromResult<IActionResult>(new FileStreamResult(fileStream, contentType, Path.GetFileName(fileDownloadName)));
        }
        catch
        {
            fileStream.Dispose();
            throw;
        }
    }

    /// <summary>
    /// 返回跳转结果
    /// </summary>
    /// <param name="url"></param>
    /// <returns></returns>
    protected async Task<IActionResult> RedirectAsync(string url)
    {
        return await Task.FromResult<IActionResult>(Redirect(url));
    }

    /// <summary>
    /// 返回禁止访问结果
    /// </summary>
    /// <returns></returns>
    protected async Task<IActionResult> ForbidAsync()
    {
        return await Task.FromResult<IActionResult>(Forbid());
    }

    /// <summary>
    /// 返回未登录结果
    /// </summary>
    /// <returns></returns>
    protected async Task<IActionResult> UnauthAsync()
    {
        return await Task.FromResult<IActionResult>(Unauthorized());
    }

    /// <summary>
    /// 返回200结果
    /// </summary>
    /// <returns></returns>
    protected async Task<IActionResult> OKAsync()
    {
        return await Task.FromResult<IActionResult>(Ok());
    }

    /// <summary>
    /// 返回404结果
    /// </summary>
    /// <returns></returns>
    protected async Task<IActionResult> NotFoundAsync()
    {
        return await Task.FromResult<IActionResult>(NotFound());
    }

    /// <summary>
    /// 返回物理文件结果
    /// </summary>
    /// <param name="filePath">文件物理路径</param>
    /// <param name="contentType">响应内容类型</param>
    /// <param name="fileDownloadName">下载文件名；为空时不写 Content-Disposition</param>
    /// <returns>文件结果；文件不存在时返回 404</returns>
    protected ActionResult PhysicalFile(string filePath, string contentType, string? fileDownloadName = null)
    {
        if (!FileUtil.Exists(filePath)) return NotFound();
        return new FileResult(filePath, HttpContext.IsStaticsCached, fileDownloadName)
        {
            ContentType = contentType
        };
    }

    #endregion

    #region jwt

    /// <summary>
    /// 创建快捷的jwt token
    /// </summary>
    /// <param name="userId"></param>
    /// <param name="tenantId"></param>
    /// <param name="openId"></param>
    /// <param name="tokenExpire"></param>
    /// <returns></returns>
    protected string CreateJwtToken(long userId, long tenantId, string openId, int tokenExpire = 7200)
    {
        return JwtExtention.CreateJwtToken(userId, tenantId, openId, tokenExpire);
    }

    /// <summary>
    /// 创建快捷的jwt token
    /// </summary>
    /// <param name="user"></param>
    /// <param name="openId"></param>
    /// <param name="tokenExpire"></param>
    /// <returns></returns>
    protected string CreateJwtToken(DbUser user, string openId, int tokenExpire = 7200)
    {
        return JwtExtention.CreateJwtToken(user, openId, tokenExpire);
    }

    /// <summary>
    /// 创建快捷的jwt token
    /// </summary>
    /// <param name="userId"></param>
    /// <param name="tokenExpire"></param>
    /// <returns></returns>
    public static string CreateJwtToken(long userId, int tokenExpire = 7200)
    {
        return JwtExtention.CreateJwtToken(userId, tokenExpire);
    }

    #endregion

    #region sse

    /// <summary>
    /// 发送SSE流数据
    /// </summary>
    /// <param name="msg">SSE数据流</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns></returns>
    protected static async Task SendSseStreamAsync(string msg, CancellationToken cancellationToken = default)
    {
        using var ss = new SseStream(msg);
        await ss.SendAsync(cancellationToken);
    }

    /// <summary>
    /// 发送SSE流数据
    /// </summary>
    /// <param name="stream">SSE数据流</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns></returns>
    protected static async Task SendSseStreamAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        using var ss = new SseStream(stream);
        await ss.SendAsync(cancellationToken);
    }

    #endregion

    #region RedisClient

    /// <summary>
    /// 获取RedisClient
    /// </summary>
    /// <param name="sectionName"></param>
    /// <returns></returns>
    /// <exception cref="Exception"></exception>
    protected RedisClient GetRedisClient(string sectionName = "RedisOptions")
    {
        var redisOptions = NacosConfigUtil.Read<RedisOptions>(sectionName);
        if (redisOptions == null) throw new Exception($"在appsettings.json内未找到名称为{sectionName}的redis配置");
        return RedisClientBuilder.Build(redisOptions);
    }

    #endregion

    /// <summary>
    /// 获取服务缓存
    /// </summary>
    protected IServiceCache ServiceCache
    {
        get
        {
            return ServiceCacheExtention.ServiceCache;
        }
    }

}
