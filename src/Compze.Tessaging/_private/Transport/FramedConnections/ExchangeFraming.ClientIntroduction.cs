using System.Buffers.Binary;
using Compze.Internals.Contracts;

namespace Compze.Tessaging._private.Transport.FramedConnections;

static partial class ExchangeFraming
{
   ///<summary>What a client says of itself right after its preface: which client instance it is, and which of that<br/>
   /// instance's connections this one is.</summary>
   internal sealed class ClientIntroduction
   {
      const int ClientInstanceIdLength = 16;

      ///<summary>How many bytes an introduction is on the wire: the client instance id, in RFC 4122 byte order, then the<br/>
      /// connection number, little-endian.</summary>
      internal const int EncodedLength = ClientInstanceIdLength + sizeof(ulong);

      ///<summary>Identifies one transport client for as long as it lives, across all the connections it opens.</summary>
      internal Guid ClientInstanceId { get; }

      ///<summary>Never zero, and higher for each connection the client instance opens.</summary>
      ///<remarks>Only the client knows which of two of its connections is the newer: it can give one up while opening it<br/>
      /// and open another, and the first one's introduction can reach the server last. The server distinguishes a replacement<br/>
      /// from a straggler by this number, never by the order they arrive in.</remarks>
      internal ulong ConnectionNumber { get; }

      internal ClientIntroduction(Guid clientInstanceId, ulong connectionNumber)
      {
         Argument.Assert(connectionNumber != 0);
         ClientInstanceId = clientInstanceId;
         ConnectionNumber = connectionNumber;
      }

      internal byte[] Encoded
      {
         get
         {
            var encoded = new byte[EncodedLength];
            ClientInstanceId.TryWriteBytes(encoded, bigEndian: true, out _);
            BinaryPrimitives.WriteUInt64LittleEndian(encoded.AsSpan(ClientInstanceIdLength), ConnectionNumber);
            return encoded;
         }
      }

      internal static ClientIntroduction Decode(ReadOnlySpan<byte> encoded)
      {
         var connectionNumber = BinaryPrimitives.ReadUInt64LittleEndian(encoded[ClientInstanceIdLength..]);
         if(connectionNumber == 0) throw new InvalidDataException("Connection number zero is reserved.");
         return new ClientIntroduction(new Guid(encoded[..ClientInstanceIdLength], bigEndian: true), connectionNumber);
      }
   }
}
