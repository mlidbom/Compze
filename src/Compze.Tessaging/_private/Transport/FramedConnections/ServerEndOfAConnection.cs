using System.Net.Sockets;
using Compze.Threading.Tasks;

namespace Compze.Tessaging._private.Transport.FramedConnections;

///<summary>The server's end of a connection that a client opened: the byte stream the server reads the client's requests<br/>
/// from and writes its replies to, which remembers whether the server itself has closed it. A read or a write that fails once<br/>
/// the server has closed the connection fails with <see cref="ConnectionClosedByTheServerException"/>, whatever the<br/>
/// transport's stream threw.</summary>
///<remarks>The server closes connections itself, under reads and writes on other threads: one that a newer connection of<br/>
/// its client instance supersedes (<see cref="ServerPeer.TrySupersedeWith"/>), one an exchange of which failed, and every one<br/>
/// at a forced stop. What a read or a write then fails with depends on the transport and on the moment the close comes at. A<br/>
/// <see cref="NetworkStream"/> fails a read under way with a <see cref="SocketException"/> for an aborted operation, a read<br/>
/// begun after the close with an <see cref="ObjectDisposedException"/>, and a read that the close catches between its check that<br/>
/// the stream is open and its call to the socket with an <see cref="IOException"/> wrapping the socket's<br/>
/// <see cref="ObjectDisposedException"/>. Telling the server's own close from a failure by the exception's shape missed that<br/>
/// last one, which stopped an endpoint. The close's record of itself misses none.</remarks>
///<remarks>The server reads and writes asynchronously only, so the blocking reads and writes are not supported.</remarks>
sealed class ServerEndOfAConnection : Stream
{
   readonly Stream _connection;
   volatile bool _closedByTheServer;

   ///<summary>The server's end of <paramref name="connection"/>, a connection its listener accepted, which this owns from here on.</summary>
   internal ServerEndOfAConnection(Stream connection) => _connection = connection;

   public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
   {
      try { return await _connection.ReadAsync(buffer, cancellationToken).caf(); }
      catch(Exception interrupted) when(_closedByTheServer) { throw new ConnectionClosedByTheServerException(interrupted); }
   }

   public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
   {
      try { await _connection.WriteAsync(buffer, cancellationToken).caf(); }
      catch(Exception interrupted) when(_closedByTheServer) { throw new ConnectionClosedByTheServerException(interrupted); }
   }

   public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

   public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

   ///<summary>Closes the connection, under any read or write under way on it, once it has recorded that the server closed it:<br/>
   /// a read or a write that the close makes fail reads the record as it fails.</summary>
   protected override void Dispose(bool disposing)
   {
      if(disposing)
      {
         _closedByTheServer = true;
         _connection.Dispose();
      }
      base.Dispose(disposing);
   }

   public override bool CanRead => true;
   public override bool CanWrite => true;
   public override bool CanSeek => false;
   public override void Flush() => _connection.Flush();
   public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
   public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
   public override long Length => throw new NotSupportedException();
   public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
   public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
   public override void SetLength(long value) => throw new NotSupportedException();
}
