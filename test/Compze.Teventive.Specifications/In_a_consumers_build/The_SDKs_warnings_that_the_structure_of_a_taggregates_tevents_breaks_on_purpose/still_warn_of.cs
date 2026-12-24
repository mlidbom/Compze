using Compze.Must;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Teventive.Specifications.In_a_consumers_build.The_SDKs_warnings_that_the_structure_of_a_taggregates_tevents_breaks_on_purpose;

public class still_warn_of
{
   [XF] public async Task an_interface_without_its_I_that_is_no_level_of_a_tevent_hierarchy() =>
      (await ConsumerBuild.GetSdkWarningsAsync("""
                                                    public interface UserTevent : ITaggregateTevent;
                                                    public interface Named;
                                                    """))
     .Must().SequenceEqual(["CA1715 at UserTevent warns", "CA1040 at Named warns", "CA1715 at Named warns"]);

   [XF] public async Task a_nested_interface_without_its_I_that_is_no_level_below_the_level_it_is_nested_in() =>
      (await ConsumerBuild.GetSdkWarningsAsync("""
                                                    public interface IUserTevent : ITaggregateTevent
                                                    {
                                                       interface NameRules;
                                                    }
                                                    """))
     .Must().SequenceEqual(["CA1034 at NameRules warns", "CA1040 at NameRules warns", "CA1715 at NameRules warns"]);

   [XF] public async Task an_interface_without_members_that_is_no_tevent_interface() =>
      (await ConsumerBuild.GetSdkWarningsAsync("public interface IMarker;"))
     .Must().SequenceEqual(["CA1040 at IMarker warns"]);

   [XF] public async Task a_visible_nested_class_that_is_no_tevent_class_nested_in_the_tevent_class_it_derives_from() =>
      (await ConsumerBuild.GetSdkWarningsAsync(ConsumerCode.UserSource + """
                                                                         public static class Users
                                                                         {
                                                                            public class Registrar;
                                                                         }
                                                                         """))
     .Must().Satisfy(it => it.Contains("CA1034 at Registrar warns") && it.Count(warning => warning.EndsWith("warns", StringComparison.Ordinal)) == 1);

   [XF] public async Task an_internal_class_never_instantiated_that_is_no_wrapper_tevent_class() =>
      (await ConsumerBuild.GetSdkWarningsAsync("""
                                                    class Registrar;
                                                    """))
     .Must().SequenceEqual(["CA1812 at Registrar warns"]);

   [XF] public async Task a_visible_class_nested_in_a_tevent_class_that_does_not_derive_from_it() =>
      (await ConsumerBuild.GetSdkWarningsAsync("""
                                                    public interface IUserTevent : ITaggregateTevent
                                                    {
                                                       interface Renamed : IUserTevent;
                                                    }

                                                    public abstract class UserTevent : TaggregateTevent, IUserTevent
                                                    {
                                                       public class Formatting;
                                                    }
                                                    """))
     .Must().Satisfy(it => it.Contains("CA1034 at Formatting warns") && it.Count(warning => warning.EndsWith("warns", StringComparison.Ordinal)) == 1);
}
