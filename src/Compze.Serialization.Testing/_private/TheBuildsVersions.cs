using System.Reflection;
using Compze.Internals.Serialization;
using Compze.SerializedData;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.Testing._private;

///<summary>The serialized data versions the build declares, with <see cref="SerializedDataVersionAttribute"/>, of the assemblies a type map has<br/>
/// types of: those a domain database records the versions of, and a sample is stored at. And the versions of stored data the build reads.</summary>
sealed class TheBuildsVersions
{
   readonly IReadOnlyList<Assembly> _assemblies;

   internal TheBuildsVersions(ITypeMap typeMap)
   {
      _assemblies = [..typeMap.AssembliesOfItsTypes().OrderBy(it => it.GetName().Name, StringComparer.Ordinal)];
      Versions = SerializedDataVersions.FromAssemblies(_assemblies);
   }

   ///<summary>The versions the build declares.</summary>
   internal SerializedDataVersions Versions { get; }

   ///<summary>Why the build doesn't read what was stored at <paramref name="storedAt"/>: a line for each assembly it was stored at a version of<br/>
   /// below the assembly's <see cref="SerializedDataVersionAttribute.MinimumSupportedVersion"/>, or above the version the build declares.<br/>
   /// None where it reads it, as a migration does.</summary>
   internal IReadOnlyList<string> WhyItDoesntRead(SerializedDataVersions storedAt) =>
      [.._assemblies.Select(assembly => WhyItDoesntRead(assembly, storedAt.VersionOf(assembly))).OfType<string>()];

   string? WhyItDoesntRead(Assembly assembly, int storedAt)
   {
      var declared = assembly.GetCustomAttribute<SerializedDataVersionAttribute>();
      var name = assembly.GetName().Name;
      var minimumSupported = declared?.MinimumSupportedVersion ?? 0;
      var version = Versions.VersionOf(assembly);
      if(storedAt < minimumSupported)
         return $"stored at version {storedAt} of {name}, which this build no longer reads: {name} declares MinimumSupportedVersion = {minimumSupported}. "
              + $"Delete the sample, together with the declarations of {name}'s changes in versions up to {minimumSupported}, which only data stored before them needed.";
      if(storedAt > version)
         return $"stored at version {storedAt} of {name}, a later version than this build declares, {version}: a build reads only what was stored at its own versions or earlier ones.";
      return null;
   }
}
