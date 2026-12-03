using System.Reflection;
using System.Runtime.Loader;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Tests.Common.Wiring;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.Interning;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;

using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.Sql.TypeIdInterning;

/// <summary>
/// The interner persists a database-local <c>int</c> per conceptual type and links every persisted spelling of
/// that type to the one id. These specs resolve the engine-specific <see cref="ITypeIdInternerPersistence"/> for
/// the current matrix combo and layer separate interners over it, each with its own <see cref="ITypeMap"/>, to
/// simulate successive deployments that classify the same type differently against one shared database.
/// <para>The reclassification subject is a real mapped domain type. In one deployment its assembly is treated as
/// stable (it serialises as its assembly-qualified name); in another it keeps its declared GUID mapping (it
/// serialises as <c>"GUID, 0"</c>). The stable spelling resolves by reflection in any deployment, which is what
/// lets the two spellings be linked to one id.</para>
/// </summary>
public class TypeId_interning_specification : UniversalTestBase
{
   readonly IDependencyInjectionContainer _container = TestEnv.DIContainer.SetupTestingContainer(registrar => registrar.RequireIntegrationTestTypeMappings());

   ITypeIdInternerPersistence Persistence => _container.Resolve<ITypeIdInternerPersistence>();

   protected override void DisposeInternal() => _container.Dispose();

   //Two deployments of the same application, one before and one after the assembly was reclassified. Each builds its own
   //map: within one map the two strategies contradict each other, but across deployments the reclassification is the
   //very thing these specs are about.
   static ITypeMap StableDeployment() =>
      new TypeMapBuilder().UseStableNameStrategyForAssemblyContaining<CQRS.UserRegistered>().Build();

   static ITypeMap MappedDeployment() =>
      new TypeMapBuilder().MapTypesFromAssemblyContaining<AssemblyTypeMapper>().Build();

   ITypeIdInterner InternerOver(ITypeMap typeMap) => TypeIdInterner.For(Persistence, typeMap);

   static TypeId IdOf(ITypeMap map) => map.GetId(typeof(CQRS.UserRegistered));

   public class When_a_type_is_reclassified_from_stable_to_mapped : TypeId_interning_specification
   {
      [PCT] public void its_interned_id_is_unchanged()
      {
         var stableMap = StableDeployment();
         var idUnderStable = InternerOver(stableMap).GetOrInternId(IdOf(stableMap));

         var mappedMap = MappedDeployment();
         var idUnderMapped = InternerOver(mappedMap).GetOrInternId(IdOf(mappedMap));

         idUnderMapped.Must().Be(idUnderStable);
      }

      [PCT] public void data_written_under_the_stable_classification_still_resolves_after_the_change()
      {
         var stableMap = StableDeployment();
         var oldId = InternerOver(stableMap).GetOrInternId(IdOf(stableMap));

         // A fresh deployment with the type now mapped loads, links the new spelling, and resolves the id
         // stored under the old stable spelling back to the same .NET type.
         var current = InternerOver(MappedDeployment());
         current.GetTypeId(oldId).Type.Must().Be(typeof(CQRS.UserRegistered));
         current.TryGetTypeId(oldId, out var resolved).Must().BeTrue();
         resolved!.Type.Must().Be(typeof(CQRS.UserRegistered));
      }

      [PCT] public void an_assembly_load_failure_stops_interning_and_a_retry_uses_the_original_id()
      {
         var stableMap = StableDeployment();
         var originalId = InternerOver(stableMap).GetOrInternId(IdOf(stableMap));
         var mappedMap = MappedDeployment();
         var mappedId = IdOf(mappedMap);
         var interner = InternerOver(mappedMap);

         var brokenDeployment = new CannotLoadTheUserRegisteredAssembly();
         try
         {
            using(brokenDeployment.EnterContextualReflection())
               Invoking(() => interner.GetOrInternId(mappedId)).Must().Throw<FileLoadException>()
                       .Which.GetBaseException().Message.Must().Be(CannotLoadTheUserRegisteredAssembly.Failure);
         }
         finally
         {
            brokenDeployment.Unload();
         }

         Persistence.FindIdBySpelling(mappedId.CanonicalString).Must().BeNull();
         interner.GetOrInternId(mappedId).Must().Be(originalId);
         Persistence.FindIdBySpelling(mappedId.CanonicalString).Must().Be(originalId);
         InternerOver(MappedDeployment()).GetTypeId(originalId).Must().Be(mappedId);
      }

      sealed class CannotLoadTheUserRegisteredAssembly() : AssemblyLoadContext(isCollectible: true)
      {
         internal const string Failure = "The deployed assembly conflicts with the required version.";

