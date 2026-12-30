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
*命名空间：LuBan.Web.Core.Models
*文件名： DataResult
*版本号： V1.0.0.0
*唯一标识：a4f6f4c0-cf3e-40b9-ac86-fe186995f7cc
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2023/9/13 15:44:16
*描述：mvc行为结果
*
*=================================================
*修改标记
*修改时间：2026/12/30 18:30:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：迁移到 SAEA.Mvc 宿主、过滤器、结果与认证适配
*
*****************************************************************************/
namespace LuBan.Web.Core.Models;

/// <summary>
/// mvc行为结果
/// </summary>
public class DataResult : ContentResult
{
    /// <summary>
    /// mvc行为结果
    /// </summary>
    public DataResult() : base(string.Empty)
    {
    }

    /// <summary>
    /// mvc行为结果
    /// </summary>
    /// <param name="content"></param>
    /// <param name="statusCode"></param>
    /// <param name="contentType"></param>
    public DataResult(string content, int statusCode, string contentType = "text/html; charset=utf-8")
        : base(content, Encoding.UTF8, contentType)
    {
        Status = (HttpStatusCode)statusCode;
    }

    /// <summary>
    /// mvc行为结果
    /// </summary>
    /// <param name="content"></param>
    public DataResult(string content) : this(content, 200)
    {
    }

    /// <summary>
    /// mvc行为结果
    /// </summary>
    /// <param name="content"></param>
    public DataResult(object content) : this(content.ToJson() ?? "", 200, "application/json; charset=utf-8")
    {
    }
}
