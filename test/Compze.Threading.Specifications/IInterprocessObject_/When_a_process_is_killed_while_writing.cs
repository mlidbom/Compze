using Compze.Threading.Specifications.IInterprocessObject_.TestInfrastructure;
using System.IO.Pipes;
using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading.Interprocess.ResourceAccess;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Threading.Specifications.IInterprocessObject_;

public class When_a_process_is_killed_while_writing
{
   const string DirectoryVariable = "COMPZE_INTERRUPTED_WRITE_DIRECTORY";
   const int PayloadSize = 32 * 1024 * 1024;
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

   [XF] public async Task every_surviving_reader_sees_a_complete_committed_value()
   {
      var directory = Directory.CreateTempSubdirectory();
      try
      {
         using var survivor = Open(directory);
         survivor.Update(it => it.Generation = 1);
         await using var ready = new NamedPipeServerStream(directory.Name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
         await using var writer = ExplicitTestInAChildProcess.Start(typeof(When_a_process_is_killed_while_writing), nameof(write_the_replacement),
                                                                   new Dictionary<string, string> { [DirectoryVariable] = directory.FullName });
         using var patience = new CancellationTokenSource(Patience);
         await ready.WaitForConnectionAsync(patience.Token);
         await ready.ReadExactlyAsync(new byte[1], patience.Token);
         await ready.WriteAsync(new byte[1], patience.Token); // The writer has serialized generation 2, and writes its 32 MB once it reads this.
         await writer.KillAsync();

         var committedGeneration = survivor.Read(it => it.Generation);
         committedGeneration.Must().Satisfy(it => it == 1 || it == 2);
         using var reopened = Open(directory);
         reopened.Read(it => it.Generation).Must().Be(committedGeneration);
      }
      finally { await DirectoryUsedByAChildProcess.DeleteAsync(directory, Patience); }
   }

   [XF(Explicit = true)] public void write_the_replacement()
   {
      var directory = new DirectoryInfo(Environment.GetEnvironmentVariable(DirectoryVariable)!);
      using var ready = new NamedPipeClientStream(".", directory.Name, PipeDirection.InOut);
      ready.Connect((int)Patience.TotalMilliseconds);
      using var shared = Open(directory, ready);
      shared.Update(it => it.Generation = 2);
      ready.ReadByte(); // Keeps the writer alive until the parent kills it, also when it finished writing first.
   }

   static IInterprocessObject<Value> Open(DirectoryInfo directory, Stream? ready = null) =>
      InterprocessObjectIn.Open(directory.Name, new Serializer(ready), () => new Value(), PayloadSize, directory);

   sealed class Value
   {
      internal byte Generation { get; set; }
   }

   sealed class Serializer(Stream? ready) : IInterprocessObjectSerializer<Value>
   {
      readonly Stream? _ready = ready;
      public byte[] Serialize(Value instance)
      {
         if(instance.Generation != 2) return [instance.Generation];
         var replacement = new byte[PayloadSize];
         Array.Fill(replacement, instance.Generation);
         _ready!.WriteByte(1);
         _ready.ReadByte();
         return replacement;
      }

      public Value Deserialize(byte[] data) => data switch
      {
         [0] => new Value(),
         [1] => new Value { Generation = 1 },
         _ when data.Length == PayloadSize && !data.AsSpan().ContainsAnyExcept((byte)2) => new Value { Generation = 2 },
         _ => throw new InvalidDataException("A reader found a partially written generation.")
      };
   }
}
