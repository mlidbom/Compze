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
      public class TaggregateLink<TTaggregate> : StrictlyLocal.Tueries.StrictlyLocalTuery<TaggregateLink<TTaggregate>, TTaggregate> where TTaggregate : class, ITaggregate<ITaggregateTeventWithIdentity>
      {
         [Obsolete("Used by serializer", error:true)]
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
         // ReSharper disable once UnusedMember.Global
         public TaggregateLink() {}
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

         internal TaggregateLink(EntityId id) => Id = id;
         public EntityId Id { get; private set; }

         internal static void RegisterHandler(ITueryHandlerRegistrar registrar) => registrar.ForTuery((TaggregateLink<TTaggregate> tuery, ITaggregateStoreUpdater updater) => updater.GetForUpdate<TTaggregate>(tuery.Id));
      }

      ///<summary>Gets the history of the taggregate <see cref="Id"/>, as <see cref="ITeventStoreReader.GetHistory"/> gets it, if its tevents<br/>
      /// are <typeparamref name="TTevent"/>s. As for <see cref="ITaggregateStoreReader.Get{TTaggregate}"/>, the type and the id together are<br/>
      /// the key: the history of a taggregate of another class, whose tevents aren't <typeparamref name="TTevent"/>s, is none, as the<br/>
      /// history of an id the store persists no history of is.</summary>
      public class GetTaggregateHistory<TTevent> : StrictlyLocal.Tueries.StrictlyLocalTuery<GetTaggregateHistory<TTevent>, IEnumerable<ITaggregateTevent<TTevent>>> where TTevent : class, ITaggregateTeventWithIdentity
      {
         [Obsolete("for serializer", error: true)]
         // ReSharper disable once UnusedMember.Global
         public GetTaggregateHistory() => Id = null!;

         internal GetTaggregateHistory(EntityId id) => Id = id;
         public EntityId Id { get; private set; }

         internal static void RegisterHandler(ITueryHandlerRegistrar registrar) => registrar.ForTuery((GetTaggregateHistory<TTevent> tuery, ITeventStoreReader reader) => TheHistoryIfOfTevents(reader.GetHistory(tuery.Id)));

         ///<summary><paramref name="history"/> as a history of <typeparamref name="TTevent"/>s, if its creation tevent is one, which makes it<br/>
         /// the history of a taggregate whose tevents they are; otherwise none.</summary>
         static IEnumerable<ITaggregateTevent<TTevent>> TheHistoryIfOfTevents(IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> history) =>
            history.Count > 0 && history[0].Tevent is TTevent ? history.Cast<ITaggregateTevent<TTevent>>() : [];
      }

      ///<summary>Gets the taggregate as <see cref="ITaggregateStoreReader"/> gets it.</summary>
      public class GetTaggregate<TTaggregate> : StrictlyLocal.Tueries.StrictlyLocalTuery<GetTaggregate<TTaggregate>, TTaggregate> where TTaggregate : class, ITaggregate<ITaggregateTeventWithIdentity>
      {
         [Obsolete("Used by serializer", error:true)]
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
         // ReSharper disable once UnusedMember.Global
         public GetTaggregate() {}
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

         internal GetTaggregate(EntityId id) => Id = id;
         public EntityId Id { get; private set; }

         internal static void RegisterHandler(ITueryHandlerRegistrar registrar) => registrar.ForTuery((GetTaggregate<TTaggregate> tuery, ITaggregateStoreReader reader) => reader.Get<TTaggregate>(tuery.Id));
      }

      public class GetReadonlyCopyOfTaggregateVersion<TTaggregate> : StrictlyLocal.Tueries.StrictlyLocalTuery<GetReadonlyCopyOfTaggregateVersion<TTaggregate>, TTaggregate> where TTaggregate : class, ITaggregate<ITaggregateTeventWithIdentity>
      {
         [Obsolete("Used by serializer", error:true)]
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
         // ReSharper disable once UnusedMember.Global
         public GetReadonlyCopyOfTaggregateVersion() {}
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.

         internal GetReadonlyCopyOfTaggregateVersion(EntityId id, int version)
         {
            Id = id;
            Version = version;
         }

         public EntityId Id { get; private set; }
         public int Version { get; private set; }

         internal static void RegisterHandler(ITueryHandlerRegistrar registrar) => registrar.ForTuery((GetReadonlyCopyOfTaggregateVersion<TTaggregate> tuery, ITeventStoreReader reader) => reader.GetReadonlyCopyOfVersion<TTaggregate>(tuery.Id, tuery.Version));
      }
   }

   public partial class TommandApi
   {
      ///<summary>Creates a new, empty <typeparamref name="TTaggregate"/> in the unit of work, as <see cref="ITaggregateStoreUpdater.Create{TTaggregate}"/> does.</summary>
      public class CreateTaggregate<TTaggregate> : StrictlyLocal.Tommands.StrictlyLocalTommand<TTaggregate>
         where TTaggregate : class, ITaggregate<ITaggregateTeventWithIdentity>
      {
         internal CreateTaggregate() {}

         internal static void RegisterHandler(ITypermediaTommandHandlerRegistrar registrar) => registrar.ForTommand((CreateTaggregate<TTaggregate> _, ITaggregateStoreUpdater updater) => updater.Create<TTaggregate>());
      }
   }

   public static void RegisterHandlersForTaggregate<TTaggregate, TTevent>(ITypermediaHandlerRegistrar registrar)
      where TTaggregate : class, ITaggregate<TTevent>
      where TTevent : class, ITaggregateTeventWithIdentity
   {
      TommandApi.CreateTaggregate<TTaggregate>.RegisterHandler(registrar.Tommands);
      TueryApi.TaggregateLink<TTaggregate>.RegisterHandler(registrar.Tueries);
      TueryApi.GetTaggregate<TTaggregate>.RegisterHandler(registrar.Tueries);
      TueryApi.GetReadonlyCopyOfTaggregateVersion<TTaggregate>.RegisterHandler(registrar.Tueries);
      TueryApi.GetTaggregateHistory<TTevent>.RegisterHandler(registrar.Tueries);
   }
}
