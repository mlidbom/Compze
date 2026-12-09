using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Compze.Threading.ResourceAccess;
using Compze.TypeIdentifiers._internal;

namespace Compze.TypeIdentifiers._private;

/// <summary>
/// The finished, immutable <see cref="ITypeMap"/> — built once by <see cref="TypeMapBuilder"/> from the complete set of
/// assembly declarations. Leaf types and open generic definitions resolve to the GUIDs their assembly declared;
/// constructed and stable types resolve structurally through <see cref="TypeNameMapper"/>. The produced
/// <see cref="TypeId"/> is always canonical for its type.
/// </summary>
/// <remarks>
/// A map answers from its <see cref="TypeMapContent"/> alone, so one map serves every container whose declarations come to equal content:
/// <see cref="WithContent"/> is the only way to get one.
/// </remarks>
sealed class TypeMap : ITypeMapListingItsMappedTypes
{
   static readonly IThreadShared<List<WeakReference<TypeMap>>> InUse = IThreadShared.New(new List<WeakReference<TypeMap>>());

   readonly TypeNameMapper _typeNameMapper;

   TypeMap(TypeMapContent content)
   {
      Content = content;
      _typeNameMapper = new TypeNameMapper(content);
   }

   /// <summary>The map with <paramref name="content"/>: the one in use, where a map of equal content is in use in the process, so that what is<br/>
   /// built for a map, such as a serializer's options, is built once for all of its users.</summary>
   /// <remarks>The maps in use are held weakly. A map nothing uses any longer is collected, and lets go of its types, so that an assembly<br/>
   /// loaded to be unloaded again, such as a plugin's, can be.</remarks>
   internal static TypeMap WithContent(TypeMapContent content) => InUse.Locked(maps =>
   {
      //review: a shared map lives as long as any container of equal declarations uses it, and its caches of ids by type, like the
      //   System.Text.Json options built for it, hold every type it gave an id, also those its content doesn't hold: a type its
      //   assembly's public key token makes stable, or one of an assembly declared stable by name, loaded by a plugin's own
      //   AssemblyLoadContext. Such a plugin can't unload while another container of equal declarations lives. Rare: its containers
      //   must declare what the host's do, and write types of its own copies of such assemblies.
      maps.RemoveAll(it => !it.TryGetTarget(out _));
      foreach(var reference in maps)
         if(reference.TryGetTarget(out var map) && map.Content.Equals(content))
            return map;

      var newMap = new TypeMap(content);
      maps.Add(new WeakReference<TypeMap>(newMap));
      return newMap;
   });

   /// <summary>Everything this map answers from.</summary>
   internal TypeMapContent Content { get; }

   /// <inheritdoc />
   public IReadOnlyCollection<Type> TypesMappedToAGuidOfTheirOwn => _typeNameMapper.LeafTypes;

   /// <inheritdoc />
   public IReadOnlyCollection<Type> TypesOfTheAssembliesDeclaredStableNamed => [..Content.AssembliesDeclaredStableNamed.SelectMany(it => it.GetTypes())];

   /// <inheritdoc />
   public IReadOnlyCollection<Type> OpenGenericTypesMappedToAGuidOfTheirOwn => _typeNameMapper.OpenGenericTypes;

   /// <inheritdoc />
   public bool KeepsTheNameOf(Type type) => _typeNameMapper.IsStableType(type);

   // Never invalidated: the mappings are fixed for this map's whole life, so a cached id can never go stale.
   readonly ConcurrentDictionary<Type, TypeId> _idCache = new();

   /// <inheritdoc />
   public TypeId GetId(Type type) => _idCache.GetOrAdd(type, it => new TypeId(it, _typeNameMapper.GetId(it).StringRepresentation));

   // Resolve the string to its .NET type first, then route through GetId(Type) so the same mapped-or-stable rule
   // applies: a string that resolves to a runtime type with no registered identity is rejected, not silently
   // handed back a type that could never be re-serialized. The resulting TypeId carries both the Type and the
   // canonical string.
   /// <inheritdoc />
   public TypeId GetId(string persistedTypeString) => GetId(_typeNameMapper.GetTypeFromPersistedString(persistedTypeString));

   /// <inheritdoc />
   public bool TryGetId(Type type, [NotNullWhen(true)] out TypeId? id)
   {
      if(!CanResolve(type))
      {
         id = null;
         return false;
      }

      id = GetId(type);
      return true;
   }

   /// <inheritdoc />
   public bool TryGetId(string persistedTypeString, [NotNullWhen(true)] out TypeId? id)
   {
      if(_typeNameMapper.TryGetTypeFromPersistedString(persistedTypeString, out var type))
         return TryGetId(type, out id);

      id = null;
      return false;
   }

   /// <inheritdoc />
   public void AssertMappingsExistFor(IEnumerable<Type> types)
   {
      var missing = types.Where(type => !CanResolve(type)).ToList();
      if(missing.Count > 0)
         throw new InvalidOperationException(
            $"Missing type mappings for: {string.Join(", ", missing.Select(it => it.FullName))}");
   }

   bool CanResolve(Type type)
   {
      if(TypesNoReaderCanBuild.WhyNothingCouldBuild(type) != null)
         return false;

      if(_typeNameMapper.HasLeafMapping(type))
         return true;

      if(type.IsConstructedGenericType)
         return (_typeNameMapper.HasMappingForOpenGeneric(type.GetGenericTypeDefinition()) || _typeNameMapper.IsStableType(type))
             && type.GetGenericArguments().All(CanResolve);

      if(type.IsArray)
         return CanResolve(type.GetElementType()!);

      return _typeNameMapper.IsStableType(type);
   }
}
