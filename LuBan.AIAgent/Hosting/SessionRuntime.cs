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
*命名空间：LuBan.AIAgent.Hosting
*文件名： SessionRuntime
*版本号： V1.0.0.0
*唯一标识：f980a6dc-17be-4a5b-a460-987b10911e4a
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/10/10
*描述：单个会话的运行时：拥有会话级 DI scope、回合队列与串行运行循环，
*每个回合在会话临时目录作用域内执行，保证同会话内按序处理、临时文件彼此隔离。
*
*=================================================
*修改标记
*修改时间：2026/10/29
*修改人： yswenli
*版本号： V1.0.0.1
*描述：DisposeAsync 显式释放会话缓存的 Agent（不在 DI 容器内，scope 管不到）
*
*****************************************************************************/

namespace LuBan.AIAgent.Hosting;

/// <summary>
/// 单个会话的运行时。拥有一个会话级 <see cref="DiContainer"/>、回合队列与串行运行循环。
/// 同一会话的所有回合按入队顺序串行执行；不同会话各自独立，互不干扰。
/// </summary>
public sealed class SessionRuntime : IAsyncDisposable
{
    private readonly DiContainer _scope;
    private readonly Channel<RuntimeTurn> _queue = Channel.CreateUnbounded<RuntimeTurn>();
    private readonly CancellationTokenSource _cts = new();
    private Task? _loop;
    private int _running;
    private int _pendingReload;
    private int _disposed;
    private ExecutionContext? _baseContext;

    /// <summary>会话标识。</summary>
    public string SessionId { get; }

    /// <summary>会话作用域内的上下文（由本会话 scope 的 <see cref="Defaults.DefaultContextState"/> 派生）。</summary>
    public ISessionContext SessionContext { get; }

    /// <summary>会话作用域的服务提供者（用于在会话 scope 内解析 scoped 服务）。</summary>
    public DiContainer Services => _scope;

    /// <summary>本会话当前缓存的 Agent 实例（无状态路由器在会话 scope 内构建）。</summary>
    public LuBanAgent? Agent { get; set; }

    /// <summary>本会话 Agent 绑定的工作区（用于切换工作区后重建）。</summary>
    public WorkspaceDescriptor? Workspace { get; set; }

    /// <summary>本会话 Agent 当前绑定的构建覆盖项（人设 / 工具开关）；变化时需重建。</summary>
    public AgentBuildOverrides? BuildOverrides { get; set; }

    /// <summary>本会话 Agent 当前绑定的模型限定名；会话切换模型时需重建。</summary>
    public string? ModelName { get; set; }

    /// <summary>构建 Agent 时工作区根目录 AGENTS.md 的内容版本；文件变化时需重建。</summary>
    public string? AgentsMdVersion { get; set; }

    /// <summary>AGENTS.md 持续不可读时是否已记录告警，避免每轮重复输出。</summary>
    public bool AgentsMdUnreadableNotified { get; set; }

    /// <summary>标记：回合结束后需重载 Agent 上下文。</summary>
    public bool PendingReload => Volatile.Read(ref _pendingReload) == 1;

    /// <summary>请求延迟重载（回合结束后执行）。</summary>
    /// <remarks>由 UI 线程写入、运行线程读取，故用 volatile 写保证可见性。</remarks>
    public void RequestReload() => Volatile.Write(ref _pendingReload, 1);

    /// <summary>消费重载标记（调用方负责释放 Agent 后复位）。</summary>
    /// <remarks>用原子交换保证同一标记只会被消费一次（UI 与运行线程可能并发触发）。</remarks>
    public bool ConsumePendingReload() => Interlocked.Exchange(ref _pendingReload, 0) == 1;

    /// <summary>当前是否正在执行某个回合。</summary>
    public bool IsRunning => Volatile.Read(ref _running) == 1;

