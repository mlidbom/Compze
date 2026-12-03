using System.Transactions;
using Compze.Abstractions;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore.Abstractions._internal.SqlLayer.Abstractions;
using Compze.Threading;
using Compze.Threading.ResourceAccess;
using Microsoft.Extensions.Caching.Memory;
using Compze.Teventive.TeventStore._private;

namespace Compze.Teventive.TeventStore;

public interface ITeventCache
{
   void Clear();
}

///<summary>The taggregate histories the tevent store has read and written, kept in memory, so that a read of a taggregate reads from the<br/>
/// database only the tevents stored after the history the cache holds. Each history is kept with the highest inserted version it has seen.</summary>
///<remarks>A transaction stores in a cache of its own, whose histories replace the shared cache's when the transaction commits. What a<br/>
/// transaction gets is its own history of a taggregate: the one it stored, or else the one the shared cache held when the transaction first<br/>
/// got it. So what it saves of a taggregate follows the history it read, whatever other transactions commit meanwhile.<br/>
/// The shared cache may then hold an older history than the stored one, when a transaction that got the taggregate before another completes<br/>
/// after it, but never a wrong one: every read reads from the database the tevents stored after the history the cache holds.</remarks>
public class TeventCache : IDisposable, ITeventCache
{
   internal static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(
         Singleton.For<TeventCache, ITeventCache>()
                  .CreatedBy(() => new TeventCache()));

   TeventCache()
   {
      _internalCache = new MemoryCache(new MemoryCacheOptions());
      _transactionalOverlay = new TransactionalOverlay(this);
   }

   class TransactionalOverlay(TeventCache teventCache)
   {
      readonly TeventCache _parent = teventCache;
      readonly IMonitor _monitor = IMonitor.New();

      readonly IThreadShared<Dictionary<string, Dictionary<EntityId, Entry>>> _overlays = IThreadShared.New(new Dictionary<string, Dictionary<EntityId, Entry>>());

      Dictionary<EntityId, Entry> CurrentOverlay
      {
         get
         {
            Contract.State.NotNull(Transaction.Current);
            var transactionId = Transaction.Current.TransactionInformation.LocalIdentifier;
            Dictionary<EntityId, Entry>? overlay = null;

            if(_overlays.Locked(it => it.TryGetValue(transactionId, out overlay)))
            {
               return overlay._assert().NotNull();
            }

            overlay = [];

            _overlays.Locked(it => it.Add(transactionId, overlay));

            Transaction.Current.OnCommittedSuccessfully(() => _parent.AcceptTransactionResult(overlay));
            Transaction.Current.OnCompleted(() => _overlays.Locked(it => it.Remove(transactionId)));

            return overlay;
         }
      }

      internal void Add(EntityId taggregateId, Entry entry) => _monitor.Locked(
         () => CurrentOverlay[taggregateId] = entry);

      ///<summary>The ambient transaction's history of the taggregate <paramref name="taggregateId"/>: the one it last stored, or else the one<br/>
      /// the shared cache holds now, which the transaction keeps as its own from now on. <see cref="Entry.Empty"/> when neither holds one.</summary>
      internal Entry Get(EntityId taggregateId) => _monitor.Locked(() =>
      {
         var overlay = CurrentOverlay;
         if(overlay.TryGetValue(taggregateId, out var entry)) return entry;
         if(_parent.GetInternal(taggregateId) is not {} shared) return Entry.Empty;
         overlay[taggregateId] = shared;
         return shared;
      });

      internal void Remove(EntityId taggregateId) => _monitor.Locked(() => CurrentOverlay.Remove(taggregateId));

      internal bool Holds(EntityId taggregateId) => _monitor.Locked(() => CurrentOverlay.ContainsKey(taggregateId));
   }

   public class Entry
   {
      internal static readonly Entry Empty = new();
      Entry()
      {
         WrappedTevents = [];
         MaxSeenInsertedVersion = 0;
      }

      internal IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> WrappedTevents { get; private set; }
      internal int MaxSeenInsertedVersion { get; private set; }
      int InsertedVersionToTaggregateVersionOffset { get; }

      internal Entry(IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> wrappedTevents, int maxSeenInsertedVersion)
      {
         WrappedTevents = wrappedTevents;
         MaxSeenInsertedVersion = maxSeenInsertedVersion;
         InsertedVersionToTaggregateVersionOffset = MaxSeenInsertedVersion - wrappedTevents[^1].Tevent.TaggregateVersion;
      }

      internal TeventInsertionSpecification CreateInsertionSpecificationForNewTevent(ITaggregateTevent<ITaggregateTeventWithIdentity> wrappedTevent)
      {
         if(InsertedVersionToTaggregateVersionOffset > 0)
         {
            return new TeventInsertionSpecification(tevent: wrappedTevent.Tevent.ToTaggregateTeventData(),
                                                   insertedVersion: wrappedTevent.Tevent.TaggregateVersion + InsertedVersionToTaggregateVersionOffset,
                                                   effectiveVersion:wrappedTevent.Tevent.TaggregateVersion);
         } else
         {
            return new TeventInsertionSpecification(tevent:wrappedTevent.Tevent.ToTaggregateTeventData());
         }
      }
   }

   readonly TransactionalOverlay _transactionalOverlay;

   void AcceptTransactionResult(Dictionary<EntityId, Entry> overlay)
   {
      foreach(var (key, value) in overlay)
      {
         StoreInternal(key, value);
      }
   }

   ///<summary>The history of the taggregate <paramref name="id"/> that the cache holds, or <see cref="Entry.Empty"/>. In a transaction,<br/>
   /// the transaction's own: the one it last stored, or else the one the shared cache held when the transaction first got it. Another<br/>
   /// transaction's commit, which replaces the shared one, never changes it.</summary>
   public Entry Get(EntityId id) => Transaction.Current == null ? GetInternal(id) ?? Entry.Empty : _transactionalOverlay.Get(id);

   ///<summary>Whether the ambient transaction has a history of its own of the taggregate <paramref name="id"/>: one it got or stored.<br/>
   /// False outside a transaction.</summary>
   internal bool TheTransactionHasAHistoryOf(EntityId id) => Transaction.Current != null && _transactionalOverlay.Holds(id);

   public void Store(EntityId id, Entry entry)
   {
      if(Transaction.Current != null)
      {
         _transactionalOverlay.Add(id, entry);
      } else
      {
         StoreInternal(id, entry);
      }
   }

   ///<summary>Removes the history of the taggregate <paramref name="id"/> from the shared cache and, in a transaction, from the transaction's own.</summary>
   public void Remove(EntityId id)
   {
      if(Transaction.Current != null) _transactionalOverlay.Remove(id);
      RemoveInternal(id);
   }

   MemoryCache _internalCache;

   static readonly MemoryCacheEntryOptions Policy = new()
                                                    {
                                                       SlidingExpiration = 20.Minutes()
                                                    };

   void StoreInternal(EntityId id, Entry entry) => _internalCache.Set(key: id.ToString(), value: entry, options: Policy);
   Entry? GetInternal(EntityId id) => (Entry?)_internalCache.Get(id.ToString());
   void RemoveInternal(EntityId id) => _internalCache.Remove(key: id.ToString());

   public void Clear()
   {
      var originalCache = _internalCache;
      _internalCache = new MemoryCache(new MemoryCacheOptions());
      originalCache.Dispose();
   }

   public void Dispose() => _internalCache.Dispose();
}
