using System.Reflection;
using Compze.SerializedData;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.Testing._private;

///<summary>The serialized data versions declared by the assemblies in <see cref="ITypeMap.Assemblies"/>.<br/>
/// A sample records the same versions as a domain database. <see cref="SerializedDataVersionAttribute"/> determines<br/>
/// which versions of stored data this build can read.</summary>
sealed class BuildDataVersions
{
   readonly IReadOnlyList<Assembly> _assemblies;

   internal BuildDataVersions(ITypeMap typeMap)
   {
      _assemblies = [..typeMap.Assemblies.OrderBy(it => it.GetName().Name, StringComparer.Ordinal)];
      Versions = SerializedDataVersions.FromAssemblies(_assemblies);
   }

   ///<summary>The versions the build declares.</summary>
   internal SerializedDataVersions Versions { get; }

   ///<summary>Why the build doesn't read what was stored at <paramref name="storedVersions"/>: a line for each assembly it was stored at a version of<br/>
   /// below the assembly's <see cref="SerializedDataVersionAttribute.MinimumSupportedVersion"/>, or above the version the build declares.<br/>
   /// None where it reads it, as a migration does.</summary>
   internal IReadOnlyList<string> GetVersionErrors(SerializedDataVersions storedVersions) =>
      [.._assemblies.Select(assembly => FindVersionError(assembly, storedVersions.GetVersion(assembly))).OfType<string>()];

   string? FindVersionError(Assembly assembly, int storedVersion)
   {
      var declared = assembly.GetCustomAttribute<SerializedDataVersionAttribute>();
      var name = assembly.GetName().Name;
      var minimumSupported = declared?.MinimumSupportedVersion ?? 0;
      var version = Versions.GetVersion(assembly);
      if(storedVersion < minimumSupported)
         return $"stored at version {storedVersion} of {name}, which this build no longer reads: {name} declares MinimumSupportedVersion = {minimumSupported}. "
              + $"Delete the sample, together with the declarations of {name}'s changes in versions up to {minimumSupported}, which only data stored before them needed.";
      if(storedVersion > version)
         return $"stored at version {storedVersion} of {name}, a later version than this build declares, {version}: a build reads only what was stored at its own versions or earlier ones.";
      return null;
   }
}
