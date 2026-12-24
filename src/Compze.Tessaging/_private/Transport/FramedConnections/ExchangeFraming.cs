using System.Buffers;
using System.Buffers.Binary;
using System.Text;
using Compze.Internals.Contracts;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints._private;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging._internal.Transport;

namespace Compze.Tessaging._private.Transport.FramedConnections;

///<summary>Version 7 of the multiplexed protocol the framed-connection transports, named pipes and TCP, speak over their<br/>
/// connections.<br/>
/// The length of a frame includes its direction, kind or outcome,<br/>
/// extension length, extensions and payload. The stream is reusable only after a complete exchange.</summary>
///<remarks>The client's side reads and writes with blocking calls, on its connection's own threads<br/>
/// (<see cref="ClientConnection"/>), and the server's side asynchronously.</remarks>
static partial class ExchangeFraming
{
   ///<summary>The version of the protocol: the byte that ends each side's preface. Two peers of different versions reject<br/>
   /// each other, and each learns the other's version from its preface (<see cref="ReadPeerProtocolVersionAsync"/>).</summary>
   internal const byte Version = 7;
   const byte RequestFrame = 1;
   const byte ResponseFrame = 2;
   const byte CancellationFrame = 3;
   internal const ushort Window = 64;
   static readonly byte[] PrefacePrefix = [(byte)'C', (byte)'P', (byte)'Z', (byte)'E'];
   static readonly byte[] Preface = [..PrefacePrefix, Version];
   static readonly TimeSpan RejectedClientCloseTimeout = TimeSpan.FromSeconds(2);
   static Encoding Utf8 => TransportText.Utf8;

   ///<summary>The client's opening of a connection: its preface and <paramref name="introduction"/>, then the server's<br/>
   /// preface and window. Returns the window: how many exchanges the client may have in flight at once.</summary>
   internal static int NegotiateAsClient(Stream stream, ClientIntroduction introduction)
   {
      stream.Write(Preface);
      stream.Write(introduction.Encoded);
      var endpointProtocolVersion = ReadPeerProtocolVersion(stream);
      if(endpointProtocolVersion != Version) throw new ProtocolVersionMismatchException(localProtocolVersion: Version, endpointProtocolVersion: endpointProtocolVersion);
      Span<byte> maximum = stackalloc byte[sizeof(ushort)];
      stream.ReadExactly(maximum);
      var window = BinaryPrimitives.ReadUInt16LittleEndian(maximum);
      if(window == 0) throw new InvalidDataException("A peer advertised an empty window.");
      return Math.Min(window, Window);
   }

   ///<summary>Reads what a client of this version says after its preface.</summary>
   internal static async Task<ClientIntroduction> ReadClientIntroductionAsync(Stream stream, CancellationToken token)
   {
      var introduction = new byte[ClientIntroduction.EncodedLength];
      await stream.ReadExactlyAsync(introduction, token).caf();
      return ClientIntroduction.Decode(introduction);
   }

   internal static async Task AcceptAsync(Stream stream, CancellationToken token)
   {
      var acceptance = new byte[Preface.Length + sizeof(ushort)];
      Preface.CopyTo(acceptance, 0);
      BinaryPrimitives.WriteUInt16LittleEndian(acceptance.AsSpan(Preface.Length), Window);
      await stream.WriteAsync(acceptance, token).caf();
   }

   ///<summary>Sends the server's preface to a client using an incompatible protocol version. Waits up to<br/>
   /// <see cref="RejectedClientCloseTimeout"/> for the client to disconnect before the caller closes the connection.</summary>
   ///<remarks>The client writes its entire introduction before reading the response. The server reads concurrently<br/>
   /// with the write so neither side blocks on a full pipe. Closing with unread bytes can reset the connection<br/>
   /// and discard the response before the client reads it.</remarks>
   internal static async Task RejectIncompatibleClientAsync(Stream stream, CancellationToken token)
   {
      using var closeTimeout = CancellationTokenSource.CreateLinkedTokenSource(token);
      closeTimeout.CancelAfter(RejectedClientCloseTimeout);
      try
      {
         await Task.WhenAll(stream.WriteAsync(Preface, closeTimeout.Token).AsTask(),
                            DrainUntilDisconnectAsync(stream, closeTimeout.Token)).caf();
      }
      catch(OperationCanceledException) when(!token.IsCancellationRequested) //The timeout for the rejected client to disconnect expired.
      {
      }
   }

