using Compze.Must;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Teventive.Specifications.In_a_consumers_build;

public class A_taggregates_tevent_interface_extending_another_taggregates
{
   [XF] public async Task level_gets_CompzeTeventive0003_at_that_level() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.UserSource + """
                                                                                 public interface IAccountTevent : ITaggregateTevent
                                                                                 {
                                                                                    interface Closed : IAccountTevent, IUserTevent.Profile;
                                                                                 }
                                                                                 """))
     .Must().SequenceEqual(["CompzeTeventive0003 at IUserTevent.Profile"]);

   [XF] public async Task root_gets_CompzeTeventive0003_at_that_root() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.UserSource + """
                                                                                 public interface IAccountTevent : ITaggregateTevent
                                                                                 {
                                                                                    interface Merged : IAccountTevent, IUserTevent;
                                                                                 }
                                                                                 """))
     .Must().SequenceEqual(["CompzeTeventive0003 at IUserTevent"]);

   [XF] public async Task level_where_its_taggregate_inherits_that_taggregate_gets_none() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.AnimalAndDerivedCatSource.Replace("interface Meowed : ICatTevent;",
                                                                                                           "interface Meowed : ICatTevent; interface Reborn : ICatTevent, IAnimalTevent.Born;",
                                                                                                           StringComparison.Ordinal)))
     .Must().BeEmpty();

   [XF] public async Task level_where_that_taggregate_inherits_its_taggregate_gets_CompzeTeventive0003_at_that_level() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.AnimalAndDerivedCatSource.Replace("interface Born : IAnimalTevent, ITaggregateCreatedTevent;",
                                                                                                           "interface Born : IAnimalTevent, ITaggregateCreatedTevent; interface Purred : IAnimalTevent, ICatTevent.Meowed;",
                                                                                                           StringComparison.Ordinal)))
     .Must().SequenceEqual(["CompzeTeventive0003 at ICatTevent.Meowed"]);

   [XF] public async Task level_through_a_tevent_interface_declared_outside_its_root_gets_CompzeTeventive0003_at_that_interface() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.UserSource + """
                                                                                 public interface IRenamedByAnAdministrator : IUserTevent.Profile.Renamed;

                                                                                 public interface IAccountTevent : ITaggregateTevent
                                                                                 {
                                                                                    interface Renamed : IAccountTevent, IRenamedByAnAdministrator;
                                                                                 }
                                                                                 """))
     .Must().SequenceEqual(["CompzeTeventive0001 at IUserTevent.Profile.Renamed", "CompzeTeventive0003 at IRenamedByAnAdministrator"]);
}
