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
*Company：Walle
*命名空间：LuBan.AIAgent.Configuration.Providers
*文件名： ProviderDefaults
*版本号： V1.0.0.0
*唯一标识：3ae1ada5-f557-4002-bfb7-a821ff972a51
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/10/26
*描述：内置 Provider 的默认 BaseUrl 与模型清单（纯只读静态数据，无配置绑定与刷新状态）
*
*****************************************************************************/

namespace LuBan.AIAgent.Configuration.Providers;

/// <summary>内置 Provider 的默认端点与模型清单（纯只读数据）。</summary>
public static class ProviderDefaults
{
    private static readonly IReadOnlyDictionary<string, string> DefaultBaseUrls =
        new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["openai"] = "https://api.openai.com/v1/",
            ["deepseek"] = "https://api.deepseek.com/v1/",
            ["kimi"] = "https://api.moonshot.cn/v1/",
            ["glm"] = "https://open.bigmodel.cn/api/paas/v4/",
            ["qwen"] = "https://dashscope.aliyuncs.com/compatible-mode/v1/",
            ["doubao"] = "https://ark.cn-beijing.volces.com/api/v3/",
            ["ollama"] = "http://localhost:11434/v1/",
            ["ernie"] = "https://qianfan.baidubce.com/v2/",
            ["minimax"] = "https://api.minimax.chat/v1/",
            ["hunyuan"] = "https://api.hunyuan.cloud.tencent.com/v1/",
            ["mimo"] = "https://api.xiaomi.com/v1/",
            ["xai"] = "https://api.x.ai/v1/",
            ["qianfan"] = "https://qianfan.baidubce.com/v2/",
            ["tencent-ti"] = "https://api.lkeap.cloud.tencent.com/v1/",
            ["huawei-pangu"] = "https://pangu.huaweicloud.com/v1/",
            ["bedrock"] = "https://bedrock-runtime.us-east-1.amazonaws.com/",
            ["openrouter"] = "https://openrouter.ai/api/v1/",
            ["ark"] = "https://ark.cn-beijing.volces.com/api/v3/",
            ["bailian"] = "https://dashscope.aliyuncs.com/compatible-mode/v1/"
        });

    private static readonly IReadOnlyDictionary<string, string[]> DefaultModels =
        new ReadOnlyDictionary<string, string[]>(new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["openai"] =
            [
                "gpt-6.2-astra", "gpt-6.2-sol", "gpt-6.1-terra", "gpt-6-sol", "gpt-6-luna", "gpt-5.1",
                "gpt-4.1", "gpt-4.1-mini", "gpt-4.1-nano", "gpt-4o", "gpt-4o-mini",
                "o1", "o1-mini", "o1-pro", "o3", "o3-mini", "o3-pro", "o4-mini"
            ],
            ["azure"] = ["gpt-4o", "gpt-4o-mini", "gpt-4-turbo", "gpt-4", "gpt-35-turbo"],
            ["deepseek"] = ["deepseek-flash", "deepseek-v4-pro"],
            ["kimi"] = ["kimi-k3.1-pro", "kimi-k3.1-pro-highspeed", "kimi-k3"],
            ["glm"] =
            [
                "glm-5.3-flashx", "glm-5.3-flashx-legal",
                "glm-5.3", "glm-5.3-flash", "glm-5.2", "glm-5.1", "glm-5", "glm-5-turbo",
                "glm-4.7", "glm-4.7-flash", "glm-4.6", "glm-4.5-air", "glm-4.5-flash",
                "glm-4-long", "glm-4-flash-250414",
                "glm-5v-turbo", "glm-4.6v", "glm-4.6v-flash",
                "glm-4.1v-thinking-flash", "glm-4.1v-thinking-flashx", "glm-4v-flash", "glm-ocr"
            ],
            ["qwen"] =
            [
                "qwen4-max", "qwen4-max-preview",
                "qwen3.8-max", "qwen3.8-flash", "qwen3.7-plus", "qwen3.7-flash",
                "qwen3.6-plus", "qwen3.6-flash", "qwen3.5-plus", "qwen3.5-flash",
                "qwen3.5-omni-plus", "qwen3-vl-plus", "qwen3-vl-flash",
                "qwen-vl-max", "qwen-vl-plus", "qvq-max", "qvq-plus"
            ],
            ["doubao"] =
            [
                "doubao-seed-evolving", "doubao-seed-2-1-pro-260915",
                "doubao-seed-2-1-lite-260915", "doubao-seed-2-1-turbo-260628",
                "deepseek-v4.1-flash",
                "doubao-1.5-vision-pro", "doubao-1.5-vision-lite",
                "doubao-vision-pro", "doubao-vision-lite"
            ],
            ["claude"] =
            [
                "claude-fable-5-2", "claude-opus-5-5", "claude-sonnet-5-5", "claude-haiku-5-5",
                "claude-fable-5-1", "claude-opus-5", "claude-sonnet-5", "claude-opus-4-8",
                "claude-opus-4-7", "claude-sonnet-4-6", "claude-haiku-4-5"
            ],
            ["gemini"] =
            [
                "gemini-4-argon", "gemini-4-carbon", "gemini-4-neon", "gemini-4-hydrogen",
                "gemini-3.8-flash", "gemini-3.6-flash", "gemini-3.5-flash-lite",
                "gemini-2.5-pro", "gemini-2.5-flash"
            ],
            ["ollama"] = ["llama3.1", "llama3.2", "qwen2.5", "deepseek-coder-v2", "codellama"],
            ["ernie"] =
            [
                "ernie-5.5-flash-preview",
                "ernie-4.5", "ernie-4.0-turbo", "ernie-4.0-vision",
                "ernie-3.5-8k", "ernie-3.5-vision", "ernie-speed-pro", "ernie-lite-pro"
            ],
            ["minimax"] =
            [
                "MiniMax-M3.1-Flash",
                "MiniMax-M3", "MiniMax-M2.7", "MiniMax-M2.7-highspeed",
                "MiniMax-M2.5", "MiniMax-M2.5-highspeed", "MiniMax-H3"
            ],
            ["hunyuan"] =
            [
                "hunyuan-turbos-vision", "hunyuan-t1-vision",
                "hunyuan-turbos-vision-video", "tencent-hy-vision-1.5-instruct",
                "hunyuan-turbo", "hunyuan-pro", "hunyuan-standard", "hunyuan-lite"
            ],
            ["mimo"] = ["mimo-v2.6-pro", "mimo-v2.6-pro-ultraspeed", "mimo-v2.6-flash", "mimo-v2.5-pro"],
            ["xai"] = ["grok-4.7", "grok-4.6", "grok-4.5", "grok-4.20", "grok-4", "grok-3", "grok-3-mini", "grok-3-fast", "grok-2-vision"],
            ["qianfan"] =
            [
                "ernie-5.5-flash-preview",
                "ernie-4.5", "ernie-4.0-turbo", "ernie-4.0-vision",
                "ernie-3.5-8k", "ernie-3.5-vision", "ernie-speed-pro", "ernie-lite-pro"
            ],
            ["tencent-ti"] =
            [
                "hunyuan-turbos-vision", "hunyuan-t1-vision",
                "hunyuan-turbo", "hunyuan-pro", "hunyuan-standard", "hunyuan-lite"
            ],
            ["huawei-pangu"] = ["pangu-7b", "pangu-13b", "pangu-52b"],
            ["bedrock"] =
            [
                "anthropic.claude-opus-4-20250515-v1:0", "anthropic.claude-sonnet-4-20250515-v1:0",
                "anthropic.claude-3-5-sonnet-20241022-v1:0", "anthropic.claude-3-7-sonnet-20250219-v1:0",
                "meta.llama3-8b-instruct-v1:0", "meta.llama4-maverick-v1:0"
            ],
            ["ark"] = ["doubao-pro-32k", "doubao-pro-128k", "doubao-lite-32k", "doubao-lite-128k"],
            ["bailian"] =
            [
                "qwen-turbo", "qwen-plus", "qwen-max", "qwen-max-longcontext",
                "qwen2.5-72b-instruct", "qwen2.5-32b-instruct"
            ],
            ["openrouter"] =
            [
                "openai/gpt-6.2-astra", "openai/gpt-6.2-sol", "openai/gpt-6.1-terra",
                "openai/gpt-6-sol", "openai/gpt-6-luna", "openai/gpt-5.1",
                "anthropic/claude-fable-5.2", "anthropic/claude-opus-5.5",
                "anthropic/claude-sonnet-5.5", "anthropic/claude-haiku-5.5", "anthropic/claude-opus-5",
                "google/gemini-4-argon", "google/gemini-4-carbon", "google/gemini-4-neon",
                "google/gemini-4-hydrogen", "google/gemini-3.8-flash",
                "deepseek/deepseek-v4.1-flash", "deepseek/deepseek-v4-pro",
                "moonshotai/kimi-k3.1-pro", "z-ai/glm-5.3-flashx", "qwen/qwen4-max",
                "minimax/minimax-m3.1-flash", "x-ai/grok-4.7", "xiaomi/mimo-v2.6-pro",
                "meta/llama-4-maverick"
            ]
        });

    /// <summary>全部内置 Provider 标识（按模型表声明顺序）。</summary>
    public static IReadOnlyList<string> ProviderIds { get; } = [.. DefaultModels.Keys];

    /// <summary>取默认 BaseUrl；未知 Provider 返回 null。</summary>
    /// <param name="providerId">Provider 标识（大小写不敏感）。</param>
    public static string? GetDefaultBaseUrl(string providerId)
        => string.IsNullOrWhiteSpace(providerId)
            ? null
            : DefaultBaseUrls.TryGetValue(providerId, out var url) ? url : null;

    /// <summary>取默认模型清单；未知 Provider 返回空集合。</summary>
    /// <param name="providerId">Provider 标识（大小写不敏感）。</param>
    public static IReadOnlyList<string> GetDefaultModels(string providerId)
        => string.IsNullOrWhiteSpace(providerId)
            ? Array.Empty<string>()
            : DefaultModels.TryGetValue(providerId, out var models) ? models : Array.Empty<string>();
}