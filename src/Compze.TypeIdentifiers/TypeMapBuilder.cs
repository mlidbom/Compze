using System.Reflection;
using Compze.SystemBX.CollectionsBX.GenericBX;
using Compze.TypeIdentifiers._private;

namespace Compze.TypeIdentifiers;

/// <summary>
/// Collects the assembly-level declarations a <see cref="ITypeMap"/> is built from, and builds it. Each declaration
/// names one assembly and says how that assembly's types get their identity: mapped to the GUIDs the assembly itself
/// declares (<see cref="MapTypesFromAssembly"/>), or kept as stable type names that pass through unchanged
/// (<see cref="UseStableNameStrategyForAssembly"/>).
/// </summary>
/// <remarks>
/// The map is built in its entirety, once, from the complete set of declarations — it is never registered into
/// afterwards. That is what makes an <see cref="ITypeMap"/> immutable, lock-free and free of cache invalidation, and it
/// is why the order declarations arrive in cannot change the resulting map.
/// </remarks>
/// <remarks>
/// Declaring the same assembly more than once is expected and fine — several independent components may each need the
/// same assembly's types. Declaring it with two <em>different</em> strategies is a disagreement about what the
/// assembly's type identity is, and throws: one of the two callers would otherwise silently lose.
/// </remarks>
public sealed class TypeMapBuilder
{
   /// <summary>Well-known Microsoft public key tokens. All assemblies signed with these are stable by default.
   /// <c>adb9793829ddae60</c> signs the out-of-band framework packages: <c>Microsoft.Extensions.*</c>,
   /// <c>Microsoft.AspNetCore.*</c>, and most NuGet-delivered framework assemblies.</summary>
   internal static readonly string[] MicrosoftPublicKeyTokens = ["7cec85d7bea7798e", "b03f5f7f11d50a3a", "b77a5c561934e089", "cc7b13ffcd2ddd51", "31bf3856ad364e35", "adb9793829ddae60"];

   readonly Dictionary<Assembly, AssemblyTypeIdentityStrategy> _declaredStrategies = [];
   readonly Dictionary<Guid, Type> _guidToLeafType = [];
   readonly Dictionary<Type, Guid> _leafTypeToGuid = [];
   readonly Dictionary<Guid, Type> _guidToOpenGeneric = [];
   readonly Dictionary<Type, Guid> _openGenericToGuid = [];
   readonly Dictionary<Guid, Type> _retiredGuidToReadAsType = [];

   // Stability is decided from each type's own assembly public key token at lookup time, so we only need to seed the
   // trusted tokens here — no scan of the currently-loaded assemblies, which would miss any framework assembly loaded later.
   readonly HashSet<string> _stablePublicKeyTokens = [..MicrosoftPublicKeyTokens];

   ///<summary>A builder that has declared nothing yet but what every map has: the mappings of the types of Compze.SystemBX that a<br/>
   /// consumer may store or send, such as an <see cref="ImmutableValueEqualityList{T}"/>. That assembly can't declare its own, as<br/>
   /// it depends on nothing of Compze's.</summary>
   public TypeMapBuilder()
   {
      DeclareStrategyFor(SystemBXAssemblyTypeMapper.Assembly, AssemblyTypeIdentityStrategy.MappedToDeclaredGuids);
      AddTheMappingsDeclaredBy(new SystemBXAssemblyTypeMapper(), SystemBXAssemblyTypeMapper.Assembly);
   }

   /// <summary>Declares that the types of the assembly containing <typeparamref name="T"/> are mapped to the GUIDs that
   /// assembly declares — see <see cref="MapTypesFromAssembly"/>.</summary>
   public TypeMapBuilder MapTypesFromAssemblyContaining<T>()
   {
      //refactor: T decides the assembly silently. When T moves to another
      //   assembly, this declares that one instead, still compiles, and the original assembly's types fail as unmapped only at
      //   run time ("Missing type mappings for: ..."). Found when the tessaging types left Compze.Abstractions (2026-07-19). A
      //   declaration that can't drift to another assembly would make such a move fail at compile time or at startup.
      return MapTypesFromAssembly(typeof(T).Assembly);
   }

