using System.Reflection;
using Compze.Serialization;

namespace Compze.Internals.Serialization;

///<summary>The serialized data version of each assembly, as something is at them: the versions a build declares, the versions a<br/>
/// serialized value was written at, or the versions an endpoint tells another endpoint that it reads.</summary>
///<remarks>An assembly is known by its name. One that is not among <see cref="AboveZero"/> is at version 0, as an assembly that declares<br/>
/// no <see cref="SerializedDataVersionAttribute"/> is.</remarks>
public sealed class SerializedDataVersions : IEquatable<SerializedDataVersions>
{
   readonly SortedDictionary<string, int> _aboveZero;

   SerializedDataVersions(IEnumerable<KeyValuePair<string, int>> versionByAssemblyName)
   {
      _aboveZero = new SortedDictionary<string, int>(StringComparer.Ordinal);
      foreach(var (assemblyName, version) in versionByAssemblyName)
      {
         ArgumentOutOfRangeException.ThrowIfNegative(version);
         if(version > 0) _aboveZero.Add(assemblyName, version);
      }
   }

   ///<summary>Every assembly at version 0: what was serialized before any assembly declared a version.</summary>
   public static SerializedDataVersions AllAtZero { get; } = new([]);

   ///<summary>The versions that <paramref name="assemblies"/> declare, each with its <see cref="SerializedDataVersionAttribute"/>.</summary>
   public static SerializedDataVersions DeclaredBy(IEnumerable<Assembly> assemblies) =>
      new(assemblies.Distinct().Select(it => KeyValuePair.Create(NameOf(it), it.GetCustomAttribute<SerializedDataVersionAttribute>()?.Version ?? 0)));

   ///<summary>The versions that <paramref name="versionByAssemblyName"/> gives, as read from where they were written, such as a<br/>
   /// serialized value.</summary>
   public static SerializedDataVersions Of(IEnumerable<KeyValuePair<string, int>> versionByAssemblyName) => new(versionByAssemblyName);

   ///<summary>The version of each assembly that is above 0, by the assembly's name.</summary>
   public IReadOnlyDictionary<string, int> AboveZero => _aboveZero;

   ///<summary>The version <paramref name="assembly"/> is at.</summary>
   public int VersionOf(Assembly assembly) => _aboveZero.GetValueOrDefault(NameOf(assembly));

   ///<summary>For each assembly, the lower of its version here and in <paramref name="other"/>: what two endpoints of different builds<br/>
   /// can both read.</summary>
   public SerializedDataVersions LowerOf(SerializedDataVersions other) =>
      new(_aboveZero.Select(it => KeyValuePair.Create(it.Key, Math.Min(it.Value, other._aboveZero.GetValueOrDefault(it.Key)))));

   ///<inheritdoc/>
   public bool Equals(SerializedDataVersions? other) => other is not null && _aboveZero.SequenceEqual(other._aboveZero);

   ///<inheritdoc/>
   public override bool Equals(object? obj) => Equals(obj as SerializedDataVersions);

   ///<inheritdoc/>
   public override int GetHashCode() => _aboveZero.Aggregate(0, (hash, it) => HashCode.Combine(hash, it.Key, it.Value));

   ///<summary>Such as <c>Orders.Domain 14, Orders.Tapi 3</c>, or <c>every assembly at 0</c>.</summary>
   public override string ToString() => _aboveZero.Count == 0 ? "every assembly at 0" : string.Join(", ", _aboveZero.Select(it => $"{it.Key} {it.Value}"));

   static string NameOf(Assembly assembly) => assembly.GetName().Name!;
}
