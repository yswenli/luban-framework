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
*命名空间：LuBan.Web.Core
*文件名： StringCompatExtensions
*版本号： v2026.12.29.2
*唯一标识：e33cb868-d01f-441a-93e1-1b46138bdb67
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/30 12:00:00
*描述：屏蔽 SAEA.Common 在 System 命名空间下与 LuBan.Common 同名字符串扩展方法的二义性。
*
*=====================================================================
*修改标记
*修改时间：2026/12/30 12:00:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：新增，在本项目命名空间内转发到 LuBan.Common 原扩展实现。
*
*****************************************************************************/
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text;

namespace LuBan.Web.Core;

/// <summary>
/// 屏蔽 SAEA.Common 与 LuBan.Common 同名字符串扩展方法二义性的兼容扩展
/// </summary>
internal static class StringCompatExtensions
{
    /// <summary>
    /// 判断字符串是否为 null 或空
    /// </summary>
    /// <param name="str">待判断字符串</param>
    /// <returns>为 null 或空返回 true</returns>
    public static bool IsNullOrEmpty([NotNullWhen(false)] this string? str) => StringUtil.IsNullOrEmpty(str);

    /// <summary>
    /// 判断字符串是否非 null 且非空
    /// </summary>
    /// <param name="str">待判断字符串</param>
    /// <returns>非 null 且非空返回 true</returns>
    public static bool IsNotNullOrEmpty([NotNullWhen(true)] this string? str) => StringUtil.IsNotNullOrEmpty(str);

    /// <summary>
    /// 对字符串做 URL 编码
    /// </summary>
    /// <param name="str">原始字符串</param>
    /// <returns>编码后的字符串</returns>
    public static string UrlEncode(this string str) => UrlUtil.UrlEncode(str);

    /// <summary>
    /// 对字符串做 URL 解码
    /// </summary>
    /// <param name="str">编码字符串</param>
    /// <returns>解码后的字符串</returns>
    public static string UrlDecode(this string str) => UrlUtil.UrlDecode(str);

    /// <summary>
    /// 获取字符串长度
    /// </summary>
    /// <param name="str">原始字符串</param>
    /// <returns>字符长度</returns>
    public static int GetStringLength(this string str) => StringUtil.GetStringLength(str);

    /// <summary>
    /// 截取子串并解析为整数
    /// </summary>
    /// <param name="str">原始字符串</param>
    /// <param name="start">起始下标</param>
    /// <param name="count">截取长度</param>
    /// <returns>解析得到的整数</returns>
    public static int ParseToInt(this string str, int start, int count) => StringUtil.ParseToInt(str, start, count);

    /// <summary>
    /// 十六进制字符串转字节数组
    /// </summary>
    /// <param name="hexString">十六进制字符串</param>
    /// <returns>字节数组</returns>
    public static byte[] StrToHexByte(this string hexString) => StringUtil.StrToHexByte(hexString);

    /// <summary>
    /// 十六进制字符串按编码转为文本
    /// </summary>
    /// <param name="hs">十六进制字符串</param>
    /// <param name="encode">目标编码</param>
    /// <returns>解码文本</returns>
    public static string HexStringToString(this string hs, Encoding encode) => StringUtil.HexStringToString(hs, encode);

    /// <summary>
    /// 文本按编码转为十六进制字符串
    /// </summary>
    /// <param name="s">原始文本</param>
    /// <param name="encode">源编码</param>
    /// <param name="spanString">分隔串</param>
    /// <returns>十六进制字符串</returns>
    public static string StringToHexString(this string s, Encoding encode, string spanString) => StringUtil.StringToHexString(s, encode, spanString);

    /// <summary>
    /// 截取指定起始位置与长度的子串
    /// </summary>
    /// <param name="str">原始字符串</param>
    /// <param name="start">起始下标</param>
    /// <param name="length">截取长度</param>
    /// <returns>子串</returns>
    public static string Substring(this string str, int start, int length) => StringUtil.Substring(str, start, length);

    /// <summary>
    /// 从指定位置截取到末尾
    /// </summary>
    /// <param name="str">原始字符串</param>
    /// <param name="start">起始下标</param>
    /// <returns>子串</returns>
    public static string Substring(this string str, int start) => StringUtil.Substring(str, start);

    /// <summary>
    /// 按字符串分隔符拆分
    /// </summary>
    /// <param name="str">原始字符串</param>
    /// <param name="splitStr">分隔符</param>
    /// <param name="option">拆分选项</param>
    /// <returns>拆分结果</returns>
    public static string[] Split(this string str, string splitStr, StringSplitOptions option) => StringUtil.Split(str, splitStr, option);

    /// <summary>
    /// 按字符串分隔符拆分
    /// </summary>
    /// <param name="str">原始字符串</param>
    /// <param name="splitStr">分隔符</param>
    /// <returns>拆分结果</returns>
    public static string[] Split(this string str, string splitStr) => StringUtil.Split(str, splitStr);

    /// <summary>
    /// 拆分 ip 与端口
    /// </summary>
    /// <param name="ipStr">ip:port 文本</param>
    /// <returns>ip 与端口二元组</returns>
    public static (string, int) ToIPPort(this string ipStr) => StringUtil.ToIPPort(ipStr);

    /// <summary>
    /// 将 ip:port 文本转为端点
    /// </summary>
    /// <param name="remote">ip:port 文本</param>
    /// <returns>IP 端点</returns>
    public static IPEndPoint ToIPEndPoint(this string remote) => StringUtil.ToIPEndPoint(remote);
}
