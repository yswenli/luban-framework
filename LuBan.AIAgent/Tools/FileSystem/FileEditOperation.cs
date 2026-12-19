/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.AIAgent.Tools.FileSystem
*文件名： FileEditOperation
*版本号： V1.0.0.0
*唯一标识：新建
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/18
*描述：跨文件批量编辑（BatchEdit）的单条替换操作
*
*****************************************************************************/

namespace LuBan.AIAgent.Tools.FileSystem;

/// <summary>
/// 跨文件批量编辑（BatchEdit）中的单条替换操作：目标文件 + 精确替换三元组。
/// 使用 class + 可写属性，供 <c>AIFunctionFactory</c> 从 JSON 反序列化数组元素（与 <see cref="EditOperation"/> 同构）。
/// </summary>
/// <remarks>
/// 与 <see cref="EditOperation"/> 的差别只有 <see cref="Path"/>：
/// 跨文件编辑必须能在同一批里指定不同目标，因此不能沿用 MultiEdit 的「方法级 path 参数」。
/// 注意 <see cref="Path"/> 是<b>嵌套参数</b>，不经过 <c>AIFunctionFactoryHelper</c> 的路径锚定，
/// 相对路径由 <c>FileSystemToolGroup.BatchEditFilesAsync</c> 自行按工作区根解析。
/// </remarks>
public class FileEditOperation
{
    /// <summary>
    /// 目标文件路径（相对路径按工作区根解析）。
    /// </summary>
    [Description("目标文件路径；相对路径基于工作区根目录")]
    public string Path { get; set; } = "";

    /// <summary>
    /// 待替换的原文（必须唯一或配合 <see cref="ReplaceAll"/>）。
    /// </summary>
    [Description("待替换的原文，必须与文件内容逐字符一致（含空白/缩进/换行），默认要求该文件内唯一")]
    public string OldString { get; set; } = "";

    /// <summary>
    /// 替换后的新文本。
    /// </summary>
    [Description("替换后的新文本；传空字符串表示删除 oldString")]
    public string NewString { get; set; } = "";

    /// <summary>
    /// 是否允许替换全部匹配；false 时多匹配视为歧义并报错。
    /// </summary>
    [Description("是否替换全部匹配，默认 false（多处匹配会报错）")]
    public bool ReplaceAll { get; set; }
}