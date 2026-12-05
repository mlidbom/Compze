using System.Diagnostics;
using Compze.Threading.Specifications.IInterprocessObject_.TestInfrastructure;
using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading.Interprocess.ResourceAccess;
using Compze.Threading.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Threading.Specifications.IInterprocessObject_;

public class When_a_process_is_killed_while_writing
{
   const string DirectoryVariable = "COMPZE_INTERRUPTED_WRITE_DIRECTORY";
   ///<summary>The size of every generation but the default: each fills it with its number. A write over the committed value, rather than beside<br/>
   /// it, then shows as a mix of two generations wherever the kill stops it. A copy this large doesn't write its first bytes first.</summary>
   const int PayloadSize = 64 * 1024 * 1024;
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

   [XF] public async Task every_surviving_reader_sees_a_complete_committed_value()
   {
      var directory = Directory.CreateTempSubdirectory();
      try
      {
         using var survivor = Open(directory);
         survivor.Update(it => it.Generation = 1);
         await using(var writer = ExplicitTestInAChildProcess.Start(typeof(When_a_process_is_killed_while_writing), nameof(write_generation_2_and_be_killed_while_writing_it),
                                                                    new Dictionary<string, string> { [DirectoryVariable] = directory.FullName }))
            (await writer.OutputOnceItExitsAsync(Patience)).Must().Satisfy(it => !it.Contains(ExplicitTestInAChildProcess.SummaryOfOnePassingTest, StringComparison.Ordinal));

         var committedGeneration = survivor.Read(it => it.Generation);
         committedGeneration.Must().Satisfy(it => it == 1 || it == 2);
         using var reopened = Open(directory);
         reopened.Read(it => it.Generation).Must().Be(committedGeneration);
      }
      finally { await DirectoryUsedByAChildProcess.DeleteAsync(directory, Patience); }
   }

   [XF(Explicit = true)] public void write_generation_2_and_be_killed_while_writing_it()
   {
      using var shared = Open(new DirectoryInfo(Environment.GetEnvironmentVariable(DirectoryVariable)!), killsThisProcessWhileGeneration2IsWritten: true);
      shared.Update(it => it.Generation = 1); // Runs the code that writes a value once, so that compiling it takes none of the time before the kill.
      shared.Update(it => it.Generation = 2);
   }

   static IInterprocessObject<Value> Open(DirectoryInfo directory, bool killsThisProcessWhileGeneration2IsWritten = false) =>
      InterprocessObjectIn.Open(directory.Name, new Serializer(killsThisProcessWhileGeneration2IsWritten), () => new Value(), PayloadSize, directory);

   sealed class Value
   {
      internal byte Generation { get; set; }
   }

   sealed class Serializer : IInterprocessObjectSerializer<Value>
   {
      readonly bool _killsThisProcessWhileGeneration2IsWritten;

      internal Serializer(bool killsThisProcessWhileGeneration2IsWritten) => _killsThisProcessWhileGeneration2IsWritten = killsThisProcessWhileGeneration2IsWritten;

      public byte[] Serialize(Value instance)
      {
         if(instance.Generation == 0) return [0];
         var generation = new byte[PayloadSize];
         Array.Fill(generation, instance.Generation);
         if(_killsThisProcessWhileGeneration2IsWritten && instance.Generation == 2) KillThisProcessWhileItWrites();
         return generation;
      }

      public Value Deserialize(byte[] data) => data switch
      {
         [0] => new Value(),
         _ when data.Length == PayloadSize && !data.AsSpan().ContainsAnyExcept(data[0]) => new Value { Generation = data[0] },
         _ => throw new InvalidDataException("A reader found a partially written generation.")
      };

      ///<summary>Kills this process from a thread of its own, as the serializer hands over the generation. The process stops about 1.6 ms<br/>
      /// later (measured on Magnus's machine), while the writer copies the 64 MB, which takes it 3 ms or more: a writer that wrote over the<br/>
      /// committed value failed this specification in 4 runs of 5. A kill from another process takes longer to land: it missed the write in<br/>
      /// each of twelve runs.</summary>
      static void KillThisProcessWhileItWrites() => new Thread(() => Process.GetCurrentProcess().Kill()) { IsBackground = true }.Start();
   }
}
