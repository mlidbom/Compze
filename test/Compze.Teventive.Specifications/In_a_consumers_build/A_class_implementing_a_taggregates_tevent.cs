using Compze.Must;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Teventive.Specifications.In_a_consumers_build;

public class A_class_implementing_a_taggregates_tevent
{
   [XF] public async Task that_does_not_derive_from_TaggregateTevent_gets_CompzeTeventive0004_at_its_name() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.UserSource + """
                                                                                 public class FakeRenamed : IUserTevent.Profile.Renamed
                                                                                 {
                                                                                    public string Name => "Ada";
                                                                                    public int TaggregateVersion => 1;
                                                                                    public EntityId TaggregateId => EntityId.New();
                                                                                    public DateTimeOffset UtcTimeStamp => DateTimeOffset.UtcNow;
                                                                                 }
                                                                                 """))
     .Must().SequenceEqual(["CompzeTeventive0004 at FakeRenamed"]);

   [XF] public async Task that_is_a_struct_gets_CompzeTeventive0004_at_its_name() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.UserSource + """
                                                                                 public struct RenamedValue : IUserTevent.Profile.Renamed
                                                                                 {
                                                                                    public string Name => "Ada";
                                                                                    public int TaggregateVersion => 1;
                                                                                    public EntityId TaggregateId => EntityId.New();
                                                                                    public DateTimeOffset UtcTimeStamp => DateTimeOffset.UtcNow;
                                                                                 }
                                                                                 """))
     .Must().SequenceEqual(["CompzeTeventive0004 at RenamedValue"]);

   [XF] public async Task that_derives_from_TaggregateTevent_but_not_through_the_class_implementing_the_root_gets_CompzeTeventive0004_at_its_name() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.UserSource + """
                                                                                 public class RenamedByAnImport(string name) : TaggregateTevent, IUserTevent.Profile.Renamed
                                                                                 {
                                                                                    public string Name { get; } = name;
                                                                                 }
                                                                                 """))
     .Must().SequenceEqual(["CompzeTeventive0004 at RenamedByAnImport"]);

   [XF] public async Task in_another_assembly_than_its_taggregates_tevent_interfaces_gets_CompzeTeventive0005_at_its_name() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.UserSource, inAnotherAssembly: """
                                                                                                    public sealed class TitlesChanged : UserTevent, IUserTevent.Profile
                                                                                                    {
                                                                                                    }
                                                                                                    """))
     .Must().SequenceEqual(["CompzeTeventive0005 at TitlesChanged"]);

   [XF] public async Task of_a_taggregate_inheriting_another_in_another_assembly_gets_none() =>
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
                                                                                                                          }
                                                                                                                          """))
     .Must().BeEmpty();

   [XF] public async Task of_a_taggregate_inheriting_another_that_does_not_derive_from_the_inherited_taggregates_tevent_class_gets_CompzeTeventive0004_at_its_name() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.AnimalAndDerivedCatSource + """
                                                                                                      public class Hissed : TaggregateTevent, ICatTevent;
                                                                                                      """))
     .Must().SequenceEqual(["CompzeTeventive0004 at Hissed"]);

   [XF] public async Task that_implements_the_tevents_of_two_taggregates_gets_CompzeTeventive0004_and_CompzeTeventive0011_at_its_name() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.UserSource + ConsumerCode.AnimalAndDerivedCatSource + """
                                                                                                                             public class BornAsAUser : AnimalTevent, IAnimalTevent.Born, IUserTevent.Profile;
                                                                                                                             """))
     .Must().SequenceEqual(["CompzeTeventive0004 at BornAsAUser", "CompzeTeventive0011 at BornAsAUser"]);

   [XF] public async Task that_does_not_derive_from_the_class_implementing_the_root_receives_a_warning_to_derive_from_that_class() =>
      (await ConsumerBuild.GetTeventStructureWarningMessagesAsync(ConsumerCode.UserSource + """
                                                                                        public class RenamedByAnImport(string name) : TaggregateTevent, IUserTevent.Profile.Renamed
                                                                                        {
                                                                                           public string Name { get; } = name;
                                                                                        }
                                                                                        """))
     .Must().Satisfy(it => it.Count == 1 && it[0].Contains("If the taggregate is to publish 'RenamedByAnImport', derive it from 'UserTevent'.", StringComparison.Ordinal));

   [XF] public async Task of_a_taggregate_inheriting_another_receives_a_warning_to_derive_from_the_class_implementing_its_own_root() =>
      (await ConsumerBuild.GetTeventStructureWarningMessagesAsync(ConsumerCode.AnimalAndDerivedCatSource + """
                                                                                                             public class Hissed : TaggregateTevent, ICatTevent;
                                                                                                             """))
     .Must().Satisfy(it => it.Count == 1 && it[0].Contains("If the taggregate is to publish 'Hissed', derive it from 'CatTevent'.", StringComparison.Ordinal));
}
