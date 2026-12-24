using Compze.Must;
using Compze.Tessaging.Abstractions.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Tessaging.Abstractions.Specifications.In_a_consumers_build.The_SDKs_warnings_that_tevents_break_on_purpose;

public class are_suppressed
{
   [XF] public async Task on_the_levels_of_a_tevent_hierarchy_and_on_the_tevent_classes_nested_in_the_tevent_classes_they_derive_from() =>
      (await ConsumerBuild.GetSdkWarningsAsync("""
                                               public interface IDisplayTevent : ITevent
                                               {
                                                  interface Connected : IDisplayTevent
                                                  {
                                                     string Name { get; }
                                                  }
                                               }

                                               public abstract class DisplayTevent : IDisplayTevent
                                               {
                                                  public class Connected(string name) : DisplayTevent, IDisplayTevent.Connected
                                                  {
                                                     public string Name { get; } = name;
                                                  }
                                               }
                                               """))
     .Must().SequenceEqual(["CA1034 at Connected is suppressed", "CA1715 at Connected is suppressed", "CA1034 at Connected is suppressed"]);

   [XF] public async Task as_CA1040_on_a_tevent_interface_without_members() =>
      (await ConsumerBuild.GetSdkWarningsAsync("public interface IConfigurationChanged : ITevent;"))
     .Must().SequenceEqual(["CA1040 at IConfigurationChanged is suppressed"]);
}
