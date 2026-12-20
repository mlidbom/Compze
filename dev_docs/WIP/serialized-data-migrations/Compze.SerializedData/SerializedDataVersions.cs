using System.Reflection;
using Compze.Contracts;

namespace Compze.SerializedData;

///<summary>The serialized data version of each assembly: the versions that a build declares, that a domain database records its data to<br/>
/// be at, or that an endpoint reports to another endpoint.</summary>
///<remarks>An assembly is identified by its name. An assembly that is not in <see cref="ByAssemblyName"/> is at version 0, as an<br/>
/// assembly with no <see cref="SerializedDataVersionAttribute"/> is.</remarks>
public sealed class SerializedDataVersions : IEquatable<SerializedDataVersions>
{
   //review-naming: SerializedDataVersions, and its members Zero, FromAssemblies, From, ByAssemblyName, VersionOf and Min.
   readonly SortedDictionary<string, int> _byAssemblyName;

   SerializedDataVersions(IEnumerable<KeyValuePair<string, int>> versionByAssemblyName)
   {
      _byAssemblyName = new SortedDictionary<string, int>(StringComparer.Ordinal);
      foreach(var (assemblyName, version) in versionByAssemblyName)
      {
         Contract.Argument.Assert(version >= 0);
         if(version > 0) _byAssemblyName.Add(assemblyName, version);
      }
   }

   ///<summary>Version 0 of every assembly: the versions of data that was serialized before any assembly declared a version.</summary>
   public static SerializedDataVersions Zero { get; } = new([]);

   ///<summary>The versions that <paramref name="assemblies"/> declare, each with its <see cref="SerializedDataVersionAttribute"/>.</summary>
   public static SerializedDataVersions FromAssemblies(IEnumerable<Assembly> assemblies) =>
      new(assemblies.Distinct().Select(it => KeyValuePair.Create(NameOf(it), it.GetCustomAttribute<SerializedDataVersionAttribute>()?.Version ?? 0)));

   ///<summary>The versions in <paramref name="versionByAssemblyName"/>, as read from where they were recorded, such as a domain database.</summary>
   public static SerializedDataVersions From(IEnumerable<KeyValuePair<string, int>> versionByAssemblyName) => new(versionByAssemblyName);

   ///<summary>The version of each assembly whose version is above 0, by the assembly's name.</summary>
   public IReadOnlyDictionary<string, int> ByAssemblyName => _byAssemblyName;

   ///<summary>The version of <paramref name="assembly"/>.</summary>
   public int VersionOf(Assembly assembly) => _byAssemblyName.GetValueOrDefault(NameOf(assembly));

   ///<summary>For each assembly, the lower of its version here and in <paramref name="other"/>: the versions that two endpoints of<br/>
   /// different builds can both read.</summary>
   public SerializedDataVersions Min(SerializedDataVersions other) =>
      new(_byAssemblyName.Select(it => KeyValuePair.Create(it.Key, Math.Min(it.Value, other._byAssemblyName.GetValueOrDefault(it.Key)))));

   ///<inheritdoc/>
   public bool Equals(SerializedDataVersions? other) => other is not null && _byAssemblyName.SequenceEqual(other._byAssemblyName);

   ///<inheritdoc/>
   public override bool Equals(object? obj) => Equals(obj as SerializedDataVersions);

   ///<inheritdoc/>
   public override int GetHashCode() => _byAssemblyName.Aggregate(0, (hash, it) => HashCode.Combine(hash, it.Key, it.Value));

   ///<summary>Such as <c>Orders.Domain 14, Orders.Tapi 3</c>, or <c>every assembly at version 0</c>.</summary>
   public override string ToString() =>
      _byAssemblyName.Count == 0 ? "every assembly at version 0" : string.Join(", ", _byAssemblyName.Select(it => $"{it.Key} {it.Value}"));

   static string NameOf(Assembly assembly) => assembly.GetName().Name!;
}
