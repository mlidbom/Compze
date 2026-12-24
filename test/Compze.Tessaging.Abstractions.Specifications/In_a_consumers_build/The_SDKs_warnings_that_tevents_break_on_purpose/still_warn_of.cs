using Compze.Must;
using Compze.Tessaging.Abstractions.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Tessaging.Abstractions.Specifications.In_a_consumers_build.The_SDKs_warnings_that_tevents_break_on_purpose;

public class still_warn_of
{
   [XF] public async Task an_interface_without_its_I_that_is_no_level_of_a_tevent_hierarchy() =>
      (await ConsumerBuild.GetSdkWarningsAsync("""
                                               public interface DisplayTevent : ITevent
                                               {
                                                  string Name { get; }
                                               }
                                               """))
     .Must().SequenceEqual(["CA1715 at DisplayTevent warns"]);

   [XF] public async Task a_nested_interface_without_its_I_that_is_no_level_below_the_level_it_is_nested_in() =>
      (await ConsumerBuild.GetSdkWarningsAsync("""
                                               public interface IDisplayTevent : ITevent
                                               {
                                                  interface NameRules;
                                               }
                                               """))
     .Must().SequenceEqual(["CA1034 at NameRules warns", "CA1040 at NameRules warns", "CA1715 at NameRules warns"]);

   [XF] public async Task an_interface_without_members_that_is_no_tevent_interface() =>
      (await ConsumerBuild.GetSdkWarningsAsync("public interface IMarker;"))
     .Must().SequenceEqual(["CA1040 at IMarker warns"]);

   [XF] public async Task a_visible_nested_class_that_is_no_tevent_class_nested_in_the_tevent_class_it_derives_from() =>
      (await ConsumerBuild.GetSdkWarningsAsync("""
                                               public static class Displays
                                               {
                                                  public class Registrar;
                                               }
                                               """))
     .Must().SequenceEqual(["CA1034 at Registrar warns"]);

   [XF] public async Task a_visible_class_nested_in_a_tevent_class_that_does_not_derive_from_it() =>
      (await ConsumerBuild.GetSdkWarningsAsync("""
                                               public abstract class DisplayTevent : ITevent
                                               {
                                                  public class Formatting;
                                               }
                                               """))
     .Must().SequenceEqual(["CA1034 at Formatting warns"]);
}
