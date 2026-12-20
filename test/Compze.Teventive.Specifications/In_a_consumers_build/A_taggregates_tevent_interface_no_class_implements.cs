using Compze.Must;
using Compze.Tests.Infrastructure.ConsumerProjects;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Teventive.Specifications.In_a_consumers_build;

public class A_taggregates_tevent_interface_no_class_implements
{
   internal const string TeventInterfaces = """
                                         using Compze.Teventive.Taggregates.Tevents;

                                         namespace Consumer;

                                         public interface IUserTevent : ITaggregateTevent
                                         {
                                            interface Registered : IUserTevent, ITaggregateCreatedTevent
                                            {
                                               string Email { get; }
                                            }

                                            interface Profile : IUserTevent
                                            {
                                               interface Renamed : Profile
                                               {
                                                  string Name { get; }
                                               }

                                               interface Described : Profile
                                               {
                                                  string Description { get; }
                                               }
                                            }
                                         }
                                         """;

   internal const string RootTeventClass = """
                                         using Compze.Abstractions;
                                         using Compze.Teventive.Taggregates.Tevents;

                                         namespace Consumer;

                                         public abstract class UserTevent : TaggregateTevent, IUserTevent
                                         {
                                            protected UserTevent() {}
                                            protected UserTevent(EntityId userId) : base(userId) {}
                                         }
                                         """;

   [XF] public async Task with_no_tevent_interface_nested_in_it_gets_CompzeTeventive0015_at_its_name() =>
      (await ConsumerProject.With(("IUserTevent.cs", TeventInterfaces), ("UserTevent.cs", RootTeventClass)).GetWarningsAsync())
     .Must().SequenceEqual(["CompzeTeventive0015 at Registered", "CompzeTeventive0015 at Renamed", "CompzeTeventive0015 at Described"]);

   [XF] public async Task that_a_class_of_an_interface_nested_in_it_implements_gets_none() =>
      (await ConsumerProject.With(("IUserTevent.cs", TeventInterfaces),
                                  ("UserTevent.cs", RootTeventClass.Replace("""
                                                                             protected UserTevent(EntityId userId) : base(userId) {}
                                                                          """,
                                                                          """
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
                                                                          """, StringComparison.Ordinal)))
                             .GetWarningsAsync())
     .Must().BeEmpty();

   [XF] public async Task gets_a_warning_that_says_the_taggregate_can_never_publish_it_and_the_code_fix_adds_its_class() =>
      (await ConsumerProject.With(("IUserTevent.cs", TeventInterfaces), ("UserTevent.cs", RootTeventClass)).GetWarningMessagesAsync())[0]
     .Must().Be("'IUserTevent.Registered' is a tevent of the taggregate whose tevents 'IUserTevent' roots, and no class implements it: the taggregate publishes only instances of its tevent classes, so it can never publish 'IUserTevent.Registered', and a subscriber to it never gets one. "
              + "Add the tevent class of 'IUserTevent.Registered', which declares it and derives from the tevent class of the interface it is nested in. The code fix adds it, with a property for each of 'IUserTevent.Registered''s.");
}
