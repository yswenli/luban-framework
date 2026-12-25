/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              | |____|                    \ \        / /       | |
 | |   | | | |  _ < / _` | '_ \  |  __| '__| '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_|  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.AIAgent.Attachments
*文件名： AttachmentRef
*描述：当前回合用户消息携带的附件引用（文件名 + 源路径），供同轮后续请求降级为引用占位
*
*****************************************************************************/

namespace LuBan.AIAgent.Attachments;

/// <summary>
/// 附件引用：随消息 <c>AdditionalProperties</c> 传递，只带元数据，不带内容。
/// </summary>
/// <param name="FileName">文件名（不含目录）。</param>
/// <param name="SourcePath">源文件绝对路径；可能为空。</param>
/// <param name="Kind">附件类型。</param>
public record AttachmentRef(string FileName, string? SourcePath, AttachmentKind Kind);
