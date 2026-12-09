using Compze.Must;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Teventive.Specifications.In_a_consumers_build;

public class A_tevent_interface_declared_outside_a_taggregates_tevent_hierarchy
{
   [XF] public async Task that_extends_one_of_its_levels_gets_CompzeTeventive0001_at_that_level() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AUser + """
                                                                                 public interface IRenamedByAnAdministrator : IUserTevent.Profile.Renamed;
                                                                                 """))
     .Must().SequenceEqual(["CompzeTeventive0001 at IUserTevent.Profile.Renamed"]);

   [XF] public async Task that_extends_one_of_its_levels_in_another_assembly_gets_CompzeTeventive0001_at_that_level() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AUser, inAnotherAssembly: """
                                                                                                    public interface ILatestTurnsChanged : IUserTevent.Profile;
                                                                                                    """))
     .Must().SequenceEqual(["CompzeTeventive0001 at IUserTevent.Profile"]);

   [XF] public async Task that_extends_one_of_its_levels_while_nested_in_a_class_gets_CompzeTeventive0001_at_that_level() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AUser + """
                                                                                 public static class UserProfiles
                                                                                 {
                                                                                    public interface IRenamedByAnAdministrator : IUserTevent.Profile.Renamed;
                                                                                 }
                                                                                 """))
     .Must().SequenceEqual(["CompzeTeventive0001 at IUserTevent.Profile.Renamed"]);

   [XF] public async Task that_extends_its_root_where_no_taggregate_inherits_its_taggregate_gets_CompzeTeventive0008_at_the_root() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AUser + """
                                                                                 public interface IUserImportedTevent : IUserTevent;
                                                                                 """))
     .Must().SequenceEqual(["CompzeTeventive0008 at IUserTevent"]);

   [XF] public async Task that_extends_its_root_in_another_assembly_where_no_taggregate_inherits_its_taggregate_gets_CompzeTeventive0008_at_the_root() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AUser, inAnotherAssembly: """
                                                                                                    public interface IUserImportedTevent : IUserTevent;
                                                                                                    """))
     .Must().SequenceEqual(["CompzeTeventive0008 at IUserTevent"]);

   [XF] public async Task that_extends_its_root_in_another_assembly_whose_taggregate_inherits_its_taggregate_gets_none() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AnAnimalAndACatInheritingIt, inAnotherAssembly: """
                                                                                                                          public interface IDogTevent : IAnimalTevent
                                                                                                                          {
                                                                                                                             interface Barked : IDogTevent;
                                                                                                                          }

                                                                                                                          public abstract class DogTevent : AnimalTevent, IDogTevent
                                                                                                                          {
                                                                                                                             public class Barked : DogTevent, IDogTevent.Barked;
                                                                                                                          }

                                                                                                                          public class Dog : Animal
                                                                                                                          {
                                                                                                                             static readonly TeventRouting<Dog, IAnimalTevent> DogAppliers = AnimalAppliers.Extend<Dog>(_ => {});
                                                                                                                             protected override TeventRouting TeventAppliers => DogAppliers;

                                                                                                                             public Dog(TaggregateDependencies dependencies) : base(dependencies) {}

                                                                                                                             public void Bark() => Publish(new DogTevent.Barked());
                                                                                                                          }
                                                                                                                          """))
     .Must().BeEmpty();

   [XF] public async Task that_extends_the_roots_of_two_taggregates_gets_CompzeTeventive0003_at_the_second() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AnAnimalAndACatInheritingIt + ConsumerCode.AUser + """
                                                                                                                             public interface ICatOwnerTevent : ICatTevent, IUserTevent;
                                                                                                                             """))
     .Must().SequenceEqual(["CompzeTeventive0003 at IUserTevent"]);
}
