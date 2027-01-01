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
*命名空间：LuBan.XTestProject
*文件名： SseEventWriterUnitTest
*版本号： V1.0.0.0
*唯一标识：e6a1c4f9-3d72-4b58-9c06-5f2b8d7a0e13
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/10/29
*描述：SSE 事件写入与心跳泵单元测试
*
*=================================================
*修改标记
*修改时间：2026/10/29
*修改人： yswenli
*版本号： V1.0.0.0
*描述：SSE 事件写入与心跳泵单元测试
*
*****************************************************************************/

using System.Text;

using LuBan.AIAgent.Protocol;
using LuBan.Web.Core.AspNetCore;

using SAEA.Http;
using SAEA.Http.Base;
using SAEA.Http.Model;

namespace LuBan.XTestProject;

[TestClass]
public class SseEventWriterUnitTest
{
    /// <summary>
    /// 单测作用域：承载独立 SAEA 宿主上下文、响应体流与临时站点目录，结束时恢复当前上下文并清理。
    /// </summary>
    private sealed class Scope : IDisposable
    {
        private readonly string _rootDirectory;
        private readonly IHttpContext? _previous;
        private bool _disposed;

        public Scope(SseEventWriter writer, SAEA.MVC.Hosting.HttpContext context, MemoryStream body, string rootDirectory, IHttpContext? previous)
        {
            Writer = writer;
            Context = context;
            Body = body;
            _rootDirectory = rootDirectory;
            _previous = previous;
        }

        public SseEventWriter Writer { get; }

        public SAEA.MVC.Hosting.HttpContext Context { get; }

        public MemoryStream Body { get; }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            HttpContextBase.ClearCurrentContext();
            if (_previous != null) HttpContextBase.SetCurrentContext(_previous);

            Context.Dispose();
            Body.Dispose();

            try
            {
                if (Directory.Exists(_rootDirectory)) Directory.Delete(_rootDirectory, true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    /// <summary>
    /// 创建未启动监听的 SAEA 上下文并绑定为当前请求上下文，响应体写入内存流。
    /// </summary>
    /// <returns>测试作用域，使用完由调用方释放</returns>
    private static Scope Build()
    {
        var rootName = "luban-sse-" + Guid.NewGuid().ToString("N");
        var rootDirectory = SAEA.Common.IO.PathHelper.GetCurrentPath(rootName);

        var host = new WebHost(typeof(SAEA.MVC.Hosting.HttpContext), rootName, 0);
        var context = new SAEA.MVC.Hosting.HttpContext(host);
        var body = new MemoryStream();
        context.ResponseBody = body;

        var previous = HttpContextBase.Current;
        HttpContextBase.SetCurrentContext(context);

        return new Scope(new SseEventWriter(context.Response, AgentEventProtocol.PayloadJsonOptions), context, body, rootDirectory, previous);
    }

    [TestMethod]
    public async Task StartAsync_SetsHeaders()
    {
        using var scope = Build();

        await scope.Writer.StartAsync(CancellationToken.None);

        StringAssert.StartsWith(scope.Context.Response.ContentType, "text/event-stream");
        Assert.AreEqual("no-cache", scope.Context.Response.Headers["Cache-Control"]);
    }

    [TestMethod]
    public async Task WriteEventAsync_WritesNameAndCamelCaseSingleLineJson()
    {
        using var scope = Build();
        await scope.Writer.StartAsync(CancellationToken.None);

        await scope.Writer.WriteEventAsync("text.delta", new { delta = "你好", llmRound = 1 }, CancellationToken.None);

        var text = Encoding.UTF8.GetString(scope.Body.ToArray());
        StringAssert.Contains(text, "event: text.delta\n");
        StringAssert.Contains(text, "\"delta\":\"你好\"");
        StringAssert.Contains(text, "\"llmRound\":1");
        Assert.IsFalse(text.Contains("\r"));
        Assert.AreEqual(1, CountOccurrences(text, "data: "));
    }

    [TestMethod]
    public async Task WriteCommentAsync_WritesSseComment()
    {
        using var scope = Build();
        await scope.Writer.StartAsync(CancellationToken.None);

        await scope.Writer.WriteCommentAsync("ping", CancellationToken.None);

        StringAssert.Contains(Encoding.UTF8.GetString(scope.Body.ToArray()), ": ping");
    }

    [TestMethod]
    public async Task Pump_WritesHeartbeatWhileWaitingForNextFrame()
    {
        using var scope = Build();
        var gate = new TaskCompletionSource();

        async IAsyncEnumerable<AgentEventFrame> Frames(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
        {
            yield return new AgentEventFrame("session", new { sessionId = "s1", created = false });
            await gate.Task.WaitAsync(ct);
            yield return new AgentEventFrame("done", new { sessionId = "s1", elapsedMs = 1 });
        }

        var pump = SseEventPump.PumpAsync(
            Frames(), scope.Writer, TimeSpan.FromMilliseconds(50), CancellationToken.None);

        await Task.Delay(300);
        var partial = Encoding.UTF8.GetString(scope.Body.ToArray());
        StringAssert.Contains(partial, "event: session");
        StringAssert.Contains(partial, ": ping");
        Assert.IsFalse(partial.Contains("event: done"));

        gate.SetResult();
        await pump;

        var final = Encoding.UTF8.GetString(scope.Body.ToArray());
        StringAssert.Contains(final, "event: done");
    }

    [TestMethod]
    public async Task Pump_DoesNotLoseFrames_WhenFramesArriveFasterThanHeartbeat()
    {
        using var scope = Build();

        async IAsyncEnumerable<AgentEventFrame> Frames(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
        {
            for (var i = 0; i < 5; i++)
                yield return new AgentEventFrame("text.delta", new { delta = i.ToString(), llmRound = 1 });
            await Task.Yield();
        }

        await SseEventPump.PumpAsync(Frames(), scope.Writer, TimeSpan.FromSeconds(30), CancellationToken.None);

        var text = Encoding.UTF8.GetString(scope.Body.ToArray());
        Assert.AreEqual(5, CountOccurrences(text, "event: text.delta"));
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }
        return count;
    }
}