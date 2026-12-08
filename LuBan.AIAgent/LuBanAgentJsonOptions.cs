/****************************************************************************
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.AIAgent
*文件名： LuBanAgentJsonOptions
*描述：工具返回值与会话历史共用的 JSON 序列化口径
*
*****************************************************************************/

using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Microsoft.Extensions.AI;

namespace LuBan.AIAgent;

/// <summary>
/// 工具返回值与会话历史入库共用的 JSON 口径：沿用 Microsoft.Extensions.AI 默认字段命名，中文保留原样。
/// </summary>
internal static class LuBanAgentJsonOptions
{
    /// <summary>
    /// 编码器设为 <see cref="JavaScriptEncoder.UnsafeRelaxedJsonEscaping"/>，
    /// 避免模型把工具结果/历史里的 <c>\uXXXX</c> 当成原始文本复制进后续工具参数。
    /// </summary>
    public static readonly JsonSerializerOptions Unescaped = new(AIJsonUtilities.DefaultOptions)
    {
        // AIFunctionFactory 会把 SerializerOptions 置为只读；未显式给 resolver 时会抛
        // "JsonSerializerOptions instance must specify a TypeInfoResolver setting before being marked as read-only"
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>
    /// 附件记录沿用原来的 PascalCase 字段名：历史读取方按 <c>Kind</c>/<c>FileSize</c> 等原名解析，
    /// 换成 camelCase 会让旧记录与上下文压缩估算全部失效。
    /// </summary>
    public static readonly JsonSerializerOptions UnescapedPascalCase = new()
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
}
