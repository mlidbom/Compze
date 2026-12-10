using Compze.Must;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Teventive.Specifications.In_a_consumers_build;

/// <summary>Of every tevent interface, a taggregate's or a plain one, in a project that references Compze.Tessaging.Abstractions alone too.</summary>
public class A_tevent_interface_nested_in_a_type
{
   [XF] public async Task that_is_a_tevent_interface_gets_none() =>
      (await ConsumerBuild.TeventStructureWarningsCompilingWithoutCompzeTeventive("""
                                                                                public interface IDisplayTevent : ITevent
                                                                                {
                                                                                   interface Connected : IDisplayTevent;
                                                                                }
                                                                                """))
     .Must().BeEmpty();

   [XF] public async Task that_is_a_class_gets_CompzeTeventive0013_at_its_name() =>
      (await ConsumerBuild.TeventStructureWarningsCompilingWithoutCompzeTeventive("""
                                                                                public static class Displays
                                                                                {
                                                                                   public interface IDisplayTevent : ITevent;
                                                                                }
                                                                                """))
     .Must().SequenceEqual(["CompzeTeventive0013 at IDisplayTevent"]);

   [XF] public async Task that_is_an_interface_that_is_no_tevent_gets_CompzeTeventive0013_at_its_name() =>
      (await ConsumerBuild.TeventStructureWarningsCompilingWithoutCompzeTeventive("""
                                                                                public interface IDisplays
                                                                                {
                                                                                   public interface IDisplayTevent : ITevent;
                                                                                }
                                                                                """))
     .Must().SequenceEqual(["CompzeTeventive0013 at IDisplayTevent"]);

   [XF] public async Task that_is_a_class_nested_in_a_taggregates_tevent_interface_gets_CompzeTeventive0013_at_its_name() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling("""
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
