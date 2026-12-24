using Compze.TypeIdentifiers;

namespace Compze.Tests.Integration.Serialization;

///<summary>A document's type in two deployments of the application that stores it. It retains its GUID across the change.</summary>
public static class RunDocument
{
   // The assembly mapper runs synchronously during composition, independently on each specification's thread.
   [ThreadStatic] static bool _newer;

   internal static T BuildWithNewerType<T>(Func<T> build)
   {
      _newer = true;
      try { return build(); }
      finally { _newer = false; }
   }

   internal static void Declare(IAssemblyTypeMappingRegistrar map)
   {
      const string guid = "44d1488f-0542-4af4-bf7b-eff21efaa404";
      if(_newer) map.Map<Newer.Run>(guid);
      else map.Map<Older.Run>(guid);
   }

   public static class Older
   {
      public sealed class Run(int number)
      {
         public int Number { get; } = number;
      }
   }

   public static class Newer
   {
      public sealed class Run(int number, string worker)
      {
         public int Number { get; } = number;
         public string Worker { get; } = worker;
      }
   }
}
