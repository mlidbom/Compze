using System.Text.Json;
using System.Text.Json.Serialization;
using Compze.Tessaging;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging.IntegrationSpecifications.Serialization;

/// <summary>Two deployments of the same tapi. Each type retains its GUID across the change.</summary>
public static class RunTapi
{
   // The assembly mapper runs synchronously during composition, independently on each specification's thread.
   [ThreadStatic] static bool _newer;

   internal static T BuildWithNewerTapi<T>(Func<T> build)
   {
      _newer = true;
      try { return build(); }
      finally { _newer = false; }
   }

   internal static void Declare(IAssemblyTypeMappingRegistrar map)
   {
      map.Map<IRunCompleted>("6aee4c55-141d-44d8-9d0b-a8c0c333a291")
         .Map<IRunProgress>("3d5d9d3e-01ef-4f20-a873-8f41286f6b3f");
      Map<Older.Runs, Newer.Runs>("b3e20bb5-8ac7-4212-adf0-e5d4e7b69a98");
      Map<Older.Run, Newer.Run>("2f61662c-7bd2-4c48-b880-11b854d56a24");
      Map<Older.Report, Newer.Report>("bc159893-9068-4b79-8253-4f13aa037989");
      Map<Older.Find, Newer.Find>("3e0c5961-aca2-46ca-8966-e1735801281e");
      Map<Older.Cancel, Newer.Cancel>("4d4d3956-9c67-418c-bf47-5df3a9c5e1ed");
      Map<Older.Archive, Newer.Archive>("6329abb9-0891-4832-9952-b5c05cfdb202");
      Map<Older.Completed, Newer.Completed>("4ce3a394-81b7-4640-9166-87185ed5c585");
      Map<Older.Progress, Newer.Progress>("60df2c50-e593-4adb-857f-58327c1bba07");

      void Map<TOlder, TNewer>(string guid)
      {
         if(_newer) map.Map<TNewer>(guid);
         else map.Map<TOlder>(guid);
      }
   }

   public interface IRunCompleted : IExactlyOnceTevent { int Number { get; } }
   public interface IRunProgress : IRemotableTevent { int Percent { get; } }

   public static class Older
   {
      public sealed class Runs : Remotable.NonTransactional.Tueries.Tuery<Run[]>;
      public sealed class Report(Run run) : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<Run> { public Run Run { get; } = run; }
      public sealed class Run(int number, Details details)
      {
         public int Number { get; } = number;
         public Details Details { get; } = details;
      }

      public sealed class Details
      {
         [JsonExtensionData] public Dictionary<string, JsonElement> Extra { get; } = [];
      }

      public sealed class Find : Remotable.NonTransactional.Tueries.Tuery<string>;
      public sealed class Cancel : Remotable.AtMostOnce.AtMostOnceTypermediaTommand;
      public sealed class Archive : Remotable.ExactlyOnce.Tommand;
      public sealed class Completed : IRunCompleted
      {
         public TessageId Id { get; init; } = TessageId.New();
         public int Number { get; init; }
      }

      public sealed class Progress : IRunProgress { public int Percent { get; init; } }
   }

   public static class Newer
   {
      public sealed class Runs : Remotable.NonTransactional.Tueries.Tuery<Run[]>;
      public sealed class Report(Run run) : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<Run> { public Run Run { get; } = run; }
      public sealed class Run(int number, string? worker)
      {
         public int Number { get; } = number;
         public string? Worker { get; } = worker;
         public Details Details { get; } = new();
      }

      public sealed class Details { public string Queue { get; init; } = "builds"; }
      public sealed class Find : Remotable.NonTransactional.Tueries.Tuery<string> { public string Worker { get; init; } = ""; }
      public sealed class Cancel : Remotable.AtMostOnce.AtMostOnceTypermediaTommand { public string Worker { get; init; } = ""; }
      public sealed class Archive : Remotable.ExactlyOnce.Tommand { public string Worker { get; init; } = ""; }
      public sealed class Completed : IRunCompleted
      {
         public TessageId Id { get; } = TessageId.New();
         public int Number { get; init; }
         public string Worker { get; init; } = "";
      }

      public sealed class Progress : IRunProgress
      {
         public int Percent { get; init; }
         public string Worker { get; init; } = "";
      }
   }
}
