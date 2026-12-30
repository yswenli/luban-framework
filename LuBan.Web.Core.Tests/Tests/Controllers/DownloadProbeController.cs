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
*公司名称：yswenli
*命名空间：LuBan.Web.Core.Tests.Controllers
*文件名： DownloadProbeController
*版本号： net10.0
*唯一标识：697b8b0c-b831-4e80-92b3-9c0464e7cfdd
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/31 14:00:00
*描述：下载探针控制器，覆盖 BaseController 下载与物理文件延迟流式行为
*
*=================================================
*修改标记
*修改时间：2026/12/31 14:00:00
*修改人： yswenli
*版本号： net10.0
*描述：新增，提供流下载、物理文件下载与字节数组下载入口
*
*****************************************************************************/
using LuBan.Web.Core.AspNetCore;
using LuBan.Web.Core.Tests.Support;
using LuBan.Web.Core.Utils;

using SAEA.MVC.Attributes;
using SAEA.MVC.Results;

namespace LuBan.Web.Core.Tests.Controllers;

/// <summary>
/// 下载探针控制器，覆盖 BaseController 下载与物理文件延迟流式行为。
/// </summary>
public class DownloadProbeController : BaseController
{
    /// <summary>
    /// 流下载测试正文长度。
    /// </summary>
    public const int PayloadLength = 256 * 1024;

    /// <summary>
    /// 最近一次流下载使用的记录流。
    /// </summary>
    public static TrackingReadStream? LastStream { get; private set; }

    /// <summary>
    /// 最近一次流下载返回的文件结果。
    /// </summary>
    public static FileStreamResult? LastResult { get; private set; }

    /// <summary>
    /// 返回结果时数据流已被读取的字节数，构造后应为 0。
    /// </summary>
    public static long ReadBytesAtReturn { get; private set; }

    /// <summary>
    /// 物理文件探针使用的文件路径。
    /// </summary>
    public static string? PhysicalFilePath { get; set; }

    /// <summary>
    /// 物理文件探针使用的下载文件名。
    /// </summary>
    public static string? PhysicalDownloadName { get; set; }

    /// <summary>
    /// 路径下载探针使用的文件路径。
    /// </summary>
    public static string? PathDownloadFile { get; set; }

    /// <summary>
    /// 通过 BaseController.DownloadAsync 返回延迟流式结果。
    /// </summary>
    /// <returns>延迟流式文件结果</returns>
    [HttpGet("coreprobe/download/stream")]
    public async Task<IActionResult> DownloadStream()
    {
        var stream = new TrackingReadStream(BuildPayload());

        LastStream = stream;
        var result = await DownloadAsync("report.bin", stream);
        LastResult = result as FileStreamResult;
        ReadBytesAtReturn = stream.BytesRead;

        return result;
    }

    /// <summary>
    /// 通过 BaseController.DownloadAsync 返回物理文件延迟流式结果。
    /// </summary>
    /// <returns>延迟流式文件结果；文件缺失时返回 404</returns>
    [HttpGet("coreprobe/download/path")]
    public async Task<IActionResult> DownloadPath()
    {
        if (string.IsNullOrEmpty(PathDownloadFile)) return NotFound();

        return await DownloadAsync(PathDownloadFile);
    }

    /// <summary>
    /// 通过字节数组重载返回延迟流式结果。
    /// </summary>
    /// <returns>延迟流式文件结果</returns>
    [HttpGet("coreprobe/download/bytes")]
    public async Task<IActionResult> DownloadBytes()
    {
        return await DownloadAsync("bytes.bin", BuildPayload(2048));
    }

    /// <summary>
    /// 通过 BaseController.PhysicalFile 返回延迟流式物理文件结果。
    /// </summary>
    /// <returns>延迟流式文件结果；文件缺失时返回 404</returns>
    [HttpGet("coreprobe/physical")]
    public ActionResult Physical()
    {
        if (string.IsNullOrEmpty(PhysicalFilePath)) return NotFound();

        return PhysicalFile(PhysicalFilePath, "application/octet-stream", PhysicalDownloadName);
    }

    /// <summary>
    /// 生成第 i 个字节为 i % 251 的测试正文。
    /// </summary>
    /// <param name="length">正文长度</param>
    /// <returns>测试数据</returns>
    public static byte[] BuildPayload(int length = PayloadLength)
    {
        var payload = new byte[length];

        for (var i = 0; i < payload.Length; i++)
            payload[i] = (byte)(i % 251);

        return payload;
    }
}
