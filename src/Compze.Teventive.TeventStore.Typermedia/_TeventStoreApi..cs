using Compze.Abstractions;
using Compze.Teventive.Taggregates.Tevents;

// ReSharper disable MemberCanBeMadeStatic.Global we want composable fluent APIs. No statics please.

namespace Compze.Teventive.TeventStore.Typermedia;

public partial class TeventStoreApi
{
   public TueryApi Tueries => new();
   public TommandApi Tommands => new();

   public partial class TueryApi
   {
      public GetTaggregateForUpdateTuery<TTaggregate> GetForUpdate<TTaggregate>(EntityId id) where TTaggregate : class, ITaggregate<ITaggregateTeventWithIdentity> =>
         new(id);

      public GetTaggregateTuery<TTaggregate> Get<TTaggregate>(EntityId id) where TTaggregate : class, ITaggregate<ITaggregateTeventWithIdentity> =>
         new(id);

      public GetReadOnlyCopyOfTaggregateVersionTuery<TTaggregate> GetReadOnlyCopyOfVersion<TTaggregate>(EntityId id, int version) where TTaggregate : class, ITaggregate<ITaggregateTeventWithIdentity> =>
         new(id, version);

      ///<summary>The history of the taggregate <paramref name="id"/>, if its tevents are <typeparamref name="TTevent"/>s: see<br/>
      /// <see cref="GetTaggregateHistoryTuery{TTevent}"/>.</summary>
      public GetTaggregateHistoryTuery<TTevent> GetHistory<TTevent>(EntityId id) where TTevent : class, ITaggregateTeventWithIdentity =>
         new(id);
   }

   public partial class TommandApi
   {
      ///<summary>Creates a new, empty <typeparamref name="TTaggregate"/> in the unit of work, as <see cref="TaggregateStores.ITaggregateStoreUpdater.Create{TTaggregate}"/> does.</summary>
      public CreateTaggregateTommand<TTaggregate> Create<TTaggregate>() where TTaggregate : class, ITaggregate<ITaggregateTeventWithIdentity> =>
         new();
   }
}
