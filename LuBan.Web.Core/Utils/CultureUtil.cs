/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright (c) YSWenli All Rights Reserved.
*CLR版本： .net10.0
*机器名称：WALLE
*Author：yswenli
*命名空间：LuBan.Web.Core.Utils
*文件名： CultureUtil
*版本号： V1.0.0.0
*唯一标识：77ac95ad-9681-4214-b624-1a16b1ef1ed8
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2025/7/21 16:10:26
*描述：全局文化信息工具类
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
/// 全局文化信息工具类
/// </summary>
public static class CultureUtil
{
    /// <summary>
    /// 指定应用程序的默认文化信息
    /// </summary>
    /// <param name="services"></param>
    /// <param name="cultureName"></param>
    public static void SetCurrentCulture(this IServiceCollection services, string cultureName = "zh-CN")
    {
        _ = services;

        try
        {
            ConsoleUtil.WriteLineWithCount("指定应用程序的默认文化信息:zh-CN", color: ConsoleColor.Green);

            var cultureInfo = new CultureInfo(cultureName)
            {
                DateTimeFormat =
                {
                    DateSeparator = "-",
                    TimeSeparator = ":",
                    LongDatePattern = "yyyy-MM-dd hh:mm:ss",
                    ShortDatePattern = "yyyy-MM-dd",
                    FullDateTimePattern = "yyyy-MM-dd HH:mm:ss",
                    LongTimePattern = "HH:mm:ss"
                }
            };
            CultureInfo.DefaultThreadCurrentCulture = cultureInfo;
            CultureInfo.DefaultThreadCurrentUICulture = cultureInfo;
            CultureInfo.CurrentCulture = cultureInfo;
            CultureInfo.CurrentUICulture = cultureInfo;
        }
        catch (Exception ex)
        {
            Logger.Warn("CultureUtil.SetCurrentCulture", new InvalidOperationException($"Failed to set culture to '{cultureName}'.", ex));
        }
    }
}
