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
*文件名： FileSystemToolOptions
*版本号： V1.0.0.0
*唯一标识：613ab72b-302e-4045-b076-56eae71137f0
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/7/31
*描述：文件系统工具配置选项
*
*=================================================
*修改标记
*修改时间：2026/7/31
*修改人： yswenli
*版本号： V1.0.0.0
*描述：文件系统工具配置选项
*
*****************************************************************************/
namespace LuBan.AIAgent.Configuration;

/// <summary>
/// 文件系统工具配置
/// </summary>
public class FileSystemToolOptions
{
    /// <summary>
    /// 是否启用
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// 允许访问的根目录列表
    /// </summary>
    public List<string> AllowedRoots { get; set; } = new();

    /// <summary>
    /// Read 未显式指定 limit 时返回的默认行数（默认 800）。
    /// </summary>
    /// <remarks>
    /// 2000 行约占 2–4 万 token，是长任务里最贵的一次单调用；先小后补比一次读满更省。
    /// </remarks>
    public int DefaultReadLines { get; set; } = 800;

    /// <summary>
    /// Read 单次允许的最大行数（默认 2000，模型显式要求时生效）。
    /// </summary>
    public int MaxReadLines { get; set; } = 2000;

    /// <summary>
    /// Read 单次返回的最大字符数（默认 20000）；超出按字符预算截断并给出续读 offset。
    /// </summary>
    /// <remarks>
    /// 留出余量：宿主侧的工具结果预算阈值通常是 24000 字符（超出会二次截断成头尾两段），
    /// 这里先截到 20000，模型拿到的是本层准确的分页提示，而不是被外层糊掉的头尾拼接。
    /// </remarks>
    public int MaxReadChars { get; set; } = 20000;
}