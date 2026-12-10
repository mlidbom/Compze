using Compze.Must;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Teventive.Specifications.In_a_consumers_build;

public class A_type_nested_in_a_level_of_a_taggregates_tevent_hierarchy
{
   [XF] public async Task an_interface_that_extends_no_tevent_interface_gets_CompzeTeventive0002_at_its_name() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling("""
                                                            public interface IUserTevent : ITaggregateTevent
                                                            {
                                                               interface INameRules;
                                                            }
                                                            """))
     .Must().SequenceEqual(["CompzeTeventive0002 at INameRules"]);

   [XF] public async Task an_interface_that_extends_only_Compzes_tevent_interfaces_gets_CompzeTeventive0002_at_its_name() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling("""
                                                            public interface IUserTevent : ITaggregateTevent
                                                            {
                                                               interface Registered : ITaggregateCreatedTevent;
                                                            }
                                                            """))
     .Must().SequenceEqual(["CompzeTeventive0002 at Registered"]);

   [XF] public async Task a_class_gets_CompzeTeventive0002_at_its_name_and_neither_the_tevent_interfaces_in_it_nor_the_levels_extending_them_get_any() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling("""
                                                            public interface IUserTevent : ITaggregateTevent
                                                            {
                                                               public static class PropertyUpdated
                                                               {
                                                                  public interface Email : IUserTevent;
                                                               }

                                                               interface ChangedEmail : IUserTevent, PropertyUpdated.Email;
                                                            }
                                                            """))
     .Must().SequenceEqual(["CompzeTeventive0002 at PropertyUpdated"]);

   [XF] public async Task an_interface_that_extends_another_level_below_the_level_it_is_nested_in_gets_none() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling("""
                                                            public interface IUserTevent : ITaggregateTevent
                                                            {
                                                               interface LoginAttempted : IUserTevent;
                                                               interface LoggedIn : LoginAttempted;
                                                            }
                                                            """))
     .Must().BeEmpty();

   [XF] public async Task an_interface_that_extends_the_level_it_is_nested_in_and_another_level_of_the_hierarchy_gets_none() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling("""
                                                            public interface IUserTevent : ITaggregateTevent
                                                            {
                                                               interface Profile : IUserTevent;
                                                               interface Renamed : IUserTevent, Profile;
                                                            }
                                                            """))
     .Must().BeEmpty();

   [XF] public async Task an_interface_that_extends_a_level_of_another_taggregates_hierarchy_gets_CompzeTeventive0003_at_that_level() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AUser + """
                                                                                 public interface IAccountTevent : ITaggregateTevent
                                                                                 {
                                                                                    interface Closed : IAccountTevent, IUserTevent.Profile;
                                                                                 }
                                                                                 """))
     .Must().SequenceEqual(["CompzeTeventive0003 at IUserTevent.Profile"]);

   [XF] public async Task an_interface_that_extends_the_root_of_another_taggregates_hierarchy_gets_CompzeTeventive0003_at_that_root() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AUser + """
                                                                                 public interface IAccountTevent : ITaggregateTevent
                                                                                 {
                                                                                    interface Closed : IAccountTevent, IUserTevent;
                                                                                 }
                                                                                 """))
     .Must().SequenceEqual(["CompzeTeventive0003 at IUserTevent"]);

   [XF] public async Task an_interface_of_a_taggregate_inheriting_another_that_extends_a_level_of_the_inherited_taggregates_hierarchy_gets_none() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AnAnimalAndACatInheritingIt.Replace("interface Meowed : ICatTevent;",
                                                                                                           "interface Meowed : ICatTevent; interface Reborn : ICatTevent, IAnimalTevent.Born;",
                                                                                                           StringComparison.Ordinal)))
     .Must().BeEmpty();

   [XF] public async Task an_interface_of_an_inherited_taggregate_that_extends_a_level_of_an_inheriting_taggregates_hierarchy_gets_CompzeTeventive0003_at_that_level() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AnAnimalAndACatInheritingIt.Replace("interface Born : IAnimalTevent, ITaggregateCreatedTevent;",
                                                                                                           "interface Born : IAnimalTevent, ITaggregateCreatedTevent; interface Purred : IAnimalTevent, ICatTevent.Meowed;",
                                                                                                           StringComparison.Ordinal)))
     .Must().SequenceEqual(["CompzeTeventive0003 at ICatTevent.Meowed"]);
}