   static async Task DrainUntilDisconnectAsync(Stream stream, CancellationToken token)
   {
      var discardBuffer = new byte[256];
      while(await stream.ReadAsync(discardBuffer, token).caf() != 0) {}
   }

   ///<summary>Reads the peer's preface and returns its protocol version.</summary>
   ///<remarks>Every version starts with <c>CPZE</c> and a single version byte. The client sends its preface first.<br/>
   /// The endpoint responds with its own even on a mismatch (<see cref="RejectIncompatibleClientAsync"/>).</remarks>
   internal static async Task<byte> ReadPeerProtocolVersionAsync(Stream stream, CancellationToken token)
   {
      var oneByte = new byte[1];
      foreach(var expected in PrefacePrefix)
      {
         await stream.ReadExactlyAsync(oneByte, token).caf();
         ValidatePrefaceByte(expected, oneByte[0]);
      }
      await stream.ReadExactlyAsync(oneByte, token).caf();
      return oneByte[0];
   }

   ///<summary>The client's side of <see cref="ReadPeerProtocolVersionAsync"/>, with blocking reads.</summary>
   static byte ReadPeerProtocolVersion(Stream stream)
   {
      Span<byte> oneByte = stackalloc byte[1];
      foreach(var expected in PrefacePrefix)
      {
         stream.ReadExactly(oneByte);
         ValidatePrefaceByte(expected, oneByte[0]);
      }
      stream.ReadExactly(oneByte);
      return oneByte[0];
   }

   ///<summary>The preface is read a byte at a time, so that a peer that speaks something else is rejected at its first wrong byte.</summary>
   static void ValidatePrefaceByte(byte expected, byte received)
   {
      if(received != expected) throw new InvalidDataException("The peer does not speak Compze's transport protocol: what it said first is not a preface of it.");
   }

   internal static EncodedFrame EncodeRequest(TransportRequest request)
   {
      try { return EncodeRequestFields(request); }
      catch(Exception cause) when(cause is EncoderFallbackException or OverflowException or IOException)
      {
         throw PeerExchangeFailedException.FromSendPreparationFailure($"Could not encode {request.Kind} {request.TessageId} ({request.PayloadTypeIdString}) as a request frame.", cause);
      }
   }

   static EncodedFrame EncodeRequestFields(TransportRequest request) =>
      EncodeFrame(RequestFrame, (byte)request.Kind, request.Budget, writer =>
      {
         writer.Write((ushort)(request.Budget.HasValue ? sizeof(long) : 0));
         if(request.Budget.HasValue) writer.Write(0L);
         if(request.ExactlyOnceTessages is {} tessages) WriteExactlyOnceTessages(tessages, writer);
         else WritePayload(request, writer);
      });

   ///<summary>Writes the tessages of a <see cref="TransportRequestKind.ExactlyOnceTessages"/> request: their sender, which they share,<br/>
   /// and their count, then for each its id, its type's id and name, its body, its sequence number and its declared predecessor.</summary>
   static void WriteExactlyOnceTessages(IReadOnlyList<TransportRequest.ExactlyOnceTessage> tessages, BinaryWriter writer)
   {
      WriteString(writer, tessages[0].DeliveryStreamPosition.SenderEndpointId.Value.ToString());
      writer.Write(tessages.Count);
      foreach(var tessage in tessages)
      {
         WriteString(writer, tessage.TessageId.ToString());
         WriteString(writer, tessage.TypeIdString);
         WriteString(writer, tessage.TypeName);
         WriteString(writer, tessage.Body);
         writer.Write(tessage.DeliveryStreamPosition.SequenceNumber);
         writer.Write(tessage.DeliveryStreamPosition.PredecessorSequenceNumber);
      }
   }

   static void WritePayload(TransportRequest request, BinaryWriter writer)
   {
      WriteString(writer, request.TessageId.ToString());
      WriteString(writer, request.PayloadTypeIdString);
      WriteString(writer, request.PayloadTypeName);
      WriteString(writer, request.Body);
      if(request.Publisher is {} publisher)
      {
         WriteString(writer, publisher.Endpoint.Value.ToString());
         WriteString(writer, publisher.Id.ToString());
      }
   }