   /// <summary>
   /// Declares that <paramref name="assembly"/>'s types are mapped to the GUIDs it declares. The assembly must carry an
   /// <see cref="AssemblyTypeMapperAttribute"/> naming its <see cref="IAssemblyTypeMapper"/>, which is what actually
   /// declares the type↔GUID pairs; this only says "that assembly's mappings must be part of the map".
   /// </summary>
   public TypeMapBuilder MapTypesFromAssembly(Assembly assembly)
   {
      if(DeclareStrategyFor(assembly, AssemblyTypeIdentityStrategy.MappedToDeclaredGuids)) AddTheMappingsDeclaredBy(AssemblyTypeMapperFor(assembly), assembly);
      return this;
   }

   ///<summary>Adds the mappings <paramref name="mapper"/> declares for the types of <paramref name="assembly"/>.</summary>
   void AddTheMappingsDeclaredBy(IAssemblyTypeMapper mapper, Assembly assembly)
   {
      var registrar = new AssemblyTypeMappingRegistrar(assembly);
      mapper.Map(registrar);

      foreach(var (type, guid) in registrar.LeafTypeMappings)
         AddMapping(_leafTypeToGuid, _guidToLeafType, type, guid);

      foreach(var (openGenericType, guid) in registrar.OpenGenericMappings)
         AddMapping(_openGenericToGuid, _guidToOpenGeneric, openGenericType, guid);

      registrar.AssertEachTypeRetiredTypesAreReadAsIsMapped();
      foreach(var (retiredGuid, type) in registrar.RetiredTypesReadAs)
         AddRetiredTypeReadAs(retiredGuid, type);
   }

   /// <summary>Declares the assembly containing <typeparamref name="T"/> stable — see <see cref="UseStableNameStrategyForAssembly"/>.</summary>
   public TypeMapBuilder UseStableNameStrategyForAssemblyContaining<T>() => UseStableNameStrategyForAssembly(typeof(T).Assembly);

   /// <summary>
   /// Declares <paramref name="assembly"/> stable: its type names are persisted unchanged rather than being replaced by
   /// GUIDs. Suitable only for assemblies whose type names will not be renamed or moved, because a persisted name that
   /// later changes no longer resolves.
   /// </summary>
   TypeMapBuilder UseStableNameStrategyForAssembly(Assembly assembly)
   {
      DeclareStrategyFor(assembly, AssemblyTypeIdentityStrategy.StableTypeNames);
      return this;
   }

   /// <summary>Builds the finished, immutable <see cref="ITypeMap"/> from everything declared so far.</summary>
   /// <remarks>
   /// Equal declarations give one map: where a map whose mappings, retired GUIDs and stable-named assemblies all equal
   /// these is in use in the process, it is the one returned. A map answers every question alike for all who use it in the
   /// same contextual reflection context, and what is built for a map, such as a serializer's options, is built once for
   /// every container that declares the same.
   /// A map nothing uses any longer is collected, and with it its hold on the types it maps.
   /// </remarks>
   /// <remarks>
   /// The declarations are copied, not handed over: a builder used again after building must not reach into a map that
   /// already exists. That map has caches computed against the mappings it was built with, so a later declaration
   /// leaking into it would resurrect exactly the stale-lookup corruption an immutable map exists to make impossible.
   /// </remarks>
   public ITypeMap Build() =>
      TypeMap.WithContent(new TypeMapContent(leafTypeMappings: _leafTypeToGuid.Select(it => (it.Key, it.Value)),
                                             retiredGuids: _retiredGuidToReadAsType.Select(it => (it.Key, it.Value)),
                                             openGenericTypeMappings: _openGenericToGuid.Select(it => (it.Key, it.Value)),
                                             assembliesDeclaredStableNamed: _declaredStrategies.Where(it => it.Value == AssemblyTypeIdentityStrategy.StableTypeNames)
                                                                                               .Select(it => it.Key),
                                             stablePublicKeyTokens: _stablePublicKeyTokens));

   /// <summary>The assemblies declared so far, either way, besides Compze.SystemBX's, which every builder declares.</summary>
   internal IReadOnlyCollection<Assembly> DeclaredAssemblies => [.._declaredStrategies.Keys.Where(it => it != SystemBXAssemblyTypeMapper.Assembly)];

