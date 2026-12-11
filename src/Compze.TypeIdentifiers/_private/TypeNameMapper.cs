using Compze.Internals.SystemCE.ReflectionCE;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

namespace Compze.TypeIdentifiers._private;

/// <summary>
/// Transforms between .NET <see cref="Type"/> objects and <see cref="TypeIdentifier"/> values, against a fixed set of
/// type mappings. Caches results in both directions.
/// </summary>
/// <remarks>
/// Immutable, and therefore thread-safe with no locking and no cache invalidation: the mappings are complete when the
/// instance is constructed — <see cref="TypeMapBuilder"/> collects and validates every declaration first, into a
/// <see cref="TypeMapContent"/> — so a cached lookup can never be made stale by a later registration. There is no later
/// registration.
/// </remarks>
sealed class TypeNameMapper : ITypeMappingLookup
{
   readonly Dictionary<Guid, Type> _guidToLeafType;
   readonly Dictionary<Type, Guid> _leafTypeToGuid;
   readonly Dictionary<Guid, Type> _guidToOpenGeneric;
   readonly Dictionary<Type, Guid> _openGenericToGuid;
   readonly HashSet<string> _stableAssemblyNames;
   readonly HashSet<string> _stablePublicKeyTokens;

   readonly ConcurrentDictionary<Type, TypeIdentifier> _typeToIdentifier = new();

   ///<summary>The type each persisted string resolved to with no contextual reflection context set.</summary>
   readonly ConcurrentDictionary<string, Type> _stringToTypeWithNoContextualReflectionContext = new();

   ///<summary>The type each persisted string resolved to in each contextual reflection context it was resolved in, for as long as that<br/>
   /// context lives.</summary>
   readonly ConditionalWeakTable<AssemblyLoadContext, ConcurrentDictionary<string, Type>> _stringToTypeInEachContextualReflectionContext = new();

   ///<summary>A mapper answering from <paramref name="content"/> alone: a GUID that is a mapped type's or a retired one reads as a leaf type.</summary>
   internal TypeNameMapper(TypeMapContent content)
   {
      _guidToLeafType = new Dictionary<Guid, Type>([..content.LeafTypeMappings.Select(it => KeyValuePair.Create(it.Guid, it.Type)),
                                                    ..content.RetiredGuids.Select(it => KeyValuePair.Create(it.RetiredGuid, it.ReadAs))]);
      _leafTypeToGuid = content.LeafTypeMappings.ToDictionary(it => it.Type, it => it.Guid);
      _guidToOpenGeneric = content.OpenGenericTypeMappings.ToDictionary(it => it.Guid, it => it.OpenGenericType);
      _openGenericToGuid = content.OpenGenericTypeMappings.ToDictionary(it => it.OpenGenericType, it => it.Guid);
      _stableAssemblyNames = [..content.AssembliesDeclaredStableNamed.Select(it => it.GetName().Name).OfType<string>()];
      _stablePublicKeyTokens = [..content.StablePublicKeyTokens];
   }

   ///<summary>Every leaf type mapped to a GUID of its own.</summary>
   internal IReadOnlyCollection<Type> LeafTypes => _leafTypeToGuid.Keys;

   ///<summary>Every generic type definition mapped to a GUID of its own.</summary>
   internal IReadOnlyCollection<Type> OpenGenericTypes => _openGenericToGuid.Keys;

   // A type is rename-safe ("stable") when its assembly is signed with a public key token we trust to keep its
   // type names (the framework tokens, plus any the composition declares), or when the assembly was declared stable
   // by name. Both are read from the live type at lookup time, so an assembly loaded after construction is still
   // recognised — there is no construction-time snapshot of loaded assemblies to go stale.
   internal bool IsStableType(Type type) =>
      _stablePublicKeyTokens.Contains(type.Assembly.PublicKeyTokenString)
   || _stableAssemblyNames.Contains(type.Assembly.SimpleName ?? "");

   /// <summary>Given a .NET <see cref="Type"/>, produce the correct <see cref="TypeIdentifier"/> subtype, throwing, saying why, where it has none.</summary>
   internal TypeIdentifier GetId(Type type) =>
      _typeToIdentifier.GetOrAdd(type, it => TryBuildId(it, out var identifier, out var whyNone) ? identifier : throw new InvalidOperationException(whyNone));

   /// <summary><see cref="GetId"/>, returning false where that throws.</summary>
   internal bool TryGetId(Type type, [NotNullWhen(true)] out TypeIdentifier? identifier)
   {
      if(_typeToIdentifier.TryGetValue(type, out identifier)) return true;
      if(!TryBuildId(type, out identifier, out _)) return false;

      identifier = _typeToIdentifier.GetOrAdd(type, identifier);
      return true;
   }

