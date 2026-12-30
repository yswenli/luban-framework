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
*命名空间：LuBan.Web.SaeaAdapter.Tests.Tests.Support
*文件名： RecordingStream
*版本号： V1.0.0.0
*唯一标识：36246b76-38d6-4527-bb7f-109db8f97426
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/30 12:00:00
*描述：转发写入并记录文本的响应流包装，供 SetResponseBody 用例使用。
*
*=================================================
*修改标记
*修改时间：2026/12/30 12:00:00
*修改人： yswenli
*版本号： V1.0.0.0
*描述：新增，转发写入到内层流并累积 UTF-8 文本，释放时不关闭内层流。
*
*****************************************************************************/
using System.Text;

namespace LuBan.Web.SaeaAdapter.Tests.Tests.Support;

/// <summary>
/// 响应流包装：写入与刷新转发给内层流，同时把写入的 UTF-8 文本累积到 Captured，
/// 释放时不关闭内层流，由框架统一释放原生响应流。
/// </summary>
public sealed class RecordingStream : Stream
{
    private readonly Stream _inner;

    private readonly StringBuilder _captured = new();

    private readonly object _sync = new();

    private bool _disposed;

    /// <summary>
    /// 包装指定内层流。
    /// </summary>
    /// <param name="inner">实际接收写入的内层流</param>
    public RecordingStream(Stream inner)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    }

    /// <summary>
    /// 到目前为止写入并成功转发的 UTF-8 文本，释放后仍可读取。
    /// </summary>
    public string Captured
    {
        get
        {
            lock (_sync)
            {
                return _captured.ToString();
            }
        }
    }

    /// <inheritdoc />
    public override bool CanRead => _inner.CanRead;

    /// <inheritdoc />
    public override bool CanSeek => _inner.CanSeek;

    /// <inheritdoc />
    public override bool CanWrite => !_disposed && _inner.CanWrite;

    /// <inheritdoc />
    public override long Length => _inner.Length;

    /// <inheritdoc />
    public override long Position
    {
        get => _inner.Position;
        set => _inner.Position = value;
    }

    /// <inheritdoc />
    public override void Flush()
    {
        ThrowIfDisposed();

        _inner.Flush();
    }

    /// <inheritdoc />
    public override Task FlushAsync(CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        return _inner.FlushAsync(cancellationToken);
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count)
    {
        ThrowIfDisposed();

        return _inner.Read(buffer, offset, count);
    }

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin)
    {
        ThrowIfDisposed();

        return _inner.Seek(offset, origin);
    }

    /// <inheritdoc />
    public override void SetLength(long value)
    {
        ThrowIfDisposed();

        _inner.SetLength(value);
    }

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count)
    {
        ThrowIfDisposed();

        _inner.Write(buffer, offset, count);

        Append(buffer, offset, count);
    }

    /// <inheritdoc />
    public override async Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();

        await _inner.WriteAsync(buffer, offset, count, cancellationToken).ConfigureAwait(false);

        Append(buffer, offset, count);
    }

    /// <inheritdoc />
    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        await _inner.WriteAsync(buffer, cancellationToken).ConfigureAwait(false);

        lock (_sync)
        {
            _captured.Append(Encoding.UTF8.GetString(buffer.Span));
        }
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        _disposed = true;

        base.Dispose(disposing);
    }

    /// <inheritdoc />
    public override ValueTask DisposeAsync()
    {
        _disposed = true;

        GC.SuppressFinalize(this);

        return default;
    }

    private void Append(byte[] buffer, int offset, int count)
    {
        lock (_sync)
        {
            _captured.Append(Encoding.UTF8.GetString(buffer, offset, count));
        }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(RecordingStream));
    }
}
