using Compze.Must;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.Tests.Infrastructure.ConsumerProjects;
using Compze.xUnitBDD;

namespace Compze.Teventive.Specifications.In_a_consumers_build;

public class A_reference_to_a_nested_tevent_interface
{
   const string Hierarchy = """
      using Compze.Tessaging.TessageTypes;
      namespace Accounts;

      public interface IAccountTevent : ITevent
      {
         public interface Profile : IAccountTevent
         {
            public interface Renamed : Profile;
         }

         public interface Opened : IAccountTevent;
         string Inside(Profile.Renamed renamed);
      }
      """;

   const string Observer = """
      using Accounts;
      using static Accounts.IAccountTevent.Profile;
      using Account = Accounts.IAccountTevent;
      using ProfileAlias = Accounts.IAccountTevent.Profile;
      using RenamedAlias = Accounts.IAccountTevent.Profile.Renamed;
      namespace Observers;

      interface IObserver : IAccountTevent
      {
         void Observe(Renamed fromStatic, Account.Opened fromRootAlias, ProfileAlias.Renamed fromMiddleAlias,
                      RenamedAlias fromLeafAlias, Profile.Renamed inherited, IAccountTevent.Profile.Renamed whole);
         const string Event = nameof(ProfileAlias.Renamed);
      }
      """;

   static ConsumerProject Project(string code) => ConsumerProject.With(("IAccountTevent.cs", Hierarchy), ("Observer.cs", code));

   [XF] public async Task a_generic_tevent_in_a_referenced_project_is_checked() =>
      (await GetReferencedHierarchyWarningsAsync(referenceBuiltAssembly: false)).Must().SequenceEqual(["CompzeTeventive0017 at @Changed<int>"]);

   [XF] public async Task a_generic_tevent_in_a_referenced_dll_is_checked() =>
      (await GetReferencedHierarchyWarningsAsync(referenceBuiltAssembly: true)).Must().SequenceEqual(["CompzeTeventive0017 at @Changed<int>"]);

   static Task<IReadOnlyList<string>> GetReferencedHierarchyWarningsAsync(bool referenceBuiltAssembly) =>
      ConsumerBuild.GetTeventStructureWarningsAsync("""
         namespace Accounts;
         public interface IAccountTevent : ITevent { interface Changed<T> : IAccountTevent; }
         """, inAnotherAssembly: """
         using static Accounts.IAccountTevent;
         interface IObserver { void Observe(@Changed<int> changed, Accounts.IAccountTevent.Changed<int> whole); }
         """, referenceBuiltAssembly);

   [XF] public async Task a_global_alias_in_another_file_and_a_namespace_local_alias_both_get_the_whole_nesting()
   {
      var project = ConsumerProject.With(("Accounts.cs", Hierarchy),
                                         ("Aliases.g.cs", "global using @change = Accounts.IAccountTevent.Profile.Renamed;"),
                                         ("Observer.cs", """
                                            namespace Observers
                                            {
                                               using local = Accounts.IAccountTevent.Profile.Renamed;
                                               interface IObserver { void Observe(@change first, local second); }
                                            }
                                            """));
      (await project.GetWarningsAsync()).Must().SequenceEqual(["CompzeTeventive0017 at @change", "CompzeTeventive0017 at local"]);
      (await (await project.ApplyFixAllAsync("CompzeTeventive0017")).GetWarningsAsync()).Must().BeEmpty();
   }

   [XF] public async Task warns_at_shortened_references_in_type_and_expression_syntax() =>
      (await Project(Observer).GetWarningsAsync()).Must().SequenceEqual([
         "CompzeTeventive0017 at Renamed", "CompzeTeventive0017 at Account.Opened", "CompzeTeventive0017 at ProfileAlias.Renamed",
         "CompzeTeventive0017 at RenamedAlias", "CompzeTeventive0017 at Profile.Renamed", "CompzeTeventive0017 at ProfileAlias.Renamed"
      ]);

   [XF] public async Task fixing_all_references_writes_the_whole_nesting_at_each_use()
   {
      var corrected = await Project(Observer).ApplyFixAllAsync("CompzeTeventive0017");
      (await corrected.GetFileTextAsync("Observer.cs")).Must().Be(Observer.Replace("Renamed fromStatic", "IAccountTevent.Profile.Renamed fromStatic", StringComparison.Ordinal)
                                                                  .Replace("Account.Opened", "IAccountTevent.Opened", StringComparison.Ordinal)
                                                                  .Replace("ProfileAlias.Renamed", "IAccountTevent.Profile.Renamed", StringComparison.Ordinal)
                                                                  .Replace("RenamedAlias fromLeafAlias", "IAccountTevent.Profile.Renamed fromLeafAlias", StringComparison.Ordinal)
                                                                  .Replace("Profile.Renamed inherited", "IAccountTevent.Profile.Renamed inherited", StringComparison.Ordinal));
      (await corrected.GetWarningsAsync()).Must().BeEmpty();
   }