         protected override Assembly? Load(AssemblyName assemblyName) =>
            assemblyName.Name == typeof(CQRS.UserRegistered).Assembly.GetName().Name ? throw new FileLoadException(Failure) : null;
      }
   }

   public class When_a_type_is_already_known : TypeId_interning_specification
   {
      [PCT] public void looking_up_its_ids_makes_no_storage_call_and_an_unknown_type_loads_the_tables_once()
      {
         var map = MappedDeployment();
         var observed = new CountingPersistence(Persistence);
         var interner = TypeIdInterner.For(observed, map);
         var known = IdOf(map);
         var id = interner.GetOrInternId(known);
         var calls = observed.Calls;
         interner.InternedIdsOf(known).Single().Must().Be(id);
         interner.GetTypeId(id).Must().Be(known);
         interner.GetOrInternId(known).Must().Be(id);
         observed.Calls.Must().Be(calls);
         interner.InternedIdsOf(map.GetId(typeof(DateOnly))).Count.Must().Be(0);
         observed.Calls.Must().Be(calls + 1);
      }

      sealed class CountingPersistence(ITypeIdInternerPersistence database) : ITypeIdInternerPersistence
      {
         readonly ITypeIdInternerPersistence _database = database;
         internal int Calls { get; private set; }
         public void EnsureInitialized() { Calls++; _database.EnsureInitialized(); }
         public InternerSnapshot LoadAll() { Calls++; return _database.LoadAll(); }
         public int? FindIdBySpelling(string spelling) { Calls++; return _database.FindIdBySpelling(spelling); }
         public T MutateUnderWriteLock<T>(Func<IInternerWriteSession, T> work) { Calls++; return _database.MutateUnderWriteLock(work); }
      }
   }

   public class When_a_stored_spelling_does_not_resolve_in_the_current_deployment : TypeId_interning_specification
   {
      // A type mapped to a GUID in one deployment, then read by a deployment that does not know that GUID
      // mapping (the signature of a mapping deployed together with — or removed before — the data that needs it).
      [PCT] public void resolving_its_id_throws_an_actionable_error()
      {
         var mappedMap = MappedDeployment();
         var id = InternerOver(mappedMap).GetOrInternId(IdOf(mappedMap));

         var current = InternerOver(StableDeployment());
         Invoking(() => current.GetTypeId(id)).Must().Throw<InvalidOperationException>();
         current.TryGetTypeId(id, out var unresolved).Must().BeFalse();
         unresolved.Must().BeNull();
      }
   }

   public class When_an_older_deployment_interns_a_stable_spelling_after_the_mapped_deployment_loaded : TypeId_interning_specification
   {
      readonly ITypeIdInterner _mapped;
      readonly TypeId _mappedId;
      readonly int _originalId;

      public When_an_older_deployment_interns_a_stable_spelling_after_the_mapped_deployment_loaded()
      {
         var mappedMap = MappedDeployment();
         _mapped = InternerOver(mappedMap);
         _mappedId = IdOf(mappedMap);
         _mapped.InternedIdsOf(_mappedId).Count.Must().Be(0);

         var stableMap = StableDeployment();
         _originalId = InternerOver(stableMap).GetOrInternId(IdOf(stableMap));
      }

      [PCT] public void a_type_filtered_read_finds_the_original_id_without_writing_a_spelling()
      {
         _mapped.InternedIdsOf(_mappedId).Single().Must().Be(_originalId);
         Persistence.FindIdBySpelling(_mappedId.CanonicalString).Must().BeNull();
      }

      [PCT] public void interning_the_mapped_spelling_links_it_to_the_original_id()
      {
         _mapped.GetOrInternId(_mappedId).Must().Be(_originalId);
         Persistence.FindIdBySpelling(_mappedId.CanonicalString).Must().Be(_originalId);
      }

      [PCT] public void reading_by_the_original_id_then_interning_still_links_the_mapped_spelling()
      {
         _mapped.GetTypeId(_originalId).Must().Be(_mappedId);
         _mapped.GetOrInternId(_mappedId).Must().Be(_originalId);
         Persistence.FindIdBySpelling(_mappedId.CanonicalString).Must().Be(_originalId);
      }
   }

   public class When_the_older_deployment_cannot_resolve_the_only_stored_spelling_of_the_same_name : TypeId_interning_specification
   {
      [PCT] public void it_refuses_to_mint_another_id()
      {
         var stableMap = StableDeployment();
         var stable = InternerOver(stableMap);
         var stableId = IdOf(stableMap);
         stable.InternedIdsOf(stableId).Count.Must().Be(0);

         var mappedMap = MappedDeployment();
         var originalId = InternerOver(mappedMap).GetOrInternId(IdOf(mappedMap));

         Invoking(() => stable.GetOrInternId(stableId)).Must().Throw<InvalidOperationException>();
         Persistence.FindIdBySpelling(stableId.CanonicalString).Must().BeNull();
         InternerOver(mappedMap).GetTypeId(originalId).Must().Be(IdOf(mappedMap));
      }
   }

