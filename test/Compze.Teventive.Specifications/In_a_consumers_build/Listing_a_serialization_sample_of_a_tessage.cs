using Compze.Must;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Teventive.Specifications.In_a_consumers_build;

public class Listing_a_serialization_sample_of_a_tessage
{
   [XF] public async Task of_a_taggregates_tevent_gets_CompzeTeventive0018_at_the_tevent() =>
      (await GetWarningsAsync("samples.Tessage(placed)")).Must().SequenceEqual(["CompzeTeventive0018 at placed"]);

   [XF] public async Task of_a_taggregates_tevent_in_its_wrapper_gets_none() =>
      (await GetWarningsAsync("samples.Tessage(wrappedPlaced)")).Must().BeEmpty();

   [XF] public async Task of_a_tevent_of_no_taggregate_gets_none() =>
      (await GetWarningsAsync("samples.Tessage(cacheInvalidated)")).Must().BeEmpty();

   static Task<IReadOnlyList<string>> GetWarningsAsync(string listing) =>
      ConsumerBuild.GetTeventStructureWarningsAsync($$"""
                                                      using Compze.Serialization.Testing;
                                                      using Compze.Tessaging.Testing;

                                                      public interface IOrderTevent : ITaggregateTevent, IExactlyOnceTevent
                                                      {
                                                         interface Placed : IOrderTevent;
                                                      }
                                                      public interface IOrderTevent<out T> : ITaggregateTevent<T> where T : IOrderTevent;
                                                      public interface ICacheInvalidated : IExactlyOnceTevent;

                                                      public static class Samples
                                                      {
                                                         public static void List(ISerializationSamples samples, IOrderTevent.Placed placed, IOrderTevent<IOrderTevent.Placed> wrappedPlaced, ICacheInvalidated cacheInvalidated) => {{listing}};
                                                      }
                                                      """);
}