   [XF] public async Task a_fix_preserves_the_original_type_when_another_root_has_the_same_sname()
   {
      var corrected = await Project("""
         using EventAlias = Accounts.IAccountTevent.Profile.Renamed;
         namespace Observers;
         interface IAccountTevent;
         interface IObserver { void Observe(EventAlias renamed); }
         """).ApplyCodeFixAsync("EventAlias");
      (await corrected.GetFileTextAsync("Observer.cs")).Must().Contain("Observe(global::Accounts.IAccountTevent.Profile.Renamed renamed)");
      (await corrected.GetWarningsAsync()).Must().BeEmpty();
   }

   [XF] public async Task a_fix_preserves_generic_arguments_and_fixes_references_inside_them()
   {
      var project = Project("""
         using Accounts;
         using Compze.Tessaging.TessageTypes;
         using static Observers.IChanges;
         using RenamedAlias = Accounts.IAccountTevent.Profile.Renamed;
         namespace Observers;
         public interface IChanges : ITevent
         {
            public interface Changed<T> : IChanges;
         }
         interface IObserver { void Observe(Changed</* payload */ RenamedAlias> changed); }
         """);
      (await project.GetWarningsAsync()).Must().SequenceEqual(["CompzeTeventive0017 at Changed</* payload */ RenamedAlias>", "CompzeTeventive0017 at RenamedAlias"]);
      var corrected = await project.ApplyFixAllAsync("CompzeTeventive0017");
      (await corrected.GetFileTextAsync("Observer.cs")).Must().Contain("Observe(IChanges.Changed</* payload */ IAccountTevent.Profile.Renamed> changed)");
      (await corrected.GetWarningsAsync()).Must().BeEmpty();
   }

   [XF] public async Task an_inherited_level_written_through_a_different_root_is_qualified_by_its_declaring_root()
   {
      var project = Project("""
         using Accounts;
         namespace Observers;
         interface IObserver : IAccountTevent
         {
            void Observe(IObserver.Profile.Renamed inherited);
         }
         """);
      var corrected = await project.ApplyCodeFixAsync("IObserver.Profile.Renamed");
      (await corrected.GetFileTextAsync("Observer.cs")).Must().Contain("Observe(IAccountTevent.Profile.Renamed inherited)");
      (await corrected.GetWarningsAsync()).Must().BeEmpty();
   }

   [XF] public async Task a_documentation_link_to_a_nested_tevent_interface_gets_its_whole_nesting()
   {
      var project = Project("""
         using Accounts;
         using static Accounts.IAccountTevent;
         namespace Observers;
         /// <summary>Handles <see cref="Profile.Renamed"/>.</summary>
         interface IObserver;
         """);
      var corrected = await project.ApplyCodeFixAsync("Profile.Renamed");
      (await corrected.GetFileTextAsync("Observer.cs")).Must().Contain("""<see cref="IAccountTevent.Profile.Renamed"/>""");
      (await corrected.GetWarningsAsync()).Must().BeEmpty();
   }

   [XF] public async Task fixing_an_inherited_reference_replaces_the_whole_qualifier_including_its_type_argument()
   {
      var project = Project("""
         using Accounts;
         using EventAlias = Accounts.IAccountTevent.Profile.Renamed;
         namespace Observers;
         interface IDerived<T> : IAccountTevent;
         interface IObserver { void Observe(IDerived<EventAlias>.Opened opened); }
         """);
      var corrected = await project.ApplyFixAllAsync("CompzeTeventive0017");
      (await corrected.GetFileTextAsync("Observer.cs")).Must().Contain("Observe(IAccountTevent.Opened opened)");
      (await corrected.GetWarningsAsync()).Must().BeEmpty();
   }

   [XF] public async Task a_closed_generic_root_retains_its_type_argument_when_an_alias_uses_its_sname()
   {
      var project = Project("""
         using IChanges = Observers.IChanges<string>;
         using Compze.Tessaging.TessageTypes;
         namespace Observers;
         public interface IChanges<T> : ITevent { public interface Changed : IChanges<T>; }
         interface IObserver { void Observe(IChanges.Changed changed); }
         """);
      var corrected = await project.ApplyCodeFixAsync("IChanges.Changed");
      (await corrected.GetFileTextAsync("Observer.cs")).Must().Contain("IChanges<string>.Changed changed");
      (await corrected.GetWarningsAsync()).Must().BeEmpty();
   }

   [XF] public async Task a_namespace_alias_may_qualify_the_whole_nesting_and_var_may_infer_it()
   {
      (await Project("""
         using Domain = Accounts;
         namespace Observers;
         class Observer
         {
            public static void Observe(Domain::IAccountTevent.Profile.Renamed renamed) { var same = renamed; }
         }
         """).GetWarningsAsync()).Must().BeEmpty();
   }
}
