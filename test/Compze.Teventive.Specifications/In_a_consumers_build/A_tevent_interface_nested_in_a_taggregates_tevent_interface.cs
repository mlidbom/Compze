using Compze.Must;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Teventive.Specifications.In_a_consumers_build;

public class A_tevent_interface_nested_in_a_taggregates_tevent_interface
{
   [XF] public async Task that_does_not_implement_it_gets_CompzeTeventive0002_at_its_name() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling("""
                                                            public interface IUserTevent : ITaggregateTevent
                                                            {
                                                               interface PropertyUpdated : IUserTevent
                                                               {
                                                                  interface Email : IUserTevent;
                                                               }
                                                            }
                                                            """))
     .Must().SequenceEqual(["CompzeTeventive0002 at Email"]);

   [XF] public async Task that_extends_only_Compzes_tevent_interfaces_gets_CompzeTeventive0002_at_its_name() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling("""
                                                            public interface IUserTevent : ITaggregateTevent
                                                            {
                                                               interface Registered : ITaggregateCreatedTevent;
                                                            }
                                                            """))
     .Must().SequenceEqual(["CompzeTeventive0002 at Registered"]);

   [XF] public async Task that_is_a_plain_tevent_gets_CompzeTeventive0002_at_its_name() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling("""
                                                            public interface IUserTevent : ITaggregateTevent
                                                            {
                                                               interface PropertyUpdated : IUserTevent
                                                               {
                                                                  interface Email : ITevent;
                                                               }
                                                            }
                                                            """))
     .Must().SequenceEqual(["CompzeTeventive0002 at Email"]);

   [XF] public async Task that_implements_it_through_another_level_gets_none() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling("""
                                                            public interface IUserTevent : ITaggregateTevent
                                                            {
                                                               interface LoginAttempted : IUserTevent;
                                                               interface LoggedIn : LoginAttempted;
                                                            }
                                                            """))
     .Must().BeEmpty();

   [XF] public async Task that_implements_it_and_another_level_gets_none() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling("""
                                                            public interface IUserTevent : ITaggregateTevent
                                                            {
                                                               interface Profile : IUserTevent;
                                                               interface Renamed : IUserTevent, Profile;
                                                            }
                                                            """))
     .Must().BeEmpty();
}
