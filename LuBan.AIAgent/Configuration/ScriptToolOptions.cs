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
*文件名： ScriptToolOptions
*版本号： V1.0.0.0
*唯一标识：2245393e-582e-4ebd-8a1c-a06c6f21fcf1
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/7/31
*描述：脚本工具配置选项
*
*=================================================
*修改标记
*修改时间：2026/7/31
*修改人： yswenli
*版本号： V1.0.0.0
*描述：脚本工具配置选项
*
*****************************************************************************/
namespace LuBan.AIAgent.Configuration;

/// <summary>
/// 脚本工具配置
/// </summary>
public class ScriptToolOptions
{
    /// <summary>
    /// 是否启用
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Shell 程序。留空表示自动探测：Windows 优先 pwsh &gt; powershell &gt; cmd，
    /// 类 Unix 优先 bash &gt; sh。也可显式指定可执行文件名（如 "cmd"）或绝对路径强制使用；
    /// 指定的 shell 找不到时会回退到自动探测。
    /// </summary>
    public string Shell { get; set; } = string.Empty;

    /// <summary>
    /// Python 解释器路径
    /// </summary>
    public string PythonPath { get; set; } = "python";

    /// <summary>
    /// 默认超时时间（毫秒）。未显式传 <c>timeoutMs</c> 的普通命令用它。
    /// </summary>
    public int DefaultTimeout { get; set; } = 120000;

    /// <summary>
    /// 长命令的默认超时（毫秒）：未显式传 <c>timeoutMs</c> 时，命中长命令特征词
    /// （npm/npx/mvn/gradle/dotnet build、vite/webpack、cargo/go 构建等）的调用用它，
    /// 避免前端安装依赖、编译、构建被 120s 误杀。默认 900000（15 分钟），受 <see cref="MaxTimeout"/> 约束。
    /// </summary>
    public int LongRunningTimeout { get; set; } = 900000;

    /// <summary>
    /// 单次调用允许申请的超时上限（毫秒）。工具参数 <c>timeoutMs</c> 会收敛到 [1000, MaxTimeout]，
    /// 防止模型传入过大值把一次调用挂住整个回合。默认 1200000（20 分钟），足够长编译。
    /// </summary>
    public int MaxTimeout { get; set; } = 1200000;

    /// <summary>
    /// 单会话同时存活的后台进程上限（<c>Bash</c> 的 <c>runInBackground</c>）。默认 8。
    /// </summary>
    public int MaxBackgroundProcesses { get; set; } = 8;

    /// <summary>
    /// 整个宿主同时存活的后台进程上限。默认 32。
    /// </summary>
    public int MaxBackgroundProcessesPerHost { get; set; } = 32;

    /// <summary>
    /// 每个输出流保留的内存缓冲上限（KB）。超出部分丢弃（日志文件仍完整）。默认 64。
    /// </summary>
    public int BackgroundOutputLimitKb { get; set; } = 64;

    /// <summary>
    /// 前台命令输出（stdout + stderr 合计字符数）超过该值时落盘并把内联结果截成头尾两段。默认 16000。
    /// </summary>
    /// <remarks>
    /// 构建/测试日志动辄几十万字符：全量塞进工具结果后只能被宿主 24000 字符截断，
    /// 中段永久丢失且无法补读，模型往往只能原样重跑命令。落盘后内联只保留头尾，
    /// 完整内容仍可通过 Read 分页读取。
    /// </remarks>
    public int ForegroundOutputSpillChars { get; set; } = 16000;

    /// <summary>
    /// 前台输出落盘后内联保留的头部字符数（默认 6000）。
    /// </summary>
    public int ForegroundOutputHeadChars { get; set; } = 6000;

    /// <summary>
    /// 前台输出落盘后内联保留的尾部字符数（默认 1500）。
    /// </summary>
    public int ForegroundOutputTailChars { get; set; } = 1500;
}