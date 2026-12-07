/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.AIAgent.MCP
*文件名： McpConfigSecurityValidator
*版本号： V1.0.0.0
*唯一标识：新建
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/10/19
*描述：MCP 配置校验入口；凭据引用可选，明文允许，仅保留空值检查。
*
*****************************************************************************/

namespace LuBan.AIAgent.MCP;

/// <summary>
/// MCP 配置校验入口：凭据引用可选，明文允许。
/// </summary>
/// <remarks>
/// <para>
/// 校验入口保留供调用方兼容，当前只做空值检查；请求头、环境变量与 URL 均允许明文。
/// </para>
/// <para>
/// 该入口是<b>写入前</b>校验，由 MCP 管理工具调用；不改变已存在配置的读取。
/// </para>
/// </remarks>
public static class McpConfigSecurityValidator
{
    /// <summary>
    /// 校验 MCP 配置。
    /// </summary>
    /// <param name="config">待写入的配置。</param>
    /// <returns>配置为空返回中文错误说明；否则返回 <c>null</c>。</returns>
    public static string? Validate(McpServerConfig? config)
    {
        if (config is null) return "MCP 配置为空。";
        return null;
    }
}