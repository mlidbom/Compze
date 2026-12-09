using Compze.Must;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Teventive.Specifications.In_a_consumers_build;

public class A_class_implementing_a_taggregates_tevent
{
   [XF] public async Task that_does_not_derive_from_TaggregateTevent_gets_CompzeTeventive0004_at_its_name() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AUser + """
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
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AUser + """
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
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AUser + """
                                                                                 public class RenamedByAnImport(string name) : TaggregateTevent, IUserTevent.Profile.Renamed
                                                                                 {
                                                                                    public string Name { get; } = name;
                                                                                 }
                                                                                 """))
     .Must().SequenceEqual(["CompzeTeventive0004 at RenamedByAnImport"]);

   [XF] public async Task in_another_assembly_than_the_hierarchy_gets_CompzeTeventive0005_at_its_name() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AUser, inAnotherAssembly: """
                                                                                                    public sealed class TitlesChanged : UserTevent, IUserTevent.Profile
                                                                                                    {
                                                                                                    }
                                                                                                    """))
     .Must().SequenceEqual(["CompzeTeventive0005 at TitlesChanged"]);

   [XF] public async Task of_a_taggregate_inheriting_another_in_another_assembly_gets_none() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AnAnimalAndACatInheritingIt, inAnotherAssembly: """
                                                                                                                          public interface IDogTevent : IAnimalTevent;

                                                                                                                          public class DogTevent : AnimalTevent, IDogTevent;

                                                                                                                          public class Dog : Animal
                                                                                                                          {
                                                                                                                             static readonly TeventRouting<Dog, IAnimalTevent> DogAppliers = AnimalAppliers.Extend<Dog>(_ => {});
                                                                                                                             protected override TeventRouting TeventAppliers => DogAppliers;

                                                                                                                             public Dog(TaggregateDependencies dependencies) : base(dependencies) {}
                                                                                                                          }
                                                                                                                          """))
     .Must().BeEmpty();

   [XF] public async Task of_a_taggregate_inheriting_another_that_does_not_derive_from_the_inherited_taggregates_tevent_class_gets_CompzeTeventive0004_at_its_name() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AnAnimalAndACatInheritingIt + """
                                                                                                      public class Hissed : TaggregateTevent, ICatTevent;
                                                                                                      """))
     .Must().SequenceEqual(["CompzeTeventive0004 at Hissed"]);

   [XF] public async Task that_implements_two_tevent_interfaces_of_one_hierarchy_that_extend_its_root_from_a_class_nested_in_it_gets_none_of_the_warnings_of_a_tevent_class() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling("""
                                                            public interface IUserTevent : ITaggregateTevent
                                                            {
                                                               public static class PropertyUpdated
                                                               {
                                                                  public interface Email : IUserTevent;
                                                                  public interface Password : IUserTevent;
                                                               }
                                                            }

                                                            public abstract class UserTevent : TaggregateTevent, IUserTevent
                                                            {
                                                               public class Registered : UserTevent, IUserTevent.PropertyUpdated.Email, IUserTevent.PropertyUpdated.Password;
                                                            }
                                                            """))
     .Must().SequenceEqual(["CompzeTeventive0002 at PropertyUpdated"]);

   [XF] public async Task that_implements_the_tevents_of_two_taggregates_gets_CompzeTeventive0006_at_its_name() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling(ConsumerCode.AUser + ConsumerCode.AnAnimalAndACatInheritingIt + """
                                                                                                                             public class BornAsAUser : AnimalTevent, IAnimalTevent.Born, IUserTevent.Profile;
                                                                                                                             """))
     .Must().SequenceEqual(["CompzeTeventive0006 at BornAsAUser"]);
}
