using Compze.Must;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Teventive.Specifications.In_a_consumers_build;

public class No_root_without_levels
{
   [XF] public async Task a_base_taggregate_receives_a_warning_to_pull_up_shared_tevents_before_suppressing_the_warning() =>
      (await ConsumerBuild.GetTeventStructureWarningMessagesAsync("public interface IAnimalTevent : ITaggregateTevent;"))
     .Single().Must().Contain("If 'IAnimalTevent' is the root of a base taggregate, pull up into it the tevents that the taggregates inheriting it share. Suppress this warning only if that base taggregate truly publishes nothing.");

   [XF] public async Task a_root_with_levels_nested_in_it_gets_none() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.UserSource)).Must().BeEmpty();

   [XF] public async Task a_hierarchy_declared_flat_gets_CompzeTeventive0010_at_each_of_its_interfaces() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync("""
                                                            public interface IUserTevent : ITaggregateTevent;
                                                            public interface IUserRegistered : IUserTevent;
                                                            public interface IUserRenamed : IUserTevent;
                                                            """))
     .Must().SequenceEqual(["CompzeTeventive0010 at IUserTevent", "CompzeTeventive0010 at IUserRegistered", "CompzeTeventive0010 at IUserRenamed"]);

   [XF] public async Task the_root_of_a_taggregate_inheriting_another_without_tevents_of_its_own_gets_CompzeTeventive0010_at_its_name() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.AnimalAndDerivedCatSource + """
                                                                                                      public interface IDogTevent : IAnimalTevent;
                                                                                                      """))
     .Must().SequenceEqual(["CompzeTeventive0010 at IDogTevent"]);

   [XF] public async Task the_root_of_a_taggregate_inheriting_another_in_another_assembly_with_levels_gets_none() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.AnimalAndDerivedCatSource, inAnotherAssembly: """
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
}
