/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |     _   | |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__ _ __| | __
 | |    | |  |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \\ \/  \/ / _ \| '__|/ /
 | |____| |__| |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/ \  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
 *Copyright @ yswenli All Rights Reserved.
 *CLR版本： .net10.0
 *命名空间：LuBan.AIAgent.Hosting
 *文件名： TokenEstimation
 *描述：无真实 tokenizer 时的统一估算口径
 *
 *****************************************************************************/
namespace LuBan.AIAgent.Hosting;

/// <summary>
/// 轻量 token 估算：CJK 字符按 1 token，其余按 4 字符 1 token。
/// </summary>
/// <remarks>
/// 仅用于预算/压缩触发判断，不用于计费。全仓库统一口径，避免不同调用点
/// 各用一套比例（例如 <c>len / 4</c> 会把中文历史低估约 4 倍）。
/// 真实用量以供应商返回的 usage 为准。
/// </remarks>
public static class TokenEstimation
{
    /// <summary>估算文本 token 数；空白或 null 返回 0。</summary>
    /// <param name="text">待估算文本。</param>
    /// <returns>估算 token 数。</returns>
    public static int EstimateTokens(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }

        var cjk = 0;
        foreach (var ch in text)
        {
            if (IsCjk(ch))
            {
                cjk++;
            }
        }

        var other = text.Length - cjk;
        return cjk + (other + 3) / 4;
    }

    /// <summary>判断字符是否属于按 1 字符 1 token 估算的 CJK 区间。</summary>
    /// <param name="ch">字符。</param>
    /// <returns>属于 CJK 区间返回 true。</returns>
    public static bool IsCjk(char ch)
        => ch is >= '\u3000' and <= '\u9FFF'
           or >= '\uAC00' and <= '\uD7AF'
           or >= '\uFF00' and <= '\uFFEF';
}