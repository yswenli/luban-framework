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
*命名空间：LuBan.AIAgent.Configuration
*文件名： TodoToolOptions
*版本号： V1.0.0.0
*唯一标识：2b7f4d90-8c15-4e63-b0a9-6d1e3f5a9c22
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/1
*描述：会话待办清单工具组配置
*
*****************************************************************************/

namespace LuBan.AIAgent.Configuration;

/// <summary>
/// 会话待办清单工具组配置。绑定到 <c>LuBanAgent:Tools:Todo</c>。
/// </summary>
public class TodoToolOptions
{
    /// <summary>是否启用待办清单工具组。</summary>
    public bool Enabled { get; set; } = true;
}