using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;

namespace Compze.DbPool.ServiceClient._internal.Protocol;

///<summary>The DbPool service's protocol on one TCP connection, which carries one request of a pool and the service's answer to it: each a<br/>
/// message of JSON, after its length in bytes, in 4 bytes, big-endian. Both ends read and write their messages through it: the pools'<br/>
/// client, and the service.</summary>
///<remarks>Each request names the <see cref="ProtocolVersion"/> of its client. The service refuses a request of another version, saying<br/>
/// which version it speaks, so that a client and a service that can't work together tell why.</remarks>
sealed class DbPoolServiceWire
{
   ///<summary>The version of the protocol that this client and this service speak: a change to a message that the other end could not read<br/>
   /// raises it.</summary>
   internal const int ProtocolVersion = 1;

   ///<summary>How long a client waits for the service's answer to a request, and for a read or a write of the connection: 45 seconds. The<br/>
   /// service answers within less, as the longest its configuration may make a pool wait is 10 seconds shorter.</summary>
   internal static readonly TimeSpan PatienceForAnAnswer = TimeSpan.FromSeconds(45);

   ///<summary>The longest message either end reads: a request carries the statements of a schema, which stay far below it. A message said to<br/>
   /// be longer is no DbPool message, such as the first bytes of another protocol.</summary>
   const int LongestMessage = 16 * 1024 * 1024;

   const int LengthOfTheLength = sizeof(int);

   ///<summary>The engines by name, a missing constructor parameter refused, as is a null where the messages have none.</summary>
   static readonly JsonSerializerOptions HowMessagesAreWritten = new()
   {
      Converters = { new JsonStringEnumConverter() },
      AllowOutOfOrderMetadataProperties = true,
      RespectRequiredConstructorParameters = true,
      RespectNullableAnnotations = true
   };

   readonly Stream _connection;

   internal DbPoolServiceWire(Stream connection) => _connection = connection;

   internal void Write(DbPoolServiceRequest request) => WriteMessage(JsonSerializer.SerializeToUtf8Bytes(request, HowMessagesAreWritten));

   internal async Task WriteAsync(DbPoolServiceRequest request, CancellationToken cancellationToken) =>
      await WriteMessageAsync(JsonSerializer.SerializeToUtf8Bytes(request, HowMessagesAreWritten), cancellationToken).caf();

   internal async Task WriteAsync(AnswerOfTheDbPoolService answer, CancellationToken cancellationToken) =>
      await WriteMessageAsync(JsonSerializer.SerializeToUtf8Bytes(answer, answer.GetType(), HowMessagesAreWritten), cancellationToken).caf();

   ///<summary>Reads the service's answer: throws <see cref="UnreadableDbPoolServiceMessageException"/> when what comes is no answer of the<br/>
   /// kind <typeparamref name="TAnswer"/>, and <see cref="EndOfStreamException"/> when the connection ends before the whole answer came.</summary>
   internal TAnswer ReadAnswer<TAnswer>() where TAnswer : AnswerOfTheDbPoolService => Read<TAnswer>(ReadMessage());

   ///<summary><see cref="ReadAnswer{TAnswer}"/>, for a caller that awaits it.</summary>
   internal async Task<TAnswer> ReadAnswerAsync<TAnswer>(CancellationToken cancellationToken) where TAnswer : AnswerOfTheDbPoolService =>
      Read<TAnswer>(await ReadMessageAsync(cancellationToken).caf());

   ///<summary>Reads a pool's request: throws <see cref="UnreadableDbPoolServiceMessageException"/> when what comes is no request of this<br/>
   /// <see cref="ProtocolVersion"/>, and <see cref="EndOfStreamException"/> when the connection ends before the whole request came.</summary>
   internal async Task<DbPoolServiceRequest> ReadRequestAsync(CancellationToken cancellationToken)
   {
      var message = await ReadMessageAsync(cancellationToken).caf();
      if(VersionOfTheRequestIn(message) is var version && version != ProtocolVersion)
         throw new UnreadableDbPoolServiceMessageException($"The request is of version {version} of the DbPool service's protocol, and the service speaks version {ProtocolVersion}: a pool's client and its service must be of the same version.");
      return Read<DbPoolServiceRequest>(message);
   }

   void WriteMessage(byte[] message) => _connection.Write(WithItsLength(message));

   async Task WriteMessageAsync(byte[] message, CancellationToken cancellationToken) => await _connection.WriteAsync(WithItsLength(message), cancellationToken).caf();

   ///<summary>The message after its length: what is written in one write, so that it goes in one send.</summary>
   static byte[] WithItsLength(byte[] message)
   {
      var written = new byte[LengthOfTheLength + message.Length];
      BinaryPrimitives.WriteInt32BigEndian(written, message.Length);
      message.CopyTo(written, LengthOfTheLength);
      return written;
   }

   byte[] ReadMessage()
   {
      Span<byte> length = stackalloc byte[LengthOfTheLength];
      _connection.ReadExactly(length);
      var message = new byte[LengthOfTheMessage(length)];
      _connection.ReadExactly(message);
      return message;
   }

   async Task<byte[]> ReadMessageAsync(CancellationToken cancellationToken)
   {
      var length = new byte[LengthOfTheLength];
      await _connection.ReadExactlyAsync(length, cancellationToken).caf();
      var message = new byte[LengthOfTheMessage(length)];
      await _connection.ReadExactlyAsync(message, cancellationToken).caf();
      return message;
   }

   static int LengthOfTheMessage(ReadOnlySpan<byte> length)
   {
      var bytes = BinaryPrimitives.ReadInt32BigEndian(length);
      return bytes is > 0 and <= LongestMessage
                ? bytes
                : throw new UnreadableDbPoolServiceMessageException($"A message of the DbPool service's protocol is from 1 to {LongestMessage} bytes long, not {bytes}: what came over the connection is no such message.");
   }

   ///<summary>The version of the protocol the request in <paramref name="message"/> names: read before the request itself, which may be one this<br/>
   /// version doesn't know.</summary>
   static int VersionOfTheRequestIn(byte[] message)
   {
      try
      {
         using var document = JsonDocument.Parse(message);
         return document.RootElement is { ValueKind: JsonValueKind.Object } request
                && request.TryGetProperty(nameof(DbPoolServiceRequest.ProtocolVersion), out var version)
                && version.TryGetInt32(out var number)
                   ? number
                   : throw new UnreadableDbPoolServiceMessageException($"The message names no {nameof(DbPoolServiceRequest.ProtocolVersion)}: it is no request of a DbPool's client.");
      }
      catch(JsonException notJson)
      {
         throw new UnreadableDbPoolServiceMessageException($"The message is no JSON: it is no request of a DbPool's client. {notJson.Message}", notJson);
      }
   }

   static TMessage Read<TMessage>(byte[] message) where TMessage : class
   {
      try
      {
         return JsonSerializer.Deserialize<TMessage>(message, HowMessagesAreWritten)
             ?? throw new UnreadableDbPoolServiceMessageException($"The message is null, where a {typeof(TMessage).Name} was expected.");
      }
      //A message the other end wrote for another version, or no message of the protocol: JsonException for what isn't JSON or doesn't fit
      //the message, NotSupportedException for a request that names no operation, which leaves the abstract request to create.
      catch(Exception unreadable) when(unreadable is JsonException or NotSupportedException)
      {
         throw new UnreadableDbPoolServiceMessageException($"The message is no {typeof(TMessage).Name} of version {ProtocolVersion} of the DbPool service's protocol: {unreadable.Message}", unreadable);
      }
   }
}
