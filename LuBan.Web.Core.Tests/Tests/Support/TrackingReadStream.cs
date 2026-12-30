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
*命名空间：LuBan.Web.Core.Tests.Support
*文件名： TrackingReadStream
*版本号： net10.0
*唯一标识：17b97b9e-7168-4e64-9a7b-d8e6ce3c6439
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/31 14:00:00
*描述：记录读取量与释放状态的只读内存流，供延迟流式文件结果用例使用
*
*=================================================
*修改标记
*修改时间：2026/12/31 14:00:00
*修改人： yswenli
*版本号： net10.0
*描述：新增，提供可定位/不可定位两种模式的读取量与释放状态记录
*
*****************************************************************************/
namespace LuBan.Web.Core.Tests.Support;

/// <summary>
/// 记录读取量与释放状态的只读内存流。
/// </summary>
public sealed class TrackingReadStream : Stream
{
    private readonly MemoryStream _inner;

    private readonly bool _canSeek;

    /// <summary>
    /// 以指定正文创建记录流。
    /// </summary>
    /// <param name="payload">正文</param>
    /// <param name="canSeek">是否可定位，默认 true</param>
    public TrackingReadStream(byte[] payload, bool canSeek = true)
    {
        _inner = new MemoryStream(payload, false);
        _canSeek = canSeek;
    }

    /// <summary>
    /// 累计 Read 返回的字节数。
    /// </summary>
    public long BytesRead { get; private set; }

    /// <summary>
    /// 是否已被释放。
    /// </summary>
    public bool IsDisposed { get; private set; }

    /// <inheritdoc />
    public override bool CanRead => !IsDisposed;

    /// <inheritdoc />
    public override bool CanSeek => !IsDisposed && _canSeek;

    /// <inheritdoc />
    public override bool CanWrite => false;

    /// <inheritdoc />
    public override long Length => _canSeek ? _inner.Length : throw new NotSupportedException();

    /// <inheritdoc />
    public override long Position
    {
        get => _canSeek ? _inner.Position : throw new NotSupportedException();
        set
        {
            if (!_canSeek) throw new NotSupportedException();
            _inner.Position = value;
        }
    }

    /// <inheritdoc />
    public override void Flush()
    {
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count)
    {
        if (IsDisposed) throw new ObjectDisposedException(nameof(TrackingReadStream));

        var read = _inner.Read(buffer, offset, count);

        BytesRead += read;

        return read;
    }

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin)
    {
        if (!_canSeek) throw new NotSupportedException();
        if (IsDisposed) throw new ObjectDisposedException(nameof(TrackingReadStream));
        return _inner.Seek(offset, origin);
    }

    /// <inheritdoc />
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        IsDisposed = true;

        if (disposing)
            _inner.Dispose();

        base.Dispose(disposing);
    }
}
