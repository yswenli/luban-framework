/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*机器名称：YSWENLI
*公司名称：yswenli
*命名空间：LuBan.Web.Core.AspNetCore
*文件名： AppOptions
*版本号： V1.0.0.0
*唯一标识：624e2ec3-984e-4e0f-8b64-e99ac4342eef
*当前的用户域：yswenli
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2022/7/11 13:57:22
*描述：服务器配置
*
*=====================================================================
*修改标记
*修改时间：2026/12/31 16:00:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：新增 SwaggerUiAssetsBaseUrl 配置项，Swagger UI 静态资源改引 CDN
*
*****************************************************************************/

namespace LuBan.Web.Core.AspNetCore;

/// <summary>
/// 服务器配置
/// </summary>
public sealed class AppOptions
{
    /// <summary>
    /// api接口地址
    /// </summary>
    public string[] Urls { get; set; }

    /// <summary>
    /// 是否启用静态目录
    /// </summary>
    public bool UserStaticPath { get; set; } = false;

    /// <summary>
    /// 静态目录列表
    /// </summary>
    public string[] StaticPaths { get; set; }

    /// <summary>
    /// 停用swagger
    /// </summary>
    public bool DisableSwagger { get; set; } = false;

    /// <summary>
    /// Swagger UI 静态资源基址（CSS/JS/图标），为空时使用内置的 jsDelivr 默认地址；离线内网可指向自建镜像
    /// </summary>
    public string SwaggerUiAssetsBaseUrl { get; set; } = "https://cdn.jsdelivr.net/npm/swagger-ui-dist@5.29.5";

    /// <summary>
    /// jwt相关配置
    /// </summary>
    public JwtAuthConfig JwtAuthConfig { get; set; }

    /// <summary>
    /// 最大请求长度，
    /// 默认50M
    /// </summary>
    public long MaxRequestSize { get; set; } = 5242880;

    /// <summary>
    /// 是否隐藏console日志
    /// </summary>
    public bool HideConsoleLog { get; set; } = false;

    /// <summary>
    /// 启动地址
    /// </summary>
    public string StartPath { get; set; } = "/swagger";

    /// <summary>
    /// 禁用安全参数校验
    /// </summary>
    public bool DisableSafeComparisonFilter { get; set; } = false;

    /// <summary>
    /// 安全校验的缓存时长(单位：分钟)
    /// </summary>
    public int SafeComparisonExpired { get; set; } = 5;
    /// <summary>
    /// 启用nacos变更监听
    /// </summary>
    public bool EnableNacosListener { get; set; } = true;
    /// <summary>
    /// 是否启用大文件的分段获取
    /// </summary>
    public bool EnablePartialRequest { get; set; } = true;

    /// <summary>
    /// 全局验证码（未配置时禁用全局验证码功能）
    /// </summary>
    public string GloabVerifyCode { get; set; } = "";

    /// <summary>
    /// 在线用户配置
    /// </summary>
    public OnlineUserOptions OnlineUser { get; set; } = new();

    /// <summary>
    /// 允许的跨域 Origin 列表，为空时允许所有来源（仅建议开发环境使用）
    /// </summary>
    public string[] AllowedOrigins { get; set; } = [];

    /// <summary>
    /// 行为日志配置
    /// </summary>
    public BehaviorLogOptions BehaviorLog { get; set; } = new();
}

/// <summary>
/// 行为日志配置
/// </summary>
public sealed class BehaviorLogOptions
{
    /// <summary>
    /// 是否启用行为日志采集，关闭后 [BehaviorLog] 不再拦截请求
    /// </summary>
    public bool Enable { get; set; } = true;

    /// <summary>
    /// 库内保留的最大条数，按主键由小到大裁剪，小于等于 0 表示不限制
    /// </summary>
    public int MaxRows { get; set; } = 100000;

    /// <summary>
    /// 每写入多少条检查一次保留上限，避免每次写入都统计总数
    /// </summary>
    public int TrimInterval { get; set; } = 1000;
}

/// <summary>
/// 在线用户配置
/// </summary>
public sealed class OnlineUserOptions
{
    /// <summary>
    /// 是否启用在线用户管理
    /// </summary>
    public bool Enabled { get; set; } = false;
}