   internal static void WriteCancellation(Stream stream, ulong id) =>
      EncodeFrame(CancellationFrame, 0, budget: null, writer => writer.Write((ushort)0)).Write(stream, id);

   ///<summary>Reads the next frame a client sends: a request, sent by the client instance whose presence is <paramref name="sender"/>,<br/>
   /// or the cancellation of one, which has no request.</summary>
   internal static async Task<(ulong Id, TransportRequest? Request)> ReadRequestOrCancellationAsync(Stream stream, IClientInstancePresence sender, TimeProvider clock, CancellationToken token)
   {
      using var frame = CreateFrameReader(await ReadFrameAsync(stream, token).caf());
      var direction = frame.ReadByte();
      var kind = (TransportRequestKind)frame.ReadByte();
      var id = ReadExchangeId(frame);
      if(direction == CancellationFrame)
      {
         if((byte)kind != 0 || frame.ReadUInt16() != 0) throw new InvalidDataException("Invalid cancellation frame.");
         RequireEndOfFrame(frame);
         return (id, null);
      }
      if(direction != RequestFrame) throw new InvalidDataException("Expected a request or cancellation.");
      if(!Enum.IsDefined(kind)) throw new InvalidDataException($"Unknown transport request kind {kind}.");
      var hasDeadline = TransportRequest.IsTypermedia(kind);
      if(frame.ReadUInt16() != (hasDeadline ? sizeof(long) : 0)) throw new InvalidDataException("Invalid request extensions.");
      RemoteCallBudget? budget = hasDeadline ? RemoteCallBudget.FromRemainingMilliseconds(frame.ReadInt64(), clock) : null;
      if(kind == TransportRequestKind.ExactlyOnceTessages)
      {
         var tessages = ReadExactlyOnceTessages(frame);
         RequireEndOfFrame(frame);
         return (id, new TransportRequest(tessages, sender));
      }
      var (tessageId, typeId, typeName, body, publisher) = ReadPayload(kind, frame);
      RequireEndOfFrame(frame);
      return (id, new TransportRequest(kind, tessageId, typeId, typeName, body, budget, publisher, sender));
   }

   ///<summary>Reads the tessages of a <see cref="TransportRequestKind.ExactlyOnceTessages"/> request, as<br/>
   /// <see cref="WriteExactlyOnceTessages"/> writes them.</summary>
   static IReadOnlyList<TransportRequest.ExactlyOnceTessage> ReadExactlyOnceTessages(BinaryReader frame)
   {
      var sender = new EndpointId(Guid.Parse(ReadString(frame)));
      var count = frame.ReadInt32();
      if(count < 1 || count > frame.BaseStream.Length - frame.BaseStream.Position) throw new InvalidDataException($"Invalid count {count} of exactly-once tessages.");
      var tessages = new List<TransportRequest.ExactlyOnceTessage>(count);
      for(var index = 0; index < count; index++)
      {
         var tessageId = new TessageId(Guid.Parse(ReadString(frame)));
         var typeId = ReadString(frame);
         var typeName = ReadString(frame);
         var body = ReadString(frame);
         var sequenceNumber = frame.ReadInt64();
         var predecessorSequenceNumber = frame.ReadInt64();
         tessages.Add(new TransportRequest.ExactlyOnceTessage(tessageId, typeId, typeName, body, new DeliveryStreamPosition(sender, sequenceNumber, predecessorSequenceNumber)));
      }
      return tessages;
   }

   static (TessageId TessageId, string TypeId, string TypeName, string Body, EndpointInstance? Publisher) ReadPayload(TransportRequestKind kind, BinaryReader frame)
   {
      var tessageId = new TessageId(Guid.Parse(ReadString(frame)));
      var typeId = ReadString(frame);
      var typeName = ReadString(frame);
      var body = ReadString(frame);
      var publisher = kind == TransportRequestKind.BestEffortTevent ? ReadPublisher(frame) : null;
      return (tessageId, typeId, typeName, body, publisher);
   }

