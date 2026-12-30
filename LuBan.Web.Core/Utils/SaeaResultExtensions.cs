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
*命名空间：LuBan.Web.Core.Utils
*文件名： SaeaResultExtensions
*版本号： v2026.12.29.2
*唯一标识：e2426644-2c7c-441f-82e5-ef5270c52d1e
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/30 12:00:00
*描述：SAEA.Mvc 下载与导出结果扩展方法。
*
*=================================================
*修改标记
*修改时间：2026/12/31 14:00:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：从独立适配层迁移到 LuBan.Web.Core.Utils，文件下载改为延迟流式并明确流所有权
*
*****************************************************************************/
namespace LuBan.Web.Core.Utils;

/// <summary>
/// SAEA.Mvc 下载与导出结果扩展方法。
/// </summary>
public static class SaeaResultExtensions
{
    /// <summary>
    /// 以流内容创建延迟流式下载结果，流为 null 时返回空结果
    /// </summary>
    /// <param name="stream">文件内容流；由结果在响应写出后或未写出释放时关闭，调用方不要再自行释放</param>
    /// <param name="fileName">下载文件名</param>
    /// <returns>延迟流式文件结果；流为 null 时为空结果</returns>
    public static ActionResult Download(this Stream? stream, string fileName)
    {
        if (stream == null) return EmptyResult.Default;

        return new FileStreamResult(stream, FileTypeUtil.GetHttpContentType(fileName), fileName);
    }

    /// <summary>
    /// 以物理文件创建延迟流式文件结果，不写下载文件名
    /// </summary>
    /// <param name="filePath">文件全路径</param>
    /// <returns>延迟流式文件结果；文件不存在或无法打开时为空结果</returns>
    public static ActionResult Download(this string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return EmptyResult.Default;

        try
        {
            var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);

            try
            {
                return new FileStreamResult(stream, FileTypeUtil.GetHttpContentType(filePath));
            }
            catch
            {
                stream.Dispose();
                throw;
            }
        }
        catch (IOException)
        {
            return EmptyResult.Default;
        }
        catch (UnauthorizedAccessException)
        {
            return EmptyResult.Default;
        }
    }

    /// <summary>
    /// 以文本内容创建延迟流式下载结果
    /// </summary>
    /// <param name="txt">文本内容</param>
    /// <param name="fileName">下载文件名</param>
    /// <returns>延迟流式文件结果；文本为 null 时为空结果</returns>
    public static ActionResult Download(this string? txt, string fileName)
    {
        if (txt == null) return EmptyResult.Default;

        try
        {
            var ms = new MemoryStream(Encoding.UTF8.GetBytes(txt));

            return ms.Download(fileName);
        }
        catch
        {
            return EmptyResult.Default;
        }
    }

    /// <summary>
    /// 以 CSV 文本创建延迟流式下载结果，内容为空时返回空结果
    /// </summary>
    /// <param name="csvStr">CSV 文本内容</param>
    /// <param name="fileName">下载文件名</param>
    /// <returns>延迟流式文件结果；内容为空时为空结果</returns>
    public static ActionResult ExportCsvTextFile(this string csvStr, string fileName)
    {
        if (string.IsNullOrEmpty(csvStr)) return EmptyResult.Default;

        var ms = new MemoryStream(Encoding.UTF8.GetBytes(csvStr));

        return ms.Download(fileName);
    }

    /// <summary>
    /// 导出 DataTable 为 CSV 或 Excel 延迟流式下载结果
    /// </summary>
    /// <param name="env">宿主环境</param>
    /// <param name="data">待导出数据</param>
    /// <param name="fileName">下载文件名，扩展名为 .xls 时导出 Excel，否则导出 CSV</param>
    /// <param name="columnNameList">自定义列名集合</param>
    /// <param name="splitStr">CSV 分隔符</param>
    /// <returns>延迟流式文件结果；数据为空时为空结果</returns>
    public static ActionResult ExportFile(this HostEnvironment env, DataTable data, string fileName, IEnumerable<string>? columnNameList = null, string splitStr = ",")
    {
        if (env == null) throw new ArgumentNullException(nameof(env));

        if (data == null || data.Rows == null || data.Rows.Count == 0) return EmptyResult.Default;

        if (!fileName.ContainsExtensionName(".xls"))
            return CsvUtil.ExportFromDataTable(data, splitStr, columnNameList).Download(fileName);

        return ExcelUtil.ExportStreamFromDataTable(data, fileName, columnNameList: columnNameList).Download(fileName);
    }

    /// <summary>
    /// 导出模型集合为 CSV 或 Excel 延迟流式下载结果
    /// </summary>
    /// <typeparam name="T">模型类型</typeparam>
    /// <param name="env">宿主环境</param>
    /// <param name="data">待导出模型集合</param>
    /// <param name="fileName">下载文件名，扩展名为 .xls 时导出 Excel，否则导出 CSV</param>
    /// <param name="columnNameList">自定义列名集合</param>
    /// <param name="splitStr">CSV 分隔符</param>
    /// <param name="namePairs">自定义部分列名映射</param>
    /// <returns>延迟流式文件结果；数据为空时为空结果</returns>
    public static ActionResult ExportFile<T>(this HostEnvironment env, IEnumerable<T> data, string fileName, IEnumerable<string>? columnNameList = null, string splitStr = ",", IEnumerable<NamePair>? namePairs = null) where T : class, new()
    {
        if (env == null) throw new ArgumentNullException(nameof(env));

        if (data == null || !data.Any()) return EmptyResult.Default;

        if (!fileName.ContainsExtensionName(".xls"))
            return CsvUtil.ExportStreamFromModels(data, splitStr, columnNameList, namePairs).Download(fileName);

        return ExcelUtil.ExportStreamFromModels(data, fileName, columnNameList: columnNameList, namePairs: namePairs).Download(fileName);
    }

    /// <summary>
    /// 从内容根目录的 Download 子目录读取文件创建延迟流式下载结果，拒绝目录穿越路径
    /// </summary>
    /// <param name="env">宿主环境</param>
    /// <param name="fileName">Download 目录下的文件名或相对路径</param>
    /// <returns>延迟流式文件结果；路径非法时返回 400 对象结果，文件不存在时返回空结果</returns>
    public static ActionResult Download(this HostEnvironment env, string fileName)
    {
        if (env == null) throw new ArgumentNullException(nameof(env));

        var path = Path.Combine(env.ContentRootPath, "Download");

        Directory.CreateDirectory(path);

        var filePath = Path.Combine(path, fileName ?? string.Empty);

        string fullPath;
        string basePath;

        try
        {
            fullPath = Path.GetFullPath(filePath);
            basePath = Path.GetFullPath(path);
        }
        catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException)
        {
            return new BadRequestObjectResult("Invalid file path");
        }

        var basePathWithSeparator = basePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

        if (!fullPath.StartsWith(basePathWithSeparator, StringComparison.OrdinalIgnoreCase))
            return new BadRequestObjectResult("Invalid file path");

        return fullPath.Download();
    }

    /// <summary>
    /// 把资源相对路径映射为物理路径，优先 Web 根目录，缺失时回退内容根目录
    /// </summary>
    /// <param name="env">宿主环境</param>
    /// <param name="resource">资源相对路径</param>
    /// <returns>物理路径</returns>
    public static string MapPath(this HostEnvironment env, string resource)
    {
        if (env == null) throw new ArgumentNullException(nameof(env));

        var path = env.WebRootPath;

        if (string.IsNullOrEmpty(path)) path = env.ContentRootPath;

        return Path.Combine(path ?? string.Empty, resource);
    }
}
