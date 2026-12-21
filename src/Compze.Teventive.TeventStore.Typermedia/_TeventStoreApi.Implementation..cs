using Compze.Abstractions;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore.Abstractions;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.TessageTypes;

// ReSharper disable MemberCanBePrivate.Global they are public so that serializers work

namespace Compze.Teventive.TeventStore.Typermedia;

public partial class TeventStoreApi
{
   public partial class TueryApi
   {
      public class GetTaggregateForUpdateTuery<TTaggregate> : StrictlyLocal.Tueries.StrictlyLocalTuery<GetTaggregateForUpdateTuery<TTaggregate>, TTaggregate> where TTaggregate : class, ITaggregate<ITaggregateTeventWithIdentity>
      {
         [Obsolete("Used by serializer", error:true)]
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
         // ReSharper disable once UnusedMember.Global
         public GetTaggregateForUpdateTuery() {}
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

         internal GetTaggregateForUpdateTuery(EntityId id) => Id = id;
         public EntityId Id { get; private set; }

         internal static void RegisterHandler(ITueryHandlerRegistrar registrar) => registrar.ForTuery((GetTaggregateForUpdateTuery<TTaggregate> tuery, ITaggregateStoreUpdater updater) => updater.GetForUpdate<TTaggregate>(tuery.Id));
      }

      ///<summary>Gets the history of the taggregate <see cref="Id"/>, as <see cref="ITeventStoreReader.GetHistory"/> gets it, if its tevents<br/>
      /// are <typeparamref name="TTevent"/>s. As for <see cref="ITaggregateStoreReader.Get{TTaggregate}"/>, the type and the id together are<br/>
      /// the key: the history of a taggregate of another class, whose tevents aren't <typeparamref name="TTevent"/>s, is none, as the<br/>
      /// history of an id the store persists no history of is.</summary>
      public class GetTaggregateHistoryTuery<TTevent> : StrictlyLocal.Tueries.StrictlyLocalTuery<GetTaggregateHistoryTuery<TTevent>, IEnumerable<ITaggregateTevent<TTevent>>> where TTevent : class, ITaggregateTeventWithIdentity
      {
         [Obsolete("for serializer", error: true)]
         // ReSharper disable once UnusedMember.Global
         public GetTaggregateHistoryTuery() => Id = null!;

         internal GetTaggregateHistoryTuery(EntityId id) => Id = id;
         public EntityId Id { get; private set; }

         internal static void RegisterHandler(ITueryHandlerRegistrar registrar) => registrar.ForTuery((GetTaggregateHistoryTuery<TTevent> tuery, ITeventStoreReader reader) => GetMatchingHistory(reader.GetHistory(tuery.Id)));

         ///<summary><paramref name="history"/> as a history of <typeparamref name="TTevent"/>s, if its creation tevent is one, which makes it<br/>
         /// the history of a taggregate whose tevents they are; otherwise none.</summary>
         static IEnumerable<ITaggregateTevent<TTevent>> GetMatchingHistory(IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> history) =>
            history.Count > 0 && history[0].Tevent is TTevent ? history.Cast<ITaggregateTevent<TTevent>>() : [];
      }

      ///<summary>Gets the taggregate as <see cref="ITaggregateStoreReader"/> gets it.</summary>
      public class GetTaggregateTuery<TTaggregate> : StrictlyLocal.Tueries.StrictlyLocalTuery<GetTaggregateTuery<TTaggregate>, TTaggregate> where TTaggregate : class, ITaggregate<ITaggregateTeventWithIdentity>
      {
         [Obsolete("Used by serializer", error:true)]
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
         // ReSharper disable once UnusedMember.Global
         public GetTaggregateTuery() {}
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

         internal GetTaggregateTuery(EntityId id) => Id = id;
         public EntityId Id { get; private set; }

         internal static void RegisterHandler(ITueryHandlerRegistrar registrar) => registrar.ForTuery((GetTaggregateTuery<TTaggregate> tuery, ITaggregateStoreReader reader) => reader.Get<TTaggregate>(tuery.Id));
      }

      public class GetReadOnlyCopyOfTaggregateVersionTuery<TTaggregate> : StrictlyLocal.Tueries.StrictlyLocalTuery<GetReadOnlyCopyOfTaggregateVersionTuery<TTaggregate>, TTaggregate> where TTaggregate : class, ITaggregate<ITaggregateTeventWithIdentity>
      {
         [Obsolete("Used by serializer", error:true)]
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
         // ReSharper disable once UnusedMember.Global
         public GetReadOnlyCopyOfTaggregateVersionTuery() {}
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

         internal GetReadOnlyCopyOfTaggregateVersionTuery(EntityId id, int version)
         {
            Id = id;
            Version = version;
         }

         public EntityId Id { get; private set; }
         public int Version { get; private set; }

         internal static void RegisterHandler(ITueryHandlerRegistrar registrar) => registrar.ForTuery((GetReadOnlyCopyOfTaggregateVersionTuery<TTaggregate> tuery, ITeventStoreReader reader) => reader.GetReadOnlyCopyOfVersion<TTaggregate>(tuery.Id, tuery.Version));
      }
   }

   public partial class TommandApi
   {
      ///<summary>Creates a new, empty <typeparamref name="TTaggregate"/> in the unit of work, as <see cref="ITaggregateStoreUpdater.Create{TTaggregate}"/> does.</summary>
      public class CreateTaggregateTommand<TTaggregate> : StrictlyLocal.Tommands.StrictlyLocalTommand<TTaggregate>
         where TTaggregate : class, ITaggregate<ITaggregateTeventWithIdentity>
      {
         internal CreateTaggregateTommand() {}

         internal static void RegisterHandler(ITypermediaTommandHandlerRegistrar registrar) => registrar.ForTommand((CreateTaggregateTommand<TTaggregate> _, ITaggregateStoreUpdater updater) => updater.Create<TTaggregate>());
      }
   }

   public static void RegisterHandlersForTaggregate<TTaggregate, TTevent>(ITypermediaHandlerRegistrar registrar)
      where TTaggregate : class, ITaggregate<TTevent>
      where TTevent : class, ITaggregateTeventWithIdentity
   {
      TommandApi.CreateTaggregateTommand<TTaggregate>.RegisterHandler(registrar.Tommands);
      TueryApi.GetTaggregateForUpdateTuery<TTaggregate>.RegisterHandler(registrar.Tueries);
      TueryApi.GetTaggregateTuery<TTaggregate>.RegisterHandler(registrar.Tueries);
      TueryApi.GetReadOnlyCopyOfTaggregateVersionTuery<TTaggregate>.RegisterHandler(registrar.Tueries);
      TueryApi.GetTaggregateHistoryTuery<TTevent>.RegisterHandler(registrar.Tueries);
   }
}