   ///<summary>Reads which instance of which endpoint published a best-effort tevent.</summary>
   static EndpointInstance ReadPublisher(BinaryReader frame)
   {
      var endpoint = new EndpointId(Guid.Parse(ReadString(frame)));
      var instance = Guid.Parse(ReadString(frame));
      if(!EndpointInstance.IsInstanceId(instance)) throw new InvalidDataException($"The publisher's instance id {instance} is not a version-7 GUID.");
      return new EndpointInstance(endpoint, instance);
   }

   internal static EncodedFrame EncodeResponse(TransportResponse response) => response.Encode(EncodeResponseFields);

   static EncodedFrame EncodeResponseFields(TransportResponse response) =>
      EncodeFrame(ResponseFrame, (byte)response.Outcome, budget: null, writer =>
      {
         writer.Write((ushort)0);
         if(response.Outcome == TransportOutcome.Success) WriteString(writer, response.Payload);
         else if(response.Outcome is not (TransportOutcome.StoppingBeforeExecution or TransportOutcome.ExpiredBeforeExecution))
         {
            WriteString(writer, response.FailureType);
            WriteString(writer, response.Detail);
            if(response.Outcome == TransportOutcome.HandlerFailed) WriteString(writer, response.FailureMessage._assert().NotNull());
            if(response.Outcome == TransportOutcome.RejectedAwaitingPredecessor) writer.Write(response.LastAdmittedSequenceNumber._assert().NotNull().Value);
         }
      });

   internal static (ulong Id, TransportResponse Response) ReadResponse(Stream stream)
   {
      using var frame = CreateFrameReader(ReadFrame(stream));
      if(frame.ReadByte() != ResponseFrame) throw new InvalidDataException("Expected a response.");
      var outcome = (TransportOutcome)frame.ReadByte();
      var id = ReadExchangeId(frame);
      if(frame.ReadUInt16() != 0) throw new InvalidDataException("Unsupported response extensions.");
      var response = outcome switch
      {
         TransportOutcome.Success => TransportResponse.Success(ReadString(frame)),
         TransportOutcome.StoppingBeforeExecution => TransportResponse.Stopping,
         TransportOutcome.ExpiredBeforeExecution => TransportResponse.Expired,
         TransportOutcome.HandlerFailed => TransportResponse.HandlerFailed(ReadString(frame), ReadString(frame), ReadString(frame)),
         TransportOutcome.RejectedBeforeExecution or TransportOutcome.OutcomeUnknown =>
            TransportResponse.Failure(outcome, ReadString(frame), ReadString(frame)),
         TransportOutcome.RejectedAwaitingPredecessor => TransportResponse.RejectedAwaitingPredecessor(ReadString(frame), ReadString(frame), frame.ReadInt64()),
         _ => throw new InvalidDataException($"Unknown transport outcome {outcome}.")
      };
      RequireEndOfFrame(frame);
      return (id, response);
   }

   ///<summary>Encodes all of a frame but its exchange id and, for a request whose call has a <paramref name="budget"/>,<br/>
   /// the time remaining in it. The <paramref name="payload"/> leaves the eight bytes of the request's extension for that<br/>
   /// time, which is known only when the frame is written.</summary>
   static EncodedFrame EncodeFrame(byte direction, byte code, RemoteCallBudget? budget, Action<BinaryWriter> payload)
   {
      using var frame = new MemoryStream();
      using var writer = new BinaryWriter(frame, Utf8, leaveOpen: true);
      writer.Write(0);
      writer.Write(direction);
      writer.Write(code);
      writer.Write(0UL);
      payload(writer);
      var length = checked((int)frame.Length);
      BinaryPrimitives.WriteInt32LittleEndian(frame.GetBuffer(), length - sizeof(int));
      return new EncodedFrame(frame.GetBuffer().AsMemory(0, length), budget);
   }

   ///<summary>All fallible encoding is complete before the writer claims an id. The writer fills only fixed-width fields:<br/>
   /// that id and the time left in the call's budget.</summary>
   ///<remarks>A frame can wait for its turn to be written, so the time remaining is read as the frame is written: the<br/>
   /// receiver counts it from when the frame arrives.</remarks>
   internal sealed class EncodedFrame(Memory<byte> bytes, RemoteCallBudget? budget)
   {
      const int IdOffset = sizeof(int) + 2;
      const int MillisecondsRemainingOffset = IdOffset + sizeof(ulong) + sizeof(ushort);
      readonly Memory<byte> _bytes = bytes;
      readonly RemoteCallBudget? _budget = budget;
      internal Task WriteAsync(Stream stream, ulong id, CancellationToken token) => stream.WriteAsync(PrepareFrameBytes(id), token).AsTask();