   public class When_two_existing_ids_have_spellings_that_resolve_to_the_same_type : TypeId_interning_specification
   {
      [PCT] public void both_stored_ids_remain_readable()
      {
         var map = StableDeployment();
         var typeId = map.GetId(typeof(int));
         var interner = InternerOver(map);
         interner.InternedIdsOf(typeId).Count.Must().Be(0);

         // Recreate a database already split by two older deployments. Both framework assemblies forward Int32.
         var (first, second) = Persistence.MutateUnderWriteLock(session =>
            (session.InsertType(typeId.CanonicalString, "System.Int32, mscorlib"),
             session.InsertType(typeId.CanonicalString, "System.Int32, System.Runtime")));

         interner.GetTypeId(first).Must().Be(typeId);
         interner.GetTypeId(second).Must().Be(typeId);
      }
   }

   public class When_one_id_has_spellings_that_now_resolve_to_different_types : TypeId_interning_specification
   {
      [PCT] public void loading_reports_the_id_both_spellings_and_both_types()
      {
         var map = MappedDeployment();
         var mapped = IdOf(map);
         var other = map.GetId(typeof(string));
         var id = InternerOver(map).GetOrInternId(mapped);
         Persistence.MutateUnderWriteLock(session => { session.AddSpelling(id, other.CanonicalString); return id; });

         var error = Invoking(() => InternerOver(map).GetTypeId(id)).Must().Throw<InvalidOperationException>().Which;
         error.Message.Must().Contain($"id {id}");
         error.Message.Must().Contain(mapped.CanonicalString);
         error.Message.Must().Contain(other.CanonicalString);
         error.Message.Must().Contain(mapped.Type.ToString());
         error.Message.Must().Contain(other.Type.ToString());
      }
   }

   public class When_the_caller_gives_a_type_id_from_another_type_map : TypeId_interning_specification
   {
      [PCT] public void the_spelling_of_the_interners_own_map_is_durable()
      {
         var mapped = MappedDeployment();
         var originalId = InternerOver(mapped).GetOrInternId(IdOf(StableDeployment()));
         Persistence.FindIdBySpelling(IdOf(mapped).CanonicalString).Must().Be(originalId);
      }
   }

   public class When_an_id_was_never_interned : TypeId_interning_specification
   {
      [PCT] public void trying_to_resolve_it_reports_no_type()
      {
         InternerOver(StableDeployment()).TryGetTypeId(999999, out var missing).Must().BeFalse();
         missing.Must().BeNull();
      }

      [PCT] public void resolving_it_throws() =>
         Invoking(() => InternerOver(StableDeployment()).GetTypeId(999999)).Must().Throw<InvalidOperationException>();
   }

   public class When_stable_type_names_differ_only_in_case_or_accent : TypeId_interning_specification
   {
      interface IReceipt;
      interface IRECEIPT;
      interface IRéceipt;

      [PCT] public void case_distinguishes_stored_ids() => AssertDistinctIds(typeof(IRECEIPT));
      [PCT] public void accents_distinguish_stored_ids() => AssertDistinctIds(typeof(IRéceipt));

      void AssertDistinctIds(Type secondType)
      {
         var map = StableDeployment();
         var writer = InternerOver(map);
         var first = map.GetId(typeof(IReceipt));
         var second = map.GetId(secondType);
         var firstId = writer.GetOrInternId(first);
         writer.InternedIdsOf(second).Count.Must().Be(0);
         var secondId = writer.GetOrInternId(second);
         (firstId != secondId).Must().BeTrue();

         var reader = InternerOver(map);
         reader.GetTypeId(firstId).Must().Be(first);
         reader.GetTypeId(secondId).Must().Be(second);
      }
   }

   public class When_a_lookup_appends_a_space_to_a_stored_spelling : TypeId_interning_specification
   {
      [PCT] public void neither_the_ordinary_lookup_nor_the_write_locked_lookup_matches()
      {
         var map = StableDeployment();
         var typeId = IdOf(map);
         InternerOver(map).GetOrInternId(typeId);
         var padded = typeId.CanonicalString + " ";
         Persistence.FindIdBySpelling(padded).Must().BeNull();
         Persistence.MutateUnderWriteLock(session => session.FindBySpelling(padded)).Must().BeNull();
      }
   }
}
