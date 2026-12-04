using System.Buffers.Binary;
using System.Text;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tests.Infrastructure.Matrix;

namespace Compze.Tessaging.Specifications.FramedConnections;

///<summary>The wire that the framed-connection transports, named pipes and TCP, speak over their connections, as a<br/>
/// specification that plays one side of a connection by hand writes and reads it: byte by byte, with nothing of the<br/>
/// transport's own code.</summary>
static class FramedConnectionWire
{
   ///<summary>A request, as a frame's kind.</summary>
   internal const byte RequestFrame = 1;

   ///<summary>A typermedia tuery, as a request frame's code.</summary>
   internal const byte TypermediaTuery = 3;

   ///<summary>The handler ran and answered, as a response frame's code.</summary>
   internal const byte Success = 1;

   ///<summary>How many outstanding requests an endpoint accepts on a connection.</summary>
   internal const ushort Window = 64;

   ///<summary>How many bytes a client's introduction is: its 16-byte instance id, then its connection number.</summary>
   internal const int IntroductionLength = 16 + sizeof(ulong);

   ///<summary>What either side of a connection says first: <c>CPZE</c> and the version of the wire, which is 4.</summary>
   internal static byte[] Preface => PrefaceOfVersion(4);

   ///<summary>The preface of a peer that speaks <paramref name="version"/> of the wire: every version has <c>CPZE</c> and<br/>
   /// its number for one.</summary>
   internal static byte[] PrefaceOfVersion(byte version) => [(byte)'C', (byte)'P', (byte)'Z', (byte)'E', version];

   ///<summary>Whether the current test's transport speaks this wire over a connection of its own: named pipes and TCP do.</summary>
   internal static bool IsSpokenByTheCurrentTestsTransport =>
      TestEnv.Transport is Compze.Tests.Infrastructure.Matrix.Transport.NamedPipes or Compze.Tests.Infrastructure.Matrix.Transport.Tcp;

   ///<summary>Whether the current test's transport speaks this wire over a named pipe, and not over a TCP socket.</summary>
   internal static bool IsSpokenOverANamedPipeInTheCurrentTest => TestEnv.Transport == Compze.Tests.Infrastructure.Matrix.Transport.NamedPipes;

   ///<summary>What a client says of itself after its preface: which client instance it is, and which of that instance's<br/>
   /// connections this one is.</summary>
   internal static byte[] Introduction(Guid clientInstance, ulong connectionNumber)
   {
      var introduction = new byte[IntroductionLength];
      clientInstance.TryWriteBytes(introduction, bigEndian: true, out _);
      BinaryPrimitives.WriteUInt64LittleEndian(introduction.AsSpan(16), connectionNumber);
      return introduction;
   }

   ///<summary>A whole frame: its length, <paramref name="kind"/>, <paramref name="code"/>, <paramref name="exchangeId"/>,<br/>
   /// and what <paramref name="extensionsAndPayload"/> writes.</summary>
   internal static byte[] Frame(byte kind, byte code, ulong exchangeId, Action<BinaryWriter> extensionsAndPayload)
   {
      using var frame = new MemoryStream();
      using var writer = new BinaryWriter(frame, Encoding.UTF8, leaveOpen: true);
      writer.Write(0);
      writer.Write(kind);
      writer.Write(code);
      writer.Write(exchangeId);
      extensionsAndPayload(writer);
      var bytes = frame.ToArray();
      BinaryPrimitives.WriteInt32LittleEndian(bytes, bytes.Length - sizeof(int));
      return bytes;
   }

   ///<summary>The request frame of a typermedia tuery whose caller says that <paramref name="millisecondsRemaining"/><br/>
   /// remain until its deadline: two minutes, unless the specification says otherwise.</summary>
   internal static byte[] TueryFrame(ulong exchangeId, string typeId, string typeName, string serializedTuery, long millisecondsRemaining = 120_000) =>
      Frame(RequestFrame, TypermediaTuery, exchangeId, writer =>
      {
         writer.Write((ushort)sizeof(long));
         writer.Write(millisecondsRemaining);
         WriteString(writer, Guid.NewGuid().ToString());
         WriteString(writer, typeId);
         WriteString(writer, typeName);
         WriteString(writer, serializedTuery);
      });

   internal static async Task WriteFrameAsync(Stream stream, byte kind, byte code, ulong exchangeId, Action<BinaryWriter> extensionsAndPayload, CancellationToken token) =>
      await stream.WriteAsync(Frame(kind, code, exchangeId, extensionsAndPayload), token);

   internal static void WriteString(BinaryWriter writer, string value)
   {
      var bytes = Encoding.UTF8.GetBytes(value);
      writer.Write(bytes.Length);
      writer.Write(bytes);
   }

   ///<summary>Reads a response frame, and answers the id of the exchange it ends and the outcome it reports.</summary>
   internal static async Task<(ulong Id, byte Outcome)> ReadOutcomeAsync(Stream stream, CancellationToken token)
   {
      var frame = await ReadFrameAsync(stream, token);
      frame[0].Must().Be((byte)2);
      return (BinaryPrimitives.ReadUInt64LittleEndian(frame.AsSpan(2)), frame[1]);
   }

   ///<summary>Reads a request frame, and answers the id of the exchange it begins.</summary>
   internal static async Task<ulong> ReadRequestIdAsync(Stream stream, CancellationToken token)
   {
      var frame = await ReadFrameAsync(stream, token);
      frame[0].Must().Be(RequestFrame);
      return BinaryPrimitives.ReadUInt64LittleEndian(frame.AsSpan(2));
   }

   static async Task<byte[]> ReadFrameAsync(Stream stream, CancellationToken token)
   {
      var length = new byte[sizeof(int)];
      await stream.ReadExactlyAsync(length, token);
      var frame = new byte[BinaryPrimitives.ReadInt32LittleEndian(length)];
      await stream.ReadExactlyAsync(frame, token);
      return frame;
   }
}