      internal void Write(Stream stream, ulong id) => stream.Write(PrepareFrameBytes(id).Span);

      Memory<byte> PrepareFrameBytes(ulong id)
      {
         BinaryPrimitives.WriteUInt64LittleEndian(_bytes.Span[IdOffset..], id);
         if(_budget is {} budget) BinaryPrimitives.WriteInt64LittleEndian(_bytes.Span[MillisecondsRemainingOffset..], budget.MillisecondsRemaining);
         return _bytes;
      }
   }

   static BinaryReader CreateFrameReader(ArraySegment<byte> bytes) =>
      new(new MemoryStream(bytes.Array!, bytes.Offset, bytes.Count, writable: false), Utf8);

   static async Task<ArraySegment<byte>> ReadFrameAsync(Stream stream, CancellationToken token)
   {
      var prefix = new byte[sizeof(int)];
      await stream.ReadExactlyAsync(prefix, token).caf();
      var length = ReadFrameLength(prefix);

      //Grow only as bytes arrive. A truncated prefix claiming a very large payload must not allocate its declared size.
      using var frame = new MemoryStream(Math.Min(length, 8192));
      var buffer = ArrayPool<byte>.Shared.Rent(Math.Min(length, 8192));
      try
      {
         while(frame.Length < length)
         {
            var count = await stream.ReadAsync(buffer.AsMemory(0, Math.Min(length - (int)frame.Length, buffer.Length)), token).caf();
            if(count == 0) throw new EndOfStreamException();
            await frame.WriteAsync(buffer.AsMemory(0, count), token).caf();
         }
      }
      finally { ArrayPool<byte>.Shared.Return(buffer); }
      return new ArraySegment<byte>(frame.GetBuffer(), 0, length);
   }

   static ArraySegment<byte> ReadFrame(Stream stream)
   {
      Span<byte> prefix = stackalloc byte[sizeof(int)];
      stream.ReadExactly(prefix);
      var length = ReadFrameLength(prefix);

      //Grow only as bytes arrive. A truncated prefix claiming a very large payload must not allocate its declared size.
      using var frame = new MemoryStream(Math.Min(length, 8192));
      var buffer = ArrayPool<byte>.Shared.Rent(Math.Min(length, 8192));
      try
      {
         while(frame.Length < length)
         {
            var count = stream.Read(buffer.AsSpan(0, Math.Min(length - (int)frame.Length, buffer.Length)));
            if(count == 0) throw new EndOfStreamException();
            frame.Write(buffer.AsSpan(0, count));
         }
      }
      finally { ArrayPool<byte>.Shared.Return(buffer); }
      return new ArraySegment<byte>(frame.GetBuffer(), 0, length);
   }

   static int ReadFrameLength(ReadOnlySpan<byte> prefix)
   {
      var length = BinaryPrimitives.ReadInt32LittleEndian(prefix);
      return length >= 12 ? length : throw new InvalidDataException($"Invalid frame length {length}.");
   }

   static void WriteString(BinaryWriter writer, string value)
   {
      var bytes = Utf8.GetBytes(value);
      writer.Write(bytes.Length);
      writer.Write(bytes);
   }

   static string ReadString(BinaryReader reader)
   {
      var length = reader.ReadInt32();
      if(length < 0 || length > reader.BaseStream.Length - reader.BaseStream.Position) throw new InvalidDataException("Invalid string length in frame.");
      return Utf8.GetString(reader.ReadBytes(length));
   }

   static ulong ReadExchangeId(BinaryReader frame)
   {
      var id = frame.ReadUInt64();
      return id != 0 ? id : throw new InvalidDataException("Exchange id zero is reserved.");
   }

   static void RequireEndOfFrame(BinaryReader reader)
   {
      if(reader.BaseStream.Position != reader.BaseStream.Length) throw new InvalidDataException("Trailing data in frame.");
   }
}
