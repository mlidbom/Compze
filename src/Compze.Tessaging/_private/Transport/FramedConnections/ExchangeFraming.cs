using System.Buffers;
using System.Buffers.Binary;
using System.Text;
using Compze.Contracts;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints._private;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging._internal.Transport;

namespace Compze.Tessaging._private.Transport.FramedConnections;

///<summary>Version 6 of the multiplexed protocol the framed-connection transports, named pipes and TCP, speak over their<br/>
/// connections.<br/>
/// The length of a frame includes its direction, kind or outcome,<br/>
/// extension length, extensions and payload. The stream is reusable only after a complete exchange.</summary>
///<remarks>The client's side reads and writes with blocking calls, on its connection's own threads<br/>
/// (<see cref="ClientConnection"/>), and the server's side asynchronously.</remarks>
static partial class ExchangeFraming
{
   ///<summary>The version of the protocol: the byte that ends each side's preface. Two peers of different versions refuse<br/>
   /// each other, and each learns the other's version from its preface (<see cref="ReadPeersVersionAsync"/>).</summary>
   internal const byte Version = 6;
   const byte RequestFrame = 1;
   const byte ResponseFrame = 2;
   const byte CancellationFrame = 3;
   internal const ushort Window = 64;
   static readonly byte[] WhatThePrefaceOfEveryVersionBeginsWith = [(byte)'C', (byte)'P', (byte)'Z', (byte)'E'];
   static readonly byte[] Preface = [..WhatThePrefaceOfEveryVersionBeginsWith, Version];
   static readonly TimeSpan PatienceForARefusedClientToCloseItsConnection = TimeSpan.FromSeconds(2);
   static Encoding Utf8 => TransportText.Utf8;

   ///<summary>The client's opening of a connection: its preface and <paramref name="introduction"/>, then the server's<br/>
   /// preface and window. Returns the window: how many exchanges the client may have in flight at once.</summary>
   internal static int NegotiateAsClient(Stream stream, ClientIntroduction introduction)
   {
      stream.Write(Preface);
      stream.Write(introduction.Encoded);
      var endpointsVersion = ReadPeersVersion(stream);
      if(endpointsVersion != Version) throw new EndpointSpeaksAnotherProtocolVersionException(thisProcessSpeaks: Version, theEndpointSpeaks: endpointsVersion);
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

   ///<summary>Tells a client that speaks another version of the protocol which version this endpoint speaks, by the preface<br/>
   /// it would have accepted a client of its own version with, and reads what the client still says until the client<br/>
   /// closes the connection, for <see cref="PatienceForARefusedClientToCloseItsConnection"/> at most. The caller closes the<br/>
   /// connection after it.</summary>
   ///<remarks>It reads while it writes, since a client says all its first words before it reads the answer, and this<br/>
   /// endpoint does not know how many they are in the client's version. Over a pipe a client's words reach the endpoint<br/>
   /// only as the endpoint reads them, so an endpoint that answered before it read on would wait for a client that waits<br/>
   /// for it.</remarks>
   ///<remarks>It reads until the client closes the connection, since an endpoint that closed it first would close it with<br/>
   /// words of the client's unread. A connection closed so is reset rather than ended, which can discard what the client<br/>
   /// has not read of the answer yet.</remarks>
   internal static async Task RefuseClientOfAnotherVersionAsync(Stream stream, CancellationToken token)
   {
      using var patience = CancellationTokenSource.CreateLinkedTokenSource(token);
      patience.CancelAfter(PatienceForARefusedClientToCloseItsConnection);
      try
      {
         await Task.WhenAll(stream.WriteAsync(Preface, patience.Token).AsTask(),
                            ReadUntilThePeerClosesTheConnectionAsync(stream, patience.Token)).caf();
      }
      catch(OperationCanceledException) when(!token.IsCancellationRequested) //The patience ran out, which is this method's own time limit and not a failure: the client is given no longer to read the answer and close the connection.
      {
      }
   }

   static async Task ReadUntilThePeerClosesTheConnectionAsync(Stream stream, CancellationToken token)
   {
      var whatThePeerStillSays = new byte[256];
      while(await stream.ReadAsync(whatThePeerStillSays, token).caf() != 0) {}
   }

   ///<summary>Reads the peer's preface, the first thing either side of a connection says, and answers the version of the<br/>
   /// protocol that it names.</summary>
   ///<remarks>What every version of the protocol has to keep, so that peers of different versions can tell each other<br/>
   /// which they speak: a preface is <c>CPZE</c> and then one byte, the version. A client says its preface first. An<br/>
   /// endpoint answers with its own, also to a client whose version it does not speak, before that client's connection is<br/>
   /// closed (<see cref="RefuseClientOfAnotherVersionAsync"/>).</remarks>
   internal static async Task<byte> ReadPeersVersionAsync(Stream stream, CancellationToken token)
   {
      var oneByte = new byte[1];
      foreach(var expected in WhatThePrefaceOfEveryVersionBeginsWith)
      {
         await stream.ReadExactlyAsync(oneByte, token).caf();
         RequireWhatEveryPrefaceBeginsWith(expected, oneByte[0]);
      }
      await stream.ReadExactlyAsync(oneByte, token).caf();
      return oneByte[0];
   }

   ///<summary>The client's side of <see cref="ReadPeersVersionAsync"/>, with blocking reads.</summary>
   static byte ReadPeersVersion(Stream stream)
   {
      Span<byte> oneByte = stackalloc byte[1];
      foreach(var expected in WhatThePrefaceOfEveryVersionBeginsWith)
      {
         stream.ReadExactly(oneByte);
         RequireWhatEveryPrefaceBeginsWith(expected, oneByte[0]);
      }
      stream.ReadExactly(oneByte);
      return oneByte[0];
   }

   ///<summary>The preface is read a byte at a time, so that a peer that speaks something else is refused at its first wrong byte.</summary>
   static void RequireWhatEveryPrefaceBeginsWith(byte expected, byte received)
   {
      if(received != expected) throw new InvalidDataException("The peer does not speak Compze's transport protocol: what it said first is not a preface of it.");
   }

   internal static EncodedFrame EncodeRequest(TransportRequest request)
   {
      try { return EncodeRequestFields(request); }
      catch(Exception cause) when(cause is EncoderFallbackException or OverflowException or IOException)
      {
         throw PeerExchangeFailedException.BeforeSending($"Could not encode {request.Kind} {request.TessageId} ({request.PayloadTypeIdString}) as a request frame.", cause);
      }
   }

   static EncodedFrame EncodeRequestFields(TransportRequest request) =>
      EncodeFrame(RequestFrame, (byte)request.Kind, request.Deadline, writer =>
      {
         writer.Write((ushort)(request.Deadline.HasValue ? sizeof(long) : 0));
         if(request.Deadline.HasValue) writer.Write(0L);
         if(request.ExactlyOnceTessages is {} tessages) WriteTheExactlyOnceTessages(tessages, writer);
         else WriteThePayloadOf(request, writer);
      });

   ///<summary>Writes the tessages of a <see cref="TransportRequestKind.ExactlyOnceTessages"/> request: their sender, which they share,<br/>
   /// and their count, then for each its id, its type's id and name, its body, its sequence number and its declared predecessor.</summary>
   static void WriteTheExactlyOnceTessages(IReadOnlyList<TransportRequest.ExactlyOnceTessage> tessages, BinaryWriter writer)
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

   static void WriteThePayloadOf(TransportRequest request, BinaryWriter writer)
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
      EncodeFrame(CancellationFrame, 0, deadline: null, writer => writer.Write((ushort)0)).Write(stream, id);

   ///<summary>Reads the next frame a client sends: a request, sent by the client instance whose presence is <paramref name="sender"/>,<br/>
   /// or the cancellation of one, which has no request.</summary>
   internal static async Task<(ulong Id, TransportRequest? Request)> ReadRequestOrCancellationAsync(Stream stream, IClientInstancePresence sender, CancellationToken token)
   {
      using var frame = ReaderFor(await ReadFrameAsync(stream, token).caf());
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
      RemoteCallDeadline? deadline = hasDeadline ? RemoteCallDeadline.OfACallArrivingWith(millisecondsRemaining: frame.ReadInt64()) : null;
      if(kind == TransportRequestKind.ExactlyOnceTessages)
      {
         var tessages = ReadTheExactlyOnceTessages(frame);
         RequireEndOfFrame(frame);
         return (id, new TransportRequest(tessages, sender));
      }
      var (tessageId, typeId, typeName, body, publisher) = ReadThePayloadOf(kind, frame);
      RequireEndOfFrame(frame);
      return (id, new TransportRequest(kind, tessageId, typeId, typeName, body, deadline, publisher, sender));
   }

   ///<summary>Reads the tessages of a <see cref="TransportRequestKind.ExactlyOnceTessages"/> request, as<br/>
   /// <see cref="WriteTheExactlyOnceTessages"/> writes them.</summary>
   static IReadOnlyList<TransportRequest.ExactlyOnceTessage> ReadTheExactlyOnceTessages(BinaryReader frame)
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

   static (TessageId TessageId, string TypeId, string TypeName, string Body, EndpointInstance? Publisher) ReadThePayloadOf(TransportRequestKind kind, BinaryReader frame)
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
      if(!EndpointInstance.IsAnInstanceId(instance)) throw new InvalidDataException($"The publisher's instance id {instance} is not a version-7 GUID.");
      return new EndpointInstance(endpoint, instance);
   }

