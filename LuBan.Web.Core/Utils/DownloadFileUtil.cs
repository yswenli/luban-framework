/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*机器名称：YSWENLI
*公司名称：yswenli
*命名空间：LuBan.Web.Core.Utils
*文件名： DownloadFileUtil
*版本号： V1.0.0.0
*唯一标识：624e2ec3-984e-4e0f-8b64-e99ac4342eef
*当前的用户域：yswenli
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2022/7/11 13:57:22
*描述：文件下载工具类
*
*=====================================================================
*修改标记
*修改时间：2026/12/31 14:00:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：下载扩展统一由同命名空间 SaeaResultExtensions 提供，本类保留静态转发入口并改用延迟流式结果
*
*****************************************************************************/

namespace LuBan.Web.Core.Utils
{
    /// <summary>
    /// 文件下载工具类，转发到同命名空间的 <see cref="SaeaResultExtensions"/> 延迟流式下载结果
    /// </summary>
    public static class DownloadFileUtil
    {
        /// <summary>
        /// SAEA.Mvc 延迟流式下载文件
        /// </summary>
        /// <param name="stream">文件内容流；由结果在响应写出后或未写出释放时关闭</param>
        /// <param name="fileName">文件名</param>
        /// <returns></returns>
        public static ActionResult Download(Stream stream, string fileName)
        {
            return SaeaResultExtensions.Download(stream, fileName);
        }

        /// <summary>
        /// SAEA.Mvc 下载文件
        /// </summary>
        /// <param name="filePath">文件全路径</param>
        /// <returns></returns>
        public static ActionResult Download(string filePath)
        {
            return SaeaResultExtensions.Download(filePath);
        }

        /// <summary>
        /// SAEA.Mvc 下载文件
        /// </summary>
        /// <param name="txt"></param>
        /// <param name="fileName"></param>
        /// <returns></returns>
        public static ActionResult Download(string txt, string fileName)
        {
            return SaeaResultExtensions.Download(txt, fileName);
        }

        /// <summary>
        /// 下载文件
        /// </summary>
        /// <param name="env">宿主环境变量</param>
        /// <param name="fileName">指定配置目录中的静态文件名称</param>
        /// <returns></returns>
        public static ActionResult Download(HostEnvironment env, string fileName)
        {
            return SaeaResultExtensions.Download(env, fileName);
        }

        /// <summary>
        /// mvc下载文件
        /// </summary>
        /// <param name="csvStr">csv内容</param>
        /// <param name="fileName">文件名称</param>
        /// <returns></returns>
        public static ActionResult ExportCsvTextFile(string csvStr, string fileName)
        {
            return SaeaResultExtensions.ExportCsvTextFile(csvStr, fileName);
        }

        /// <summary>
        /// 下载excel或csv文件
        /// </summary>
        /// <param name="env">宿主环境变量</param>
        /// <param name="data"></param>
        /// <param name="fileName">文件名称</param>
        /// <param name="columnNameList">自定义全列名</param>
        /// <param name="splitStr">自定义csv分隔符</param>
        /// <returns></returns>
        public static ActionResult ExportFile(HostEnvironment env,
            DataTable data,
            string fileName,
            IEnumerable<string>? columnNameList = null,
            string splitStr = ",")
        {
            return SaeaResultExtensions.ExportFile(env, data, fileName, columnNameList, splitStr);
        }

        /// <summary>
        /// 下载excel或csv文件
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="env">宿主环境变量</param>
        /// <param name="data"></param>
        /// <param name="fileName">文件名称</param>
        /// <param name="columnNameList">自定义全列名</param>
        /// <param name="splitStr">自定义csv分隔符</param>
        /// <param name="namePairs">自定义部分列名</param>
        /// <returns></returns>
        public static ActionResult ExportFile<T>(HostEnvironment env,
            IEnumerable<T> data,
            string fileName,
            IEnumerable<string>? columnNameList = null,
            string splitStr = ",",
            IEnumerable<NamePair>? namePairs = null) where T : class, new()
        {
            return SaeaResultExtensions.ExportFile(env, data, fileName, columnNameList, splitStr, namePairs);
        }
    }
}
