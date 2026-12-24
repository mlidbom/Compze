using Compze.Must;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Teventive.Specifications.In_a_consumers_build;

/// <summary>In a taggregate's tevent interface. Compze.Tessaging.Abstractions.Specifications specifies every other tevent interface, whose package's analyzer<br/>
/// this is.</summary>
public class A_tevent_interface_nested_in_a_type
{
   [XF] public async Task that_is_a_class_nested_in_a_taggregates_tevent_interface_gets_CompzeTeventive0013_at_its_name() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync("""
                                                            public interface IUserTevent : ITaggregateTevent
                                                            {
                                                               public static class PropertyUpdated
                                                               {
                                                                  public interface Email : IUserTevent;
                                                               }

                                                               interface ChangedEmail : IUserTevent, PropertyUpdated.Email;
                                                            }
                                                            """))
     .Must().SequenceEqual(["CompzeTeventive0013 at Email"]);
}
