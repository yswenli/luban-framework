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
*文件名： RequestAwareServiceProvider
*版本号： v2026.12.29.2
*唯一标识：b1b0a8d7-5d74-4c92-bb5d-58b0a5e2b8a4
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/30 12:00:00
*描述：优先从当前请求作用域解析服务的服务提供者桥接器
*
*=================================================
*修改标记
*修改时间：2026/12/30 12:00:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：新增，统一静态 DiContainer 与请求作用域解析
*
*****************************************************************************/
using LuBan.Web.SaeaAdapter;

namespace LuBan.Web.Core.Utils;

/// <summary>
/// 优先从当前 SAEA 请求作用域解析服务，请求外回退到宿主根容器；
/// 让静态 DiContainer.Instance 与请求作用域解析到同一实例
/// </summary>
internal sealed class RequestAwareServiceProvider : IServiceProvider
{
    private readonly IServiceProvider _rootProvider;

    /// <summary>
    /// 创建服务提供者桥接器
    /// </summary>
    /// <param name="rootProvider">宿主根服务提供者</param>
    public RequestAwareServiceProvider(IServiceProvider rootProvider)
    {
        _rootProvider = rootProvider ?? throw new ArgumentNullException(nameof(rootProvider));
    }

    /// <summary>
    /// 解析服务
    /// </summary>
    /// <param name="serviceType">服务类型</param>
    /// <returns>服务实例；未注册返回 null</returns>
    public object? GetService(Type serviceType)
    {
        if (serviceType == null) throw new ArgumentNullException(nameof(serviceType));

        var requestServices = SaeaContext.Current?.RequestServices;
        if (requestServices != null)
        {
            var scoped = requestServices.GetService(serviceType);
            if (scoped != null) return scoped;
        }

        return _rootProvider.GetService(serviceType);
    }
}
