using Compze.Must;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Teventive.Specifications.In_a_consumers_build;

public class The_standard_structure_of_a_taggregates_tevents
{
   [XF] public async Task gets_no_tevent_structure_warning_for_a_taggregate() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.UserSource)).Must().BeEmpty();

   [XF] public async Task gets_no_tevent_structure_warning_for_a_taggregate_and_one_inheriting_it_with_tevents_of_its_own() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.AnimalAndDerivedCatSource)).Must().BeEmpty();

   [XF] public async Task gets_no_tevent_structure_warning_for_a_subscriber_in_another_assembly() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.UserSource, inAnotherAssembly: """
                                                                                                    public static class Subscriber
                                                                                                    {
                                                                                                       public static string TheNameAfter(IUserTevent.Profile.Renamed renamed) => renamed.Name;
                                                                                                    }
                                                                                                    """)).Must().BeEmpty();

   [XF] public async Task gets_no_tevent_structure_warning_for_a_shared_tomponents_tevents_adopted_by_a_wrapper_tevent_nested_in_the_level_it_extends() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync("""
                                                            public interface IPriceTevent : ITevent
                                                            {
                                                               interface Changed : IPriceTevent
                                                               {
                                                                  decimal Amount { get; }
                                                               }
                                                            }

                                                            public interface IProductTevent : ITaggregateTevent
                                                            {
                                                               interface Repriced : IProductTevent
                                                               {
                                                                  interface ListPrice<out T> : Repriced, IPublisherTevent<T> where T : IPriceTevent;
                                                               }
                                                            }

                                                            public abstract class ProductTevent : TaggregateTevent, IProductTevent;

                                                            public class ProductListPriceTevent<T>(T tevent) : ProductTevent, IProductTevent.Repriced.ListPrice<T> where T : IPriceTevent
                                                            {
                                                               public T Tevent { get; } = tevent;
                                                            }
                                                            """)).Must().BeEmpty();
}
