using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Compze.Threading;
using Microsoft.Win32.SafeHandles;

namespace Compze.Tessaging._private.Transport.NamedPipes;

///<summary>The client's end of a named pipe on Windows, read and written with blocking calls that need no thread-pool thread,<br/>
/// by one thread reading and another writing at once.</summary>
///<remarks>Why it exists: a pipe opened for blocking I/O can't be read and written at once, since Windows runs the I/O on<br/>
/// such a handle one operation at a time, and a read waiting for the server's next reply would hold up every write. So the<br/>
/// pipe is opened overlapped, which allows both at once. But <see cref="PipeStream.Read(byte[], int, int)"/> on an overlapped pipe<br/>
/// waits for asynchronous I/O whose completion is handled on the thread pool. <see cref="RandomAccess"/>'s reads and writes,<br/>
/// on an overlapped handle, issue the I/O and wait on an event that the operating system sets, and they prevent the completion<br/>
/// from reaching the pool, so they need no pool thread.</remarks>
///<remarks>Disposing it from another thread ends a read or write under way, as disposing a socket does: it cancels the pipe's<br/>
/// pending I/O, with the Windows function <c>CancelIoEx</c>, and closes the pipe once every read and write has ended, so that no<br/>
/// call ever uses a closed handle. A thread can be inside a read whose I/O it hasn't issued yet, which a cancel would miss, so<br/>
/// it cancels again until every thread has left.</remarks>
[SupportedOSPlatform("windows")]
sealed partial class OverlappedPipeStream : Stream
{
   static readonly WaitTimeout CancellationRetryInterval = WaitTimeout.Milliseconds(1);

   readonly NamedPipeClientStream _pipe;
   readonly SafeFileHandle _handle;
   readonly IAwaitableMonitor _monitor = IAwaitableMonitor.New();
   int _pendingOperations;
   bool _disposed;

   internal OverlappedPipeStream(NamedPipeClientStream connectedPipe)
   {
      _pipe = connectedPipe;
      _handle = new SafeFileHandle(connectedPipe.SafePipeHandle.DangerousGetHandle(), ownsHandle: false);
   }

   public override int Read(Span<byte> buffer)
   {
      StartOperation();
      try { return RandomAccess.Read(_handle, buffer, fileOffset: 0); }
      catch(Exception cancelled) when(IsDisposalCancellation(cancelled)) { throw CreatePipeClosedException(cancelled); }
      finally { EndOperation(); }
   }

   public override void Write(ReadOnlySpan<byte> buffer)
   {
      StartOperation();
      try { RandomAccess.Write(_handle, buffer, fileOffset: 0); }
      catch(Exception cancelled) when(IsDisposalCancellation(cancelled)) { throw CreatePipeClosedException(cancelled); }
      finally { EndOperation(); }
   }

   void StartOperation() => _monitor.Update(() =>
   {
      ObjectDisposedException.ThrowIf(_disposed, this);
      _pendingOperations++;
   });

   void EndOperation() => _monitor.Update(() => { _pendingOperations--; });

   ///<summary>Cancelled I/O fails with <c>ERROR_OPERATION_ABORTED</c>, which .NET throws as an <see cref="OperationCanceledException"/>,<br/>
   /// or, cancelled as it completed, with another I/O error.</summary>
   bool IsDisposalCancellation(Exception failure) => failure is OperationCanceledException or IOException && _monitor.Read(() => _disposed);

   static IOException CreatePipeClosedException(Exception cancelled) => new("The pipe was closed during a read or a write.", cancelled);

   protected override void Dispose(bool disposing)
   {
      if(disposing && TryMarkDisposed())
      {
         while(!_monitor.TryAwait(() => _pendingOperations == 0, waitTimeout: CancellationRetryInterval))
            CancelIoEx(_handle, IntPtr.Zero);
         _handle.Dispose();
         _pipe.Dispose();
      }
      base.Dispose(disposing);
   }

   bool TryMarkDisposed() => _monitor.Update(() =>
   {
      if(_disposed) return false;
      _disposed = true;
      return true;
   });

   ///<summary>Cancels every I/O pending on <paramref name="file"/>, whichever thread issued it, when <paramref name="overlapped"/> is<br/>
   /// zero. False when none was pending, which is no failure here.</summary>
   [LibraryImport("kernel32.dll", SetLastError = true)]
   [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
   [return: MarshalAs(UnmanagedType.Bool)]
   private static partial bool CancelIoEx(SafeHandle file, IntPtr overlapped);

   public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));
   public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));
   public override void Flush() {}
   public override bool CanRead => true;
   public override bool CanWrite => true;
   public override bool CanSeek => false;
   public override long Length => throw new NotSupportedException();
   public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
   public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
   public override void SetLength(long value) => throw new NotSupportedException();
}
