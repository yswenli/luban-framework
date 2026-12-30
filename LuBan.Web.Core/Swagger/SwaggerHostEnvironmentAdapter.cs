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
*命名空间：LuBan.Web.Core.Swagger
*文件名： SwaggerHostEnvironmentAdapter
*版本号： v2026.12.29.2
*唯一标识：5f6e7d8c-9b0a-4c1d-8e2f-3a4b5c6d7e8f
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/30 12:00:00
*描述：将 SAEA HostEnvironment 适配为 Swashbuckle 所需的 IWebHostEnvironment
*
*=================================================
*修改标记
*修改时间：2026/12/30 12:00:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：新增，仅用于 Swashbuckle 服务注册期读取宿主环境
*
*****************************************************************************/
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;

namespace LuBan.Web.Core.Swagger;

/// <summary>
/// 将 SAEA HostEnvironment 适配为 Swashbuckle 所需的 ASP.NET Core 宿主环境接口
/// </summary>
internal sealed class SwaggerHostEnvironmentAdapter : IWebHostEnvironment
{
    private readonly HostEnvironment _environment;

    /// <summary>
    /// 创建宿主环境适配器
    /// </summary>
    /// <param name="environment">SAEA 宿主环境</param>
    public SwaggerHostEnvironmentAdapter(HostEnvironment environment)
    {
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
    }

    /// <summary>
    /// 应用名称
    /// </summary>
    public string ApplicationName
    {
        get => _environment.ApplicationName;
        set => _environment.ApplicationName = value;
    }

    /// <summary>
    /// 环境名称
    /// </summary>
    public string EnvironmentName
    {
        get => _environment.EnvironmentName;
        set => _environment.EnvironmentName = value;
    }

    /// <summary>
    /// 内容根路径
    /// </summary>
    public string ContentRootPath
    {
        get => _environment.ContentRootPath;
        set => _environment.ContentRootPath = value;
    }

    /// <summary>
    /// 内容根文件提供器
    /// </summary>
    public IFileProvider ContentRootFileProvider
    {
        get => _environment.ContentRootFileProvider;
        set => _environment.ContentRootFileProvider = value;
    }

    /// <summary>
    /// Web 根路径
    /// </summary>
    public string WebRootPath
    {
        get => _environment.WebRootPath;
        set => _environment.WebRootPath = value;
    }

    /// <summary>
    /// Web 根文件提供器
    /// </summary>
    public IFileProvider WebRootFileProvider
    {
        get => _environment.WebRootFileProvider;
        set => _environment.WebRootFileProvider = value;
    }
}