    /// <summary>最近活动时间（用于空闲卸载）。</summary>
    public DateTimeOffset LastActive { get; private set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// 创建会话运行时。
    /// </summary>
    /// <param name="scope">会话级 DI scope。</param>
    /// <param name="sessionId">会话标识。</param>
    /// <param name="sessionContext">会话上下文。</param>
    public SessionRuntime(DiContainer scope, string sessionId, ISessionContext sessionContext)
    {
        _scope = scope;
        SessionId = sessionId;
        SessionContext = sessionContext;
    }

    /// <summary>启动运行循环（幂等）。</summary>
    /// <remarks>
    /// 运行循环是长驻后台任务，只在启动时快照一次 <see cref="ExecutionContext"/>；
    /// 调用方在入队时写入的 AsyncLocal（如 token 预算的会话上下文）不会随通道投递进入此处，
    /// 故上下文由 <see cref="RuntimeTurn.ExecutionContext"/> 按回合携带并在执行回合时恢复。
    /// </remarks>
    public void Start() => _loop ??= Task.Run(ProcessLoopAsync);

    /// <summary>
    /// 刷新运行循环的基础 <see cref="ExecutionContext"/>。
    /// </summary>
    /// <param name="context">调用方当前上下文的快照；传 null 表示清除。</param>
    /// <remarks>
    /// <para>
    /// 运行循环的自身上下文在 <see cref="Start"/> 时只快照一次，之后无法更改。
    /// 而运行时可能在「不带回合作用域」的流程里先被创建（例如打开会话时预热），
    /// 此后循环内直接读 AsyncLocal 的调用就永远拿不到回合作用域。
    /// </para>
    /// <para>
    /// 回合级上下文优先用 <see cref="RuntimeTurn.ExecutionContext"/>（入队时捕获，最精确）；
    /// 该捕获缺失时（流被抑制等）回退到本处刷新的基础上下文，作为兜底而不是空跑。
    /// </para>
    /// </remarks>
    public void UpdateBaseExecutionContext(ExecutionContext? context)
        => Volatile.Write(ref _baseContext, context);

    /// <summary>入队一个回合。</summary>
    /// <param name="turn">回合。</param>
    /// <param name="cancellationToken">入队取消令牌。</param>
    public ValueTask EnqueueAsync(RuntimeTurn turn, CancellationToken cancellationToken = default)
    {
        LastActive = DateTimeOffset.UtcNow;
        // 在入队方（调用方）流程上捕获 ExecutionContext：回合里的 AsyncLocal 归因依赖它，
        // 而运行循环自身的 EC 只在 Start() 时快照一次，不能作为消息级上下文载体。
        // ExecutionContext 被流抑制时 Capture() 返回 null，此时退化为原行为。
        turn.ExecutionContext ??= ExecutionContext.Capture();
        return _queue.Writer.WriteAsync(turn, cancellationToken);
    }

    private async Task ProcessLoopAsync()
    {
        try
        {
            await foreach (var turn in _queue.Reader.ReadAllAsync(_cts.Token))
            {
                Interlocked.Exchange(ref _running, 1);
                try
                {
                    // 取出后即清空引用，避免回合对象长期持有调用方的 ExecutionContext。
                    // 入队侧捕获缺失时回退到最近刷新的基础上下文，避免回合完全脱离回合作用域。
                    var turnContext = turn.ExecutionContext ?? Volatile.Read(ref _baseContext);
                    turn.ExecutionContext = null;
                    await RunWithExecutionContextAsync(turnContext, async () =>
                    {
                        using var tempScope = TempDirectory.Push(
                            new StaticTempDirectoryProvider(SessionContext.ResolveTempDirectory()));
                        await turn.RunAsync(SessionContext, turn.CancellationToken).ConfigureAwait(false);
                    }).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // 回合被取消（Esc/新会话），静默跳过，保持循环存活
                }
                catch (Exception ex)
                {
                    Logger.Error($"会话运行时回合执行失败: {SessionId}", ex);
                }
                finally
                {
                    Interlocked.Exchange(ref _running, 0);
                    LastActive = DateTimeOffset.UtcNow;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // 运行循环被 Dispose 取消
        }
    }

    /// <summary>
    /// 在指定 <see cref="ExecutionContext"/> 内启动回合任务并等待完成；上下文为空时等价于直接执行。
    /// </summary>
    /// <remarks>
    /// <see cref="ExecutionContext.Run(ExecutionContext, ContextCallback, object?)"/> 只接受同步回调：
    /// 在回调内启动异步回合体并引出其 <see cref="Task"/>，再在循环自身的上下文里等待。
    /// 回合体首个 await 之前的同步段与后续续体都会沿用被恢复的上下文；
    /// 回调返回时 Run 会自动把运行循环的上下文还原。
    /// </remarks>
    private static async Task RunWithExecutionContextAsync(ExecutionContext? executionContext, Func<Task> turnBody)
    {
        if (executionContext is null)
        {
            await turnBody().ConfigureAwait(false);
            return;
        }

        var state = new TurnRunState(turnBody);
        ExecutionContext.Run(executionContext, static s =>
        {
            var runState = (TurnRunState)s!;
            runState.Task = runState.Body();
        }, state);

        if (state.Task is not null)
        {
            await state.Task.ConfigureAwait(false);
        }
    }

    /// <summary>承接 <see cref="ExecutionContext.Run"/> 回调里启动的回合任务。</summary>
    private sealed class TurnRunState(Func<Task> body)
    {
        public Func<Task> Body { get; } = body;

        public Task? Task { get; set; }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1) return;
        _queue.Writer.TryComplete();
        _cts.Cancel();
        if (_loop is not null)
        {
            try { await _loop; } catch { }
        }
        _cts.Dispose();

        // 会话缓存的 Agent 不在 DI 容器内，scope.Dispose 释放不到，必须显式释放
        if (Agent is { } agent)
        {
            Agent = null;
            try { agent.Dispose(); }
            catch (Exception ex) { Logger.Warn($"释放会话 Agent 失败: {SessionId}", ex); }
        }

        // 会话级外部资源（后台 Shell、浏览器面板等）随会话卸载一并终止。
        // 必须在 scope 释放之前执行：钩子实现要解析 scoped 服务来还原该会话的隔离键。
        // 解析本身也要兜住：钩子依赖的服务若未注册，不能让清理阶段把 Dispose 带崩。
        try
        {
            foreach (var cleanup in _scope.GetServices<ISessionResourceCleanup>())
            {
                try { cleanup.Cleanup(SessionId); }
                catch (Exception ex) { Logger.Warn($"释放会话资源失败: {cleanup.GetType().Name}", ex); }
            }
        }
        catch (Exception ex)
        {
            Logger.Warn($"解析会话资源清理钩子失败: {SessionId}", ex);
        }

        _scope.Dispose();
    }
}

/// <summary>
/// 一个待执行的会话回合：承载文本、执行委托与本轮取消令牌。
/// 执行委托由宿主提供（调用 Agent 流式运行并把事件推入该会话事件流）。
/// </summary>
public sealed class RuntimeTurn
{
    /// <summary>本轮输入文本。</summary>
    public required string Text { get; init; }

    /// <summary>实际执行委托；入参为本会话上下文与本轮取消令牌。</summary>
    public required Func<ISessionContext, CancellationToken, Task> RunAsync { get; init; }

    /// <summary>本轮取消令牌。</summary>
    public CancellationToken CancellationToken { get; init; }

    /// <summary>
    /// 入队时捕获的调用方 <see cref="System.Threading.ExecutionContext"/>。
    /// 由 <see cref="SessionRuntime.EnqueueAsync"/> 自动填充；运行循环执行本回合前会恢复该上下文，
    /// 使调用方在流程上设置的 AsyncLocal 对回合内的调用可见。回合开始执行后即被清空引用。
    /// </summary>
    public ExecutionContext? ExecutionContext { get; set; }
}