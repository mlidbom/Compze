using Compze.Must;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Teventive.Specifications.In_a_consumers_build;

public class A_taggregates_tevent_interface_other_than_its_root
{
   [XF] public async Task nested_in_the_root_in_the_level_it_extends_gets_none() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.UserSource)).Must().BeEmpty();

   [XF] public async Task not_nested_in_the_root_gets_CompzeTeventive0001_at_the_level_it_extends() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.UserSource + """
                                                                                 public interface IRenamedByAnAdministrator : IUserTevent.Profile.Renamed;
                                                                                 """))
     .Must().SequenceEqual(["CompzeTeventive0001 at IUserTevent.Profile.Renamed"]);

   [XF] public async Task not_nested_in_the_root_in_another_assembly_gets_CompzeTeventive0001_at_the_level_it_extends() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.UserSource, inAnotherAssembly: """
                                                                                                    public interface ILatestTurnsChanged : IUserTevent.Profile;
                                                                                                    """))
     .Must().SequenceEqual(["CompzeTeventive0001 at IUserTevent.Profile"]);

   [XF] public async Task nested_in_a_class_outside_the_root_gets_CompzeTeventive0001_at_the_level_it_extends_and_CompzeTeventive0013_at_its_name() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.UserSource + """
                                                                                 public static class UserProfiles
                                                                                 {
                                                                                    public interface IRenamedByAnAdministrator : IUserTevent.Profile.Renamed;
                                                                                 }
                                                                                 """))
     .Must().SequenceEqual(["CompzeTeventive0013 at IRenamedByAnAdministrator", "CompzeTeventive0001 at IUserTevent.Profile.Renamed"]);

   [XF] public async Task declared_flat_beside_the_root_gets_CompzeTeventive0010_at_its_name() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.UserSource + """
                                                                                 public interface IUserImportedTevent : IUserTevent;
                                                                                 """))
     .Must().SequenceEqual(["CompzeTeventive0010 at IUserImportedTevent"]);
}
