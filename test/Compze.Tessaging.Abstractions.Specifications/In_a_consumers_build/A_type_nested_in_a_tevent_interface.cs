using Compze.Must;
using Compze.Tessaging.Abstractions.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Tessaging.Abstractions.Specifications.In_a_consumers_build;

public class A_type_nested_in_a_tevent_interface
{
   [XF] public async Task that_is_an_interface_that_is_no_tevent_gets_CompzeTeventive0014_at_its_name() =>
      (await ConsumerBuild.GetTeventNestingWarningsAsync("""
                                                         public interface IDisplayTevent : ITevent
                                                         {
                                                            interface INamed
                                                            {
                                                               string Name { get; }
                                                            }

                                                            interface Connected : IDisplayTevent, INamed;
                                                         }
                                                         """))
     .Must().SequenceEqual(["CompzeTeventive0014 at INamed"]);

   [XF] public async Task that_is_an_enum_or_a_class_gets_none() =>
      (await ConsumerBuild.GetTeventNestingWarningsAsync("""
                                                         public interface IDisplayTevent : ITevent
                                                         {
                                                            enum Orientation { Landscape, Portrait }

                                                            static class Names
                                                            {
                                                               public const string Primary = "Primary";
                                                            }

                                                            interface Rotated : IDisplayTevent
                                                            {
                                                               Orientation Orientation { get; }
                                                            }
                                                         }
                                                         """))
     .Must().BeEmpty();
}