   ///<summary>What each persisted string resolved to in the current contextual reflection context<br/>
   /// (<see cref="AssemblyLoadContext.CurrentContextualReflectionContext"/>).</summary>
   ///<remarks>A stable spelling names an assembly, which <see cref="StableTypeName"/> loads in the current contextual reflection context,<br/>
   /// so the same string may resolve to another type, or fail to, in another context: as it does in a plugin's context, whose own copy of<br/>
   /// an assembly is loaded there. A type map is shared by every container of equal declarations in the process, whichever context each<br/>
   /// runs in, so what a string resolved to is kept for the context it resolved in.</remarks>
   ConcurrentDictionary<string, Type> StringToTypeInTheCurrentContext =>
      AssemblyLoadContext.CurrentContextualReflectionContext is {} context
         ? _stringToTypeInEachContextualReflectionContext.GetOrAdd(context, _ => new ConcurrentDictionary<string, Type>())
         : _stringToTypeWithNoContextualReflectionContext;

   /// <summary>Given a <see cref="TypeIdentifier"/>, resolve it back to a .NET <see cref="Type"/>.</summary>
   internal Type GetType(TypeIdentifier typeId) => StringToTypeInTheCurrentContext.GetOrAdd(typeId.StringRepresentation, _ => typeId.ResolveToType(this));

   /// <summary>
   /// Given a string from a persisted <c>$type</c> field, resolve it to a .NET <see cref="Type"/>.
   /// This is the deserialization entry point — the string is parsed, then resolved.
   /// </summary>
   internal Type GetTypeFromPersistedString(string persistedTypeString) => StringToTypeInTheCurrentContext.GetOrAdd(persistedTypeString, key => TypeIdentifier.Parse(key).ResolveToType(this));

   /// <summary>
   /// <see cref="GetTypeFromPersistedString"/>, returning false where that throws because a component of the string doesn't
   /// resolve: a GUID with no mapping, or a named type that isn't loaded. Only what resolves is cached.
   /// </summary>
   internal bool TryGetTypeFromPersistedString(string persistedTypeString, [NotNullWhen(true)] out Type? type)
   {
      var stringToType = StringToTypeInTheCurrentContext;
      if(stringToType.TryGetValue(persistedTypeString, out type)) return true;
      if(!TypeIdentifier.Parse(persistedTypeString).TryResolveToType(this, out type)) return false;

      stringToType.TryAdd(persistedTypeString, type);
      return true;
   }

   /// <summary>
   /// Given a raw <c>AssemblyQualifiedName</c>, produce the persisted string with mapped components replaced by GUIDs —
   /// the serialize direction of <see cref="GetTypeFromPersistedString"/>.
   /// </summary>
   internal string GetPersistedStringFromAssemblyQualifiedName(string assemblyQualifiedName) =>
      TypeIdentifier.Parse(assemblyQualifiedName).TransformToPersisted(this).StringRepresentation;

   /// <summary>The identifier of <paramref name="type"/>, built from the <see cref="Type"/> itself: see <see cref="TypeIdentifier.TryBuildFrom"/>.<br/>
   /// False, with <paramref name="whyNone"/>, also where nothing reading stored data could build it: see <see cref="TypesNoReaderCanBuild"/>.</summary>
   bool TryBuildId(Type type, [NotNullWhen(true)] out TypeIdentifier? identifier, [NotNullWhen(false)] out string? whyNone)
   {
      if(TypesNoReaderCanBuild.WhyNothingCouldBuild(type) is {} whyNothingCould)
      {
         identifier = null;
         whyNone = whyNothingCould;
         return false;
      }

      return TypeIdentifier.TryBuildFrom(type, this, out identifier, out whyNone);
   }

   bool ITypeMappingLookup.TryGetLeafType(Guid guid, [NotNullWhen(true)] out Type? type) => _guidToLeafType.TryGetValue(guid, out type);
   bool ITypeMappingLookup.TryGetOpenGenericType(Guid guid, [NotNullWhen(true)] out Type? openGenericType) => _guidToOpenGeneric.TryGetValue(guid, out openGenericType);

   bool ITypeMappingLookup.TryGetLeafTypeGuid(Type type, out Guid guid) => _leafTypeToGuid.TryGetValue(type, out guid);
   bool ITypeMappingLookup.TryGetOpenGenericGuid(Type type, out Guid guid) => _openGenericToGuid.TryGetValue(type, out guid);
   bool ITypeMappingLookup.IsStableType(Type type) => IsStableType(type);
}
