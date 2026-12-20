using Compze.Teventive.TaggregateStores;
using Compze.Abstractions;
using Compze.Tessaging;
using Compze.Teventive;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Tests.Integration.Tessaging.LongOperations;

public sealed class Reload : Taggregate<Reload, IReloadTevent, ReloadTevent, IReloadTevent<IReloadTevent>, ReloadTevent<ReloadTevent>>
{
   public enum Stage { AwaitingStart, NeedsAttention, Completed }
   static readonly TeventRouting<Reload, IReloadTevent> Appliers = DeclareAppliers(it => it
      .For<IReloadTevent.IAwaitingStart>(static (reload, tevent) => { reload.Current = Stage.AwaitingStart; reload.AwaitedStart = tevent.Start; })
      .For<IReloadTevent.IStopped>(static (reload, _) => reload.Current = Stage.NeedsAttention)
      .For<IReloadTevent.ICompleted>(static (reload, _) => reload.Current = Stage.Completed));
   protected override TeventRouting TeventAppliers => Appliers;
   internal Stage Current { get; private set; }
   TessageId AwaitedStart { get; set; } = null!;
   internal Reload(TaggregateDependencies dependencies) : base(dependencies) {}

   internal static Reload Start(ITaggregateStoreUpdater taggregates, EntityId id, TessageId start)
   {
      var reload = taggregates.Create<Reload>();
      reload.Publish(new ReloadTevent.Begun(id, start));
      return reload;
   }

   internal void Resume(TessageId start)
   {
      if(Current != Stage.NeedsAttention) throw new InvalidOperationException("Only a stopped reload can be resumed.");
      Publish(new ReloadTevent.Resumed(Id, start));
   }

   internal void StopIfAwaiting(TessageId start)
   {
      if(IsAwaitingStart(start)) Publish(new ReloadTevent.Stopped(Id));
   }

   internal void CompleteIfAwaiting(TessageId start)
   {
      if(IsAwaitingStart(start)) Publish(new ReloadTevent.Completed(Id));
   }

   bool IsAwaitingStart(TessageId start) => Current == Stage.AwaitingStart && AwaitedStart == start;
}
