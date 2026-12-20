using Compze.Must;
using Compze.Tests.Infrastructure.ConsumerProjects;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.xUnitBDD;
using static Compze.Teventive.Specifications.In_a_consumers_build.A_taggregates_tevent_interface_no_class_implements;

namespace Compze.Teventive.Specifications.In_a_consumers_build;

public class The_code_fix_of_a_tevent_interface_no_class_implements
{
   static ConsumerProject CreateUserWithRootClassOnly() => ConsumerProject.With(("IUserTevent.cs", TeventInterfaces), ("UserTevent.cs", RootTeventClass));

   [XF] public async Task is_offered_as_adding_the_tevent_class_named_as_it_will_be_nested() =>
      (await CreateUserWithRootClassOnly().GetCodeFixTitlesAsync("Renamed"))
     .Must().SequenceEqual(["Add the tevent class 'UserTevent.Profile.Renamed'"]);

   [XF] public async Task adds_its_class_and_the_abstract_class_of_each_interface_it_is_nested_in_that_has_none_before_the_end_of_the_class_they_are_nested_in() =>
      (await (await CreateUserWithRootClassOnly().ApplyCodeFixAsync("Renamed")).GetFileTextAsync("UserTevent.cs"))
     .Must().Be("""
                using Compze.Abstractions;
                using Compze.Teventive.Taggregates.Tevents;

                namespace Consumer;

                public abstract class UserTevent : TaggregateTevent, IUserTevent
                {
                   protected UserTevent() {}
                   protected UserTevent(EntityId userId) : base(userId) {}

                   public abstract class Profile : UserTevent, IUserTevent.Profile
                   {
                      public class Renamed(string name) : Profile, IUserTevent.Profile.Renamed
                      {
                         public string Name { get; } = name;
                      }
                   }
                }
                """);

   [XF] public async Task gives_the_class_of_a_created_tevent_the_taggregates_id_for_the_constructor_that_takes_it() =>
      (await (await CreateUserWithRootClassOnly().ApplyCodeFixAsync("Registered")).GetFileTextAsync("UserTevent.cs"))
     .Must().Be("""
                using Compze.Abstractions;
                using Compze.Teventive.Taggregates.Tevents;

                namespace Consumer;

                public abstract class UserTevent : TaggregateTevent, IUserTevent
                {
                   protected UserTevent() {}
                   protected UserTevent(EntityId userId) : base(userId) {}

                   public class Registered(EntityId userId, string email) : UserTevent(userId), IUserTevent.Registered
                   {
                      public string Email { get; } = email;
                   }
                }
                """);

   [XF] public async Task changes_no_character_of_the_file_it_adds_to_only_adds() =>
      (await (await CreateUserWithRootClassOnly().ApplyCodeFixAsync("Renamed")).GetFileTextAsync("UserTevent.cs"))
     .Must().Satisfy(it => it.StartsWith(RootTeventClass[..^1], StringComparison.Ordinal) && it[^1] == RootTeventClass[^1]);

   [XF] public async Task adds_the_roots_class_too_in_a_new_file_beside_the_interfaces_where_the_root_has_none() =>
      (await (await ConsumerProject.With(("IUserTevent.cs", TeventInterfaces)).ApplyCodeFixAsync("Renamed")).GetFileTextAsync("UserTevent.cs"))
     .Must().Be("""
                using Compze.Teventive.Taggregates.Tevents;
                using Compze.Abstractions;

                namespace Consumer;

                public abstract class UserTevent : TaggregateTevent, IUserTevent
                {
                   protected UserTevent() {}
                   protected UserTevent(EntityId userId) : base(userId) {}

                   public abstract class Profile : UserTevent, IUserTevent.Profile
                   {
                      public class Renamed(string name) : Profile, IUserTevent.Profile.Renamed
                      {
                         public string Name { get; } = name;
                      }
                   }
                }

                """);

   [XF] public async Task leaves_the_interfaces_file_as_it_was() =>
      (await (await CreateUserWithRootClassOnly().ApplyCodeFixAsync("Renamed")).GetFileTextAsync("IUserTevent.cs"))
     .Must().Be(TeventInterfaces);

   [XF] public async Task is_not_offered_where_the_name_of_the_class_is_taken() =>
      (await ConsumerProject.With(("IUserTevent.cs", TeventInterfaces),
                                  ("UserTevent.cs", RootTeventClass.Replace("protected UserTevent() {}", "protected UserTevent() {}\n   public static int Profile => 0;", StringComparison.Ordinal)))
                            .GetCodeFixTitlesAsync("Renamed"))
     .Must().BeEmpty();

   public class applied_to_every_warning_at_once
   {
      readonly Task<ConsumerProject> _fixed = CreateUserWithRootClassOnly().ApplyFixAllAsync();

      [XF] public async Task adds_the_class_of_each_and_nests_those_of_one_level_in_one_class_of_it() =>
         (await (await _fixed).GetFileTextAsync("UserTevent.cs"))
        .Must().Be("""
                   using Compze.Abstractions;
                   using Compze.Teventive.Taggregates.Tevents;

                   namespace Consumer;

                   public abstract class UserTevent : TaggregateTevent, IUserTevent
                   {
                      protected UserTevent() {}
                      protected UserTevent(EntityId userId) : base(userId) {}

                      public class Registered(EntityId userId, string email) : UserTevent(userId), IUserTevent.Registered
                      {
                         public string Email { get; } = email;
                      }

                      public abstract class Profile : UserTevent, IUserTevent.Profile
                      {
                         public class Renamed(string name) : Profile, IUserTevent.Profile.Renamed
                         {
                            public string Name { get; } = name;
                         }

                         public class Described(string description) : Profile, IUserTevent.Profile.Described
                         {
                            public string Description { get; } = description;
                         }
                      }
                   }
                   """);

      [XF] public async Task leaves_a_project_that_compiles_with_no_warning_of_the_structure_of_tevents() =>
         new { Errors = await (await _fixed).GetErrorsAsync(), Warnings = await (await _fixed).GetWarningsAsync() }
           .Must().Satisfy(it => it.Errors.Count == 0 && it.Warnings.Count == 0);
   }
}
