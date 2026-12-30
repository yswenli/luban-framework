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
*命名空间：System
*文件名： EnvironmentUtil
*版本号： V1.0.0.0
*唯一标识：28a8880c-5168-47a7-8147-311464000434
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2025/4/3 9:34:19
*描述：环境变量
*
*=================================================
*修改标记
*修改时间：2026/12/31 12:00:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：新增宿主环境解析，仅由显式参数与环境变量决定，不回退读取业务配置
*
*****************************************************************************/
namespace System;

/// <summary>
/// 环境变量,
/// 优先级：启动参数 > 环境变量 > 配置文件
/// </summary>
public static class EnvironmentUtil
{
    // 未设置前保持旧行为为 null，调用方以判空回退默认环境
    /// <summary>
    /// 环境变量
    /// </summary>
    public static string EnvironmentString { get; set; } = null!;

    /// <summary>
    /// 获取环境，
    /// 优先级：启动参数 > 环境变量 > 配置文件
    /// </summary>
    /// <returns></returns>
    public static string GetEnvironment()
    {
        //从启动参数中读取
        if (EnvironmentString.IsNullOrEmpty())
        {
            //从dotnet环境变量中读取
            var env = EnvironmentVars.DotNetEnvironment;
            if (env.IsNotNullOrEmpty())
            {
                EnvironmentString = env;
            }
            else
            {
                //从aspnetcore环境变量中读取
                env = EnvironmentVars.AspnetcoreEnvironment;
                if (env.IsNotNullOrEmpty())
                {
                    EnvironmentString = env;
                }
                else
                {
                    //从配置文件中读取
                    env = NacosConfigUtil.GetEnvironment();
                    if (!string.IsNullOrEmpty(env))
                    {
                        EnvironmentString = env;
                    }
                }
            }
        }
        return EnvironmentString;
    }

    /// <summary>
    /// 获取 SAEA.Mvc 宿主环境名，仅由显式启动参数或环境变量决定，不回退读取 HostingOptions.Environment。
    /// 优先级：--environment 参数 > SAEA_ENVIRONMENT > DOTNET_ENVIRONMENT > ASPNETCORE_ENVIRONMENT > Production
    /// </summary>
    /// <param name="args">启动参数，参数示例 --environment dev</param>
    /// <returns>宿主环境名</returns>
    public static string GetHostEnvironment(string[]? args)
    {
        if (args != null && args.Length > 0)
        {
            var argEnvironment = ArgsUtil.Read<string>(args, "environment");
            if (!string.IsNullOrWhiteSpace(argEnvironment))
                return argEnvironment.Trim();
        }

        var env = Environment.GetEnvironmentVariable("SAEA_ENVIRONMENT");
        if (string.IsNullOrWhiteSpace(env))
            env = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        if (string.IsNullOrWhiteSpace(env))
            env = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");

        // 未显式指定环境时使用 Production，避免按 appsettings.json 中的业务环境名加载 dev 覆盖文件
        return string.IsNullOrWhiteSpace(env) ? "Production" : env.Trim();
    }

    /// <summary>
    /// 设置环境，从启动参数中解析环境
    /// </summary>
    /// <param name="args">参数示例 --environment env</param>
    public static void SetEnvironment(string[]? args)
    {
        if (args == null || args.Length < 2) return;
        EnvironmentString = ArgsUtil.Read<string>(args, "environment") ?? "";
    }
}
