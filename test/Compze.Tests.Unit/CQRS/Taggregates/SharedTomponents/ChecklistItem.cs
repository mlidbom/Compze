using Compze.Abstractions;
using Compze.Teventive;
using Compze.Teventive.Taggregates.BaseClasses.Shared;

// ReSharper disable ClassNeverInstantiated.Global
#pragma warning disable CA1812 // Avoid uninstantiated internal classes # used via reflection

namespace Compze.Tests.Unit.CQRS.Taggregates.SharedTomponents;

///<summary>The reusable-library side of the shared tentity fixture: a checklist item usable in any taggregate's checklist.<br/>
/// Every tevent states the <see cref="ISharedTentityTevent.EntityId"/> of the item it belongs to as ordinary domain data.</summary>
interface IChecklistItemTevent : ISharedTentityTevent
{
   interface Added : IChecklistItemTevent
   {
      string Title { get; }
   }

   interface Completed : IChecklistItemTevent;
}

class ChecklistItemTevent(EntityId entityId) : IChecklistItemTevent
{
   public EntityId EntityId { get; } = entityId;

   internal class Added(EntityId entityId, string title) : ChecklistItemTevent(entityId), IChecklistItemTevent.Added
   {
      public string Title { get; } = title;
   }

   internal class Completed(EntityId entityId) : ChecklistItemTevent(entityId), IChecklistItemTevent.Completed;
}

class ChecklistItem : SharedTentity<ChecklistItem, IChecklistItemTevent, IChecklistItemTevent.Added>
{
   protected static readonly TeventRouting<ChecklistItem, IChecklistItemTevent> Appliers = DeclareAppliers(it => it
     .For<IChecklistItemTevent.Added>(static (item, tevent) => item.Title = tevent.Title)
     .For<IChecklistItemTevent.Completed>(static (item, _) => item.IsCompleted = true));

   protected override TeventRouting TeventAppliers => Appliers;

   public ChecklistItem(SharedTentityCollection<ChecklistItem, IChecklistItemTevent, IChecklistItemTevent.Added> checklist) : base(checklist) {}

   public string? Title { get; private set; }
   public bool IsCompleted { get; private set; }

   public void Complete() => Publish(new ChecklistItemTevent.Completed(Id));

   internal ChecklistItemSnapshot TakeSnapshot() => new(Id, Title, IsCompleted);

   internal void RestoreFrom(ChecklistItemSnapshot snapshot)
   {
      Title = snapshot.Title;
      IsCompleted = snapshot.IsCompleted;
   }
}
