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
*命名空间：LuBan.Web.Core.Utils
*文件名： NacosConfigureServiceUtil
*版本号： V1.0.0.0
*唯一标识：a1e0bc71-dbd4-4928-be01-cadb25b413fd
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2023/7/20 13:17:28
*描述：nacos集成工具类
*
*=================================================
*修改标记
*修改时间：2026/12/30 18:30:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：迁移到 SAEA.Mvc 宿主、过滤器、结果与认证适配
*
*****************************************************************************/

namespace LuBan.Web.Core.Utils;

/// <summary>
/// nacos集成工具类
/// </summary>
public static class NacosConfigureServiceUtil
{
    /// <summary>
    /// 是否可用
    /// </summary>
    public static bool Enable { get; set; } = false;

    /// <summary>
    /// aspnetcore中初始化nacos config center
    /// </summary>
    /// <param name="services"></param>
    /// <param name="configuration"></param>
    /// <param name="hostingOptions"></param>
    /// <exception cref="NotImplementedException"></exception>
    public static void AddNacosConfigCenterService(this IServiceCollection services, IConfiguration configuration, HostingOptions hostingOptions)
    {
        var nacosConfig = configuration.GetSection("NacosConfig").Get<NacosConfig>();
        if (nacosConfig == null)
        {
            return;
        }
        ConsoleUtil.WriteLineWithCount("正在集成Nacos配置", color: ConsoleColor.Green);
        Enable = true;

        services.AddNacosV2Config((n) =>
        {
            n.ConfigUseRpc = false;
            n.NamingUseRpc = false;
            n.ServerAddresses = nacosConfig.ServerAddresses;
            n.ListenInterval = 5000;
            n.Namespace = nacosConfig.Namespace;
        });

        // SAEA.Mvc 不自动运行 IHostedService，由 ServiceHost 在宿主启动/停止时手动驱动
        services.AddHostedService<NacosConfigInitializerService>(sp =>
            new NacosConfigInitializerService(sp, nacosConfig, hostingOptions));
    }

    /// <summary>
    /// 测试专用，初始化nacos config center
    /// </summary>
    [Obsolete("测试专用")]
    public static void InitForTest()
    {
        IServiceCollection serviceCollection = new ServiceCollection();
        var configuration = new ConfigurationBuilder().AddJsonFile("appsettings.json").Build();
        AddNacosConfigCenterService(serviceCollection, configuration, HostingOptions.Default);
    }

    //

}

/// <summary>
/// 配置变化监听
/// </summary>
public class NacosConfigListener : IListener
{
    string _nameSpace, _dataId, _group;

    /// <summary>
    /// 创建 Nacos 配置监听器，记录待接收配置的命名空间、分组与数据标识。
    /// </summary>
    /// <param name="nameSpace">Nacos 命名空间。</param>
    /// <param name="group">配置所在的分组。</param>
    /// <param name="dataId">配置项的数据标识。</param>
    public NacosConfigListener(string nameSpace, string group, string dataId)
    {
        _nameSpace = nameSpace;
        _dataId = dataId;
        _group = group;
    }

    /// <summary>
    /// 接收 Nacos 推送的最新配置内容并写入本地配置缓存。
    /// </summary>
    /// <param name="configInfo">推送过来的配置文本。</param>
    public void ReceiveConfigInfo(string configInfo)
    {
        NacosConfigUtil.Set(_nameSpace, _dataId, _group, configInfo);
    }
}

/// <summary>
/// Nacos配置初始化后台服务
/// </summary>
internal class NacosConfigInitializerService : IHostedService
{
    readonly IServiceProvider _serviceProvider;
    readonly NacosConfig _nacosConfig;
    readonly HostingOptions _hostingOptions;

    /// <summary>
    /// 创建 Nacos 配置初始化后台服务，保存启动时拉取配置所需的依赖与配置对象。
    /// </summary>
    /// <param name="serviceProvider">用于解析 Nacos 配置服务的服务提供者。</param>
    /// <param name="nacosConfig">Nacos 连接信息与监听项配置。</param>
    /// <param name="hostingOptions">宿主配置，用于判断是否启用配置变更监听。</param>
    public NacosConfigInitializerService(IServiceProvider serviceProvider, NacosConfig nacosConfig, HostingOptions hostingOptions)
    {
        _serviceProvider = serviceProvider;
        _nacosConfig = nacosConfig;
        _hostingOptions = hostingOptions;
    }

    /// <summary>
    /// 启动时逐个拉取 Nacos 中的监听配置写入本地缓存，并按配置决定是否注册变更监听。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var configSvc = _serviceProvider.GetRequiredService<INacosConfigService>();

        if (_nacosConfig.Listeners != null && _nacosConfig.Listeners.Count > 0)
        {
            foreach (var item in _nacosConfig.Listeners)
            {
                var content = await configSvc.GetConfig(item.DataId, item.Group, 10 * 1000);
                if (content.IsNotNullOrEmpty())
                    NacosConfigUtil.Set(_nacosConfig.Namespace, item.Group, item.DataId, content);
                else
                    throw new InvalidOperationException("从nacos config center中读取配置失败:" + _nacosConfig.ToJson());

                if (_hostingOptions.AppOptions.EnableNacosListener)
                {
                    await configSvc.AddListener(item.DataId, item.Group, new NacosConfigListener(_nacosConfig.Namespace, item.DataId, item.Group));
                }
            }
        }
        else
        {
            throw new InvalidOperationException("读取nacos服务器中的配置失败:" + _nacosConfig.ToJson());
        }
    }

    /// <summary>
    /// 停止后台服务时无需额外清理，直接返回已完成的任务。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