   internal static EncodedFrame EncodeResponse(TransportResponse response) => response.Encode(EncodeResponseFields);

   static EncodedFrame EncodeResponseFields(TransportResponse response) =>
      EncodeFrame(ResponseFrame, (byte)response.Outcome, deadline: null, writer =>
      {
         writer.Write((ushort)0);
         if(response.Outcome == TransportOutcome.Success) WriteString(writer, response.Payload);
         else if(response.Outcome is not (TransportOutcome.StoppingBeforeExecution or TransportOutcome.ExpiredBeforeExecution))
         {
            WriteString(writer, response.FailureType);
            WriteString(writer, response.Detail);
            if(response.Outcome == TransportOutcome.RefusedAwaitingItsPredecessor) writer.Write(response.LastAdmittedSequenceNumber._assert().NotNull().Value);
         }
      });

   internal static (ulong Id, TransportResponse Response) ReadResponse(Stream stream)
   {
      using var frame = ReaderFor(ReadFrame(stream));
      if(frame.ReadByte() != ResponseFrame) throw new InvalidDataException("Expected a response.");
      var outcome = (TransportOutcome)frame.ReadByte();
      var id = ReadExchangeId(frame);
      if(frame.ReadUInt16() != 0) throw new InvalidDataException("Unsupported response extensions.");
      var response = outcome switch
      {
         TransportOutcome.Success => TransportResponse.Success(ReadString(frame)),
         TransportOutcome.StoppingBeforeExecution => TransportResponse.Stopping,
         TransportOutcome.ExpiredBeforeExecution => TransportResponse.Expired,
         TransportOutcome.HandlerFailed or TransportOutcome.RefusedBeforeExecution or TransportOutcome.OutcomeUnknown =>
            TransportResponse.Failure(outcome, ReadString(frame), ReadString(frame)),
         TransportOutcome.RefusedAwaitingItsPredecessor => TransportResponse.RefusedAwaitingItsPredecessor(ReadString(frame), ReadString(frame), frame.ReadInt64()),
         _ => throw new InvalidDataException($"Unknown transport outcome {outcome}.")
      };
      RequireEndOfFrame(frame);
      return (id, response);
   }

   ///<summary>Encodes all of a frame but its exchange id and, for a request whose call has a <paramref name="deadline"/>,<br/>
   /// the time remaining until it: <paramref name="payload"/> leaves the eight bytes of the request's extension for that<br/>
   /// time, which is known only when the frame is written.</summary>
   static EncodedFrame EncodeFrame(byte direction, byte code, RemoteCallDeadline? deadline, Action<BinaryWriter> payload)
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
      return new EncodedFrame(frame.GetBuffer().AsMemory(0, length), deadline);
   }

   ///<summary>All fallible encoding is complete before the writer claims an id. The writer fills only fixed-width fields:<br/>
   /// that id, and how long remains until the deadline of the call a request carries.</summary>
   ///<remarks>A frame can wait for its turn to be written, so the time remaining is read as the frame is written: the<br/>
   /// receiver counts it from when the frame arrives.</remarks>
   internal sealed class EncodedFrame(Memory<byte> bytes, RemoteCallDeadline? deadline)
   {
      const int IdOffset = sizeof(int) + 2;
      const int MillisecondsRemainingOffset = IdOffset + sizeof(ulong) + sizeof(ushort);
      readonly Memory<byte> _bytes = bytes;
      readonly RemoteCallDeadline? _deadline = deadline;
      internal Task WriteAsync(Stream stream, ulong id, CancellationToken token) => stream.WriteAsync(BytesFor(id), token).AsTask();

      internal void Write(Stream stream, ulong id) => stream.Write(BytesFor(id).Span);

      Memory<byte> BytesFor(ulong id)
      {
         BinaryPrimitives.WriteUInt64LittleEndian(_bytes.Span[IdOffset..], id);
         if(_deadline is {} deadline) BinaryPrimitives.WriteInt64LittleEndian(_bytes.Span[MillisecondsRemainingOffset..], deadline.MillisecondsRemaining);
         return _bytes;
      }
   }

   static BinaryReader ReaderFor(ArraySegment<byte> bytes) =>
      new(new MemoryStream(bytes.Array!, bytes.Offset, bytes.Count, writable: false), Utf8);

   static async Task<ArraySegment<byte>> ReadFrameAsync(Stream stream, CancellationToken token)
   {
      var prefix = new byte[sizeof(int)];
      await stream.ReadExactlyAsync(prefix, token).caf();
      var length = FrameLengthFrom(prefix);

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
      var length = FrameLengthFrom(prefix);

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

   static int FrameLengthFrom(ReadOnlySpan<byte> prefix)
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
