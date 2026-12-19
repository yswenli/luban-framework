/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__ _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
 *Copyright @ yswenli All Rights Reserved.
 *CLR版本： .net10.0
 *机器名称：WALLE
 *公司名称：Walle
 *命名空间：LuBan.AIAgent.Infrastructure
 *文件名： PlaywrightBrowserState
 *版本号： V1.0.0.0
 *唯一标识：b3f7c2a1-6d4e-4f8b-9a0c-2e7d1f5a8c44
 *当前的用户域：WALLE
 *创建人： yswenli
 *电子邮箱：yswenli@outlook.com
 *创建时间：2026/12/19
 *描述：Playwright 浏览器安装状态（供宿主环境自检使用）
 *
 *****************************************************************************/

namespace LuBan.AIAgent.Infrastructure;

/// <summary>
/// Playwright 浏览器安装状态。
/// </summary>
/// <param name="DriverReady">驱动是否就绪；未就绪时无法确定浏览器 revision。</param>
/// <param name="DriverRoot">驱动根目录；未知时为 null。</param>
/// <param name="Engine">浏览器引擎（chromium / firefox / webkit）。</param>
/// <param name="Revision">驱动要求的浏览器修订版。</param>
/// <param name="BrowserVersion">驱动声明的浏览器版本。</param>
/// <param name="Installed">所需浏览器文件是否全部存在。</param>
/// <param name="ExecutablePath">首个已发现的浏览器可执行文件；未安装时为 null。</param>
/// <param name="MissingPaths">缺失的浏览器路径（用于环境页展示）。</param>
public sealed record PlaywrightBrowserState(
    bool DriverReady,
    string? DriverRoot,
    string Engine,
    string? Revision,
    string? BrowserVersion,
    bool Installed,
    string? ExecutablePath,
    IReadOnlyList<string> MissingPaths);