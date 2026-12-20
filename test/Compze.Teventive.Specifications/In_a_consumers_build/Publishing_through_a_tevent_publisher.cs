using Compze.Must;
using Compze.Teventive.Specifications.TestInfrastructure;
using Compze.xUnitBDD;

namespace Compze.Teventive.Specifications.In_a_consumers_build;

public class Publishing_through_a_tevent_publisher
{
   [XF] public async Task returning_a_taggregates_tevent_in_a_tommand_handlers_result_warns_at_each_visible_tevent() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync("""
         using Compze.Tessaging.TessageBus.AtLeastOnce;
         public interface IOrderTevent : ITaggregateTevent, IExactlyOnceTevent
         {
            interface Placed : IOrderTevent;
         }
         public static class Results
         {
            public static TommandHandlerResult Expanded(IOrderTevent.Placed first, IExactlyOnceTevent other, IOrderTevent last)
               => new TommandHandlerResult(first, other, last);
            public static TommandHandlerResult Array(IOrderTevent placed) => new(new IAtLeastOnceTessage[] { placed });
            public static TommandHandlerResult Collection(IOrderTevent placed) => new([placed]);
            public static TommandHandlerResult Empty() => new();
         }
         """))
     .Must().SequenceEqual(["CompzeTeventive0007 at first", "CompzeTeventive0007 at last", "CompzeTeventive0007 at placed", "CompzeTeventive0007 at placed"]);

   [XF] public async Task a_taggregates_tevent_with_IUnitOfWorkTeventPublisher_Publish_gets_CompzeTeventive0007_at_the_tevent() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.UserSource + """
                                                                                 public static class Renaming
                                                                                 {
                                                                                    public static void Rename(IUnitOfWorkTeventPublisher publisher) => publisher.Publish(new UserTevent.Profile.Renamed("Ada"));
                                                                                 }
                                                                                 """))
     .Must().SequenceEqual(["""CompzeTeventive0007 at new UserTevent.Profile.Renamed("Ada")"""]);

   [XF] public async Task a_taggregates_tevent_with_IUnitOfWorkTeventPublisher_PublishAsync_gets_CompzeTeventive0007_at_the_tevent() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.UserSource + """
                                                                                 public static class Renaming
                                                                                 {
                                                                                    public static System.Threading.Tasks.Task RenameAsync(IUnitOfWorkTeventPublisher publisher, IUserTevent.Profile.Renamed renamed) => publisher.PublishAsync(renamed);
                                                                                 }
                                                                                 """))
     .Must().SequenceEqual(["CompzeTeventive0007 at renamed"]);

   [XF] public async Task a_taggregates_tevent_with_IIndependentTeventPublisher_Publish_gets_CompzeTeventive0007_at_the_tevent() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.UserSource + """
                                                                                 public static class Renaming
                                                                                 {
                                                                                    public static void Rename(IIndependentTeventPublisher publisher, IUserTevent renamed) => publisher.Publish(renamed);
                                                                                 }
                                                                                 """))
     .Must().SequenceEqual(["CompzeTeventive0007 at renamed"]);

   [XF] public async Task a_taggregates_tevent_wrapped_in_its_wrapper_tevent_gets_CompzeTeventive0007_at_the_wrapper() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync(ConsumerCode.UserSource + """
                                                                                 public static class Renaming
                                                                                 {
                                                                                    public static void Rename(IUnitOfWorkTeventPublisher publisher, IUserTevent<IUserTevent.Profile.Renamed> renamed) => publisher.Publish(renamed);
                                                                                 }
                                                                                 """))
     .Must().SequenceEqual(["CompzeTeventive0007 at renamed"]);

   [XF] public async Task a_tevent_of_no_taggregate_gets_none() =>
      (await ConsumerBuild.GetTeventStructureWarningsAsync("""
                                                            public interface ICacheInvalidated : ITevent;

                                                            public class CacheInvalidated : ICacheInvalidated;

                                                            public static class Caching
                                                            {
                                                               public static void Invalidate(IUnitOfWorkTeventPublisher publisher) => publisher.Publish(new CacheInvalidated());
                                                            }
                                                            """))
     .Must().BeEmpty();
}
