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
*公司名称：Walle
*命名空间：LuBan.Web.Core.AspNetCore
*文件名： DefaultMethodConvention
*版本号： V1.0.0.0
*唯一标识：8141966f-6bd6-4de3-867c-59c9874905ff
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2023/12/6 16:45:26
*描述：接口控制器应用模型转换器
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
/// 接口控制器应用模型转换器兼容壳，默认谓词约定由 SAEA.Mvc 的 UseDefaultMethodConvention 提供
/// </summary>
public class DefaultMethodConvention
{
    /// <summary>
    /// 接口控制器应用模型转换器
    /// </summary>
    /// <param name="services"></param>
    public DefaultMethodConvention(IServiceCollection services)
    {
        _ = services;
    }
}
