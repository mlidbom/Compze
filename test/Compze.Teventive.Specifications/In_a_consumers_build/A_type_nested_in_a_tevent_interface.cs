using Compze.Must;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Teventive.Specifications.In_a_consumers_build;

/// <summary>Of every tevent interface, a taggregate's or a plain one, in a project that references Compze.Tessaging.Abstractions alone too.</summary>
public class A_type_nested_in_a_tevent_interface
{
   [XF] public async Task that_is_an_interface_that_is_no_tevent_gets_CompzeTeventive0014_at_its_name() =>
      (await ConsumerBuild.TeventStructureWarningsCompilingWithoutCompzeTeventive("""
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

   [XF] public async Task that_is_an_interface_that_is_no_tevent_in_a_taggregates_tevent_interface_gets_CompzeTeventive0014_at_its_name() =>
      (await ConsumerBuild.TeventStructureWarningsCompiling("""
                                                            public interface IUserTevent : ITaggregateTevent
                                                            {
                                                               interface INameRules;

                                                               interface Renamed : IUserTevent;
                                                            }
                                                            """))
     .Must().SequenceEqual(["CompzeTeventive0014 at INameRules"]);

   [XF] public async Task that_is_an_enum_or_a_class_gets_none() =>
      (await ConsumerBuild.TeventStructureWarningsCompilingWithoutCompzeTeventive("""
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
