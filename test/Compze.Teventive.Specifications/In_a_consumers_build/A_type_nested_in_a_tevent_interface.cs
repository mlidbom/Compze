using Compze.Must;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Teventive.Specifications.In_a_consumers_build;

/// <summary>In a taggregate's tevent interface. Compze.Tessaging.Abstractions.Specifications specifies every other tevent interface, whose package's analyzer<br/>
/// this is.</summary>
public class A_type_nested_in_a_tevent_interface
{
   [XF] public async Task that_is_an_interface_that_is_no_tevent_in_a_taggregates_tevent_interface_gets_CompzeTeventive0014_at_its_name() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync("""
                                                            public interface IUserTevent : ITaggregateTevent
                                                            {
                                                               interface INameRules;

                                                               interface Renamed : IUserTevent;
                                                            }
                                                            """))
     .Must().SequenceEqual(["CompzeTeventive0014 at INameRules"]);
}