   /// <summary>Records <paramref name="strategy"/> as this assembly's, and reports whether it is new — a repeat of the
   /// same declaration is a no-op, a contradicting one throws.</summary>
   bool DeclareStrategyFor(Assembly assembly, AssemblyTypeIdentityStrategy strategy)
   {
      if(!_declaredStrategies.TryGetValue(assembly, out var alreadyDeclared))
      {
         _declaredStrategies.Add(assembly, strategy);
         return true;
      }

      if(alreadyDeclared != strategy)
         throw new InvalidOperationException(
            $"Assembly '{assembly.GetName().Name}' was declared both {Describe(alreadyDeclared)} and {Describe(strategy)}. "
          + "An assembly's types get their identity one way or the other — the two declarations disagree about what this assembly's persisted type identity is, and one of them would silently lose.");

      return false;
   }

   static string Describe(AssemblyTypeIdentityStrategy strategy) =>
      strategy switch
      {
         AssemblyTypeIdentityStrategy.MappedToDeclaredGuids => "mapped to its declared GUIDs",
         AssemblyTypeIdentityStrategy.StableTypeNames => "stable-named",
         _ => strategy.ToString()
      };

   static IAssemblyTypeMapper AssemblyTypeMapperFor(Assembly assembly)
   {
      var attribute = assembly.GetCustomAttribute<AssemblyTypeMapperAttribute>()
                   ?? throw new InvalidOperationException(
                         $"Assembly '{assembly.GetName().Name}' does not have a [{nameof(AssemblyTypeMapperAttribute)}]. "
                       + $"Add [assembly: {nameof(AssemblyTypeMapperAttribute)}(typeof(YourMapper))] to the assembly.");

      var mapperType = attribute.Mapper;
      if(!typeof(IAssemblyTypeMapper).IsAssignableFrom(mapperType))
         throw new InvalidOperationException(
            $"Type '{mapperType.FullName}' specified in [{nameof(AssemblyTypeMapperAttribute)}] "
          + $"does not implement {nameof(IAssemblyTypeMapper)}.");

      return (IAssemblyTypeMapper)Activator.CreateInstance(mapperType)!;
   }

   // A type↔GUID mapping is permanent identity. Re-mapping a type, or binding a GUID to a second type, silently
   // corrupts the reverse lookup and makes already-persisted data resolve to the wrong type. This is the funnel every
   // mapping passes through — including across assemblies — so it is where both are rejected.
   static void AddMapping(Dictionary<Type, Guid> typeToGuid, Dictionary<Guid, Type> guidToType, Type type, Guid guid)
   {
      if(typeToGuid.TryGetValue(type, out var existingGuid))
         throw new InvalidOperationException(
            $"Type '{type.FullName}' is already mapped to GUID '{existingGuid}'. A type may be mapped only once.");

      if(guidToType.TryGetValue(guid, out var existingType))
         throw new InvalidOperationException(
            $"GUID '{guid}' is already mapped to type '{existingType.FullName}' and cannot also be mapped to '{type.FullName}'. Each type must have its own GUID.");

      typeToGuid.Add(type, guid);
      guidToType.Add(guid, type);
   }

   ///<summary>Has <paramref name="retiredGuid"/> read as <paramref name="type"/>, which is written with the GUID of its own mapping. A retired GUID<br/>
   /// passes through the same check as a mapped one, so that it can be neither mapped again nor read as two types.</summary>
   void AddRetiredTypeReadAs(Guid retiredGuid, Type type)
   {
      if(_guidToLeafType.TryGetValue(retiredGuid, out var existingType))
         throw new InvalidOperationException(
            $"GUID '{retiredGuid}' is already mapped to type '{existingType.FullName}' and cannot also be a retired type's GUID read as '{type.FullName}'.");

      _guidToLeafType.Add(retiredGuid, type);
      _retiredGuidToReadAsType.Add(retiredGuid, type);
   }

   /// <summary>How one assembly's types get their persisted identity. Two declarations naming one assembly must agree.</summary>
   enum AssemblyTypeIdentityStrategy
   {
      /// <summary>The assembly's <see cref="IAssemblyTypeMapper"/> declares a GUID per type; persisted identity is that GUID.</summary>
      MappedToDeclaredGuids,

      /// <summary>The assembly's type names are persisted unchanged.</summary>
      StableTypeNames
   }
}
