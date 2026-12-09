using System.Reflection;
using System.Reflection.Metadata;
using Compze.Internals.SystemCE;

namespace Compze.TypeIdentifiers._private;

///<summary>Resolves the .NET name in a stable spelling. A type absent from its assembly has no mapping.<br/>
/// A type present in its assembly whose dependencies cannot load must report the loader's failure.</summary>
static class StableTypeName
{
   internal static Type? Resolve(string typeName, string assemblyName)
   {
      Assembly assembly;
      try
      {
         assembly = Assembly.Load(new AssemblyName(assemblyName));
      }
      catch(FileNotFoundException missing) when(missing.InnerException == null && missing.FileName != null
                                             && new AssemblyName(missing.FileName).Name.EqualsOrdinalIgnoreCase(assemblyName))
      {
         return null;
      }

      return ResolveIn(assembly, typeName);
   }

   static Type? ResolveIn(Assembly assembly, string typeName)
   {
      if(assembly.GetType(typeName) is {} type) return type;

      // GetType also returns null when the type is present but its base type or an interface cannot load.
      // Ask what the assembly declares before deciding whether to require the loader to report the cause.
      var declarations = new AssemblyTypeDeclarations(TypeName.Parse(typeName));
      switch(declarations.FindIn(assembly))
      {
         case AssemblyTypeDeclarations.Declaration.Defined: return assembly.GetType(typeName, throwOnError: true);
         case AssemblyTypeDeclarations.Declaration.OutermostTypeForwarded:
            var destination = assembly.GetType(declarations.OutermostType.FullName, throwOnError: true)!.Assembly;
            return ResolveIn(destination, typeName);
         case AssemblyTypeDeclarations.Declaration.Absent: return null;
         default: throw new InvalidOperationException();
      }
   }
}
