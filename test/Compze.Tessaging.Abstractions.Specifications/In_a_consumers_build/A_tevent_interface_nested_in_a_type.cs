using Compze.Must;
using Compze.Tessaging.Abstractions.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Tessaging.Abstractions.Specifications.In_a_consumers_build;

public class A_tevent_interface_nested_in_a_type
{
   [XF] public async Task that_is_a_tevent_interface_gets_none() =>
      (await ConsumerBuild.GetTeventNestingWarningsAsync("""
                                                         public interface IDisplayTevent : ITevent
                                                         {
                                                            interface Connected : IDisplayTevent;
                                                         }
                                                         """))
     .Must().BeEmpty();

   [XF] public async Task that_is_a_class_gets_CompzeTeventive0013_at_its_name() =>
      (await ConsumerBuild.GetTeventNestingWarningsAsync("""
                                                         public static class Displays
                                                         {
                                                            public interface IDisplayTevent : ITevent;
                                                         }
                                                         """))
     .Must().SequenceEqual(["CompzeTeventive0013 at IDisplayTevent"]);

   [XF] public async Task that_is_an_interface_that_is_no_tevent_gets_CompzeTeventive0013_at_its_name() =>
      (await ConsumerBuild.GetTeventNestingWarningsAsync("""
                                                         public interface IDisplays
                                                         {
                                                            public interface IDisplayTevent : ITevent;
                                                         }
                                                         """))
     .Must().SequenceEqual(["CompzeTeventive0013 at IDisplayTevent"]);

   [XF] public async Task that_is_a_class_nested_in_a_tevent_interface_gets_CompzeTeventive0013_at_its_name() =>
      (await ConsumerBuild.GetTeventNestingWarningsAsync("""
                                                         public interface IDisplayTevent : ITevent
                                                         {
                                                            public static class Changed
                                                            {
                                                               public interface Resolution : IDisplayTevent;
                                                            }

                                                            interface Rotated : IDisplayTevent, Changed.Resolution;
                                                         }
                                                         """))
     .Must().SequenceEqual(["CompzeTeventive0013 at Resolution"]);
}
