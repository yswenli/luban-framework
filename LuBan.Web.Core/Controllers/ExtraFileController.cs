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
*Author：yswenli
*命名空间：LuBan.Web.Core.Controllers
*文件名： ExtraFileController
*版本号： V1.0.0.0
*唯一标识：00638a4e-c3e2-4d51-af7d-1b577f8f6599
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2024/9/10 17:19:24
*描述：大文件控制器
*
*=================================================
*修改标记
*修改时间：2026/12/30 18:30:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：迁移到 SAEA.Mvc 宿主、过滤器、结果与认证适配
*
*****************************************************************************/
namespace LuBan.Web.Core.Controllers;

/// <summary>
/// 大文件控制器
/// </summary>
public sealed class ExtraFileController : BaseApiController
{
    static readonly UploadOptions _uploadOptions = ConfigUtil.Read<UploadOptions>() ?? throw new Exception("上传配置文件不存在");

    /// <summary>
    /// 上传大文件
    /// </summary>
    /// <returns></returns>
    [HttpPost, SwaggerUIUploadFiles, ClearFormValueModelBinding]
    public async Task<Result> Upload(CancellationToken ct)
    {
        try
        {
            var result = new List<string>();
            var form = HttpContext.Form;
            if (form?.Files == null || form.Files.Count < 1)
            {
                return ErrorResult("boundary is null");
            }

            foreach (var file in form.Files)
            {
                if (ct.IsCancellationRequested)
                    return ErrorResult("上传已取消");

                var originalFileName = file.FileName;
                if (!ValidateExtension(originalFileName))
                {
                    continue;
                }

                var fileSize = file.Length;
                if (!ValidateFileSize(fileSize))
                {
                    continue;
                }

                using var fs = file.OpenReadStream();
                var dbFile = await DiContainer.Instance.GetRequiredService<FileHandler>().HandleUploadFileAsync(
                    HostingOptions.Default.Domain,
                    WebApp.WebHostEnvironment?.ContentRootPath ?? "",
                    fs,
                    originalFileName ?? "unknown",
                    fileSize,
                    null,
                    false,
                    ct);

                if (dbFile != null)
                {
                    result.Add(dbFile.Url ?? $"/api/File/Download/{dbFile.Id}");
                }
            }
            return SuccessResult(result);
        }
        catch (OperationCanceledException)
        {
            return ErrorResult("上传已取消");
        }
        catch (Exception ex)
        {
            return ErrorResult(ex);
        }
    }

    private static bool ValidateExtension(string? fileName)
    {
        if (string.IsNullOrEmpty(fileName)) return false;

        var extension = Path.GetExtension(fileName).ToLower();
        if (string.IsNullOrEmpty(extension)) return false;

        if (_uploadOptions.ExtensionNames == null || _uploadOptions.ExtensionNames.Count == 0)
            return true;

        return _uploadOptions.ExtensionNames.Contains(extension);
    }

    private static bool ValidateFileSize(long fileSize)
    {
        var sizeKb = (long)(fileSize / 1024.0);
        return _uploadOptions.MaxSize <= 0 || sizeKb <= _uploadOptions.MaxSize;
    }

    /// <summary>
    /// 下载文件
    /// </summary>
    /// <param name="fileName"></param>
    /// <returns></returns>
    [HttpGet]
    public IActionResult Download(string fileName)
    {
        var filePath = Path.Combine(WebApp.HostingOptions.AppOptions.StaticPaths[0], fileName);
        if (!IsPathSafe(filePath))
        {
            return BadRequest("Invalid file path");
        }

        if (FileUtil.Exists(filePath)) { return PhysicalFile(filePath, "application/octet-stream", fileName); }
        return NotFound();
    }

    private static bool IsPathSafe(string path)
    {
        if (string.IsNullOrEmpty(path)) return false;

        var fullPath = Path.GetFullPath(path);
        var basePath = Path.GetFullPath(WebApp.GetPhysicalFilePath(""));
        if (!basePath.EndsWith(Path.DirectorySeparatorChar))
            basePath += Path.DirectorySeparatorChar;

        return fullPath.StartsWith(basePath, StringComparison.OrdinalIgnoreCase);
    }
}
