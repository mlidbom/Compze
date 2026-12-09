using Compze.Abstractions;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.BaseClasses.Shared;
using Compze.Teventive.Taggregates.Tevents;

// ReSharper disable ClassNeverInstantiated.Global
#pragma warning disable CA1812 // Avoid uninstantiated internal classes # used via reflection

namespace Compze.Tests.Unit.CQRS.Taggregates.SharedTomponents;

interface IProjectTevent : ITaggregateTevent
{
#pragma warning disable CA1715 // Nested tevent interface follows semantic events naming convention (compze.net/Compze/Teventive/Taggregates/_docs/tevent-naming.html)
   interface Created : IProjectTevent, ITaggregateCreatedTevent;
#pragma warning restore CA1715

   ///<summary>The adopting wrapper tevent of the project's checklist slot: an <see cref="IProjectTevent"/> that adopts an<br/>
   /// <see cref="IChecklistItemTevent"/> into the project's tevent hierarchy. The whole checklist - every <see cref="ChecklistItem"/> in it -<br/>
   /// publishes through this one wrapper type; individual items are told apart by the <see cref="ISharedTentityTevent.EntityId"/> their tevents carry.</summary>
   interface Checklist<out T> : IProjectTevent, IPublisherTevent<T> where T : IChecklistItemTevent;
}

interface IProjectTevent<out T> : ITaggregateTevent<T> where T : IProjectTevent;

class ProjectTevent : TaggregateTevent, IProjectTevent
{
   protected ProjectTevent() {}
   ProjectTevent(EntityId taggregateId) : base(taggregateId) {}

   internal class Created(EntityId taggregateId) : ProjectTevent(taggregateId), IProjectTevent.Created;
}

class ProjectTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IProjectTevent<T> where T : IProjectTevent;

class ChecklistTevent<T>(T tevent) : ProjectTevent, IProjectTevent.Checklist<T> where T : IChecklistItemTevent
{
   public T Tevent { get; } = tevent;
}

///<summary>The owner side of the shared tentity fixture: a project with a checklist of <see cref="ChecklistItem"/> shared tentities.</summary>
class ProjectTaggregate : Taggregate<ProjectTaggregate, IProjectTevent, ProjectTevent, IProjectTevent<IProjectTevent>, ProjectTevent<ProjectTevent>>,
                          ISnapshotable<ProjectTaggregate, ProjectSnapshot>
{
   static class Slots
   {
      internal static readonly SharedTomponentSlot<ProjectTaggregate, IProjectTevent, ProjectTevent, IChecklistItemTevent, IProjectTevent.Checklist<IChecklistItemTevent>> Checklist =
         new(typeof(ChecklistTevent<>), static project => project.Checklist);
   }

   static readonly TeventRouting<ProjectTaggregate, IProjectTevent> Appliers = DeclareAppliers(it => it
     .For<IProjectTevent.Created>(static (_, _) => {}) //The base class applies the taggregate id and version; the project has no state of its own from creation.
     .SharedTomponent(Slots.Checklist));

   protected override TeventRouting TeventAppliers => Appliers;

   public SharedTentityCollection<ChecklistItem, IChecklistItemTevent, IChecklistItemTevent.Added> Checklist { get; }

   ///<summary>Whether <see cref="RestoreFrom"/> leaves out the checklist, as a mistaken restore would: for the specifications of the check that a<br/>
   /// snapshot loses nothing.</summary>
   readonly bool _restoreLeavesOutTheChecklist;

   internal ProjectTaggregate(TaggregateDependencies dependencies) : this(dependencies, restoreLeavesOutTheChecklist: false) {}

   ProjectTaggregate(TaggregateDependencies dependencies, bool restoreLeavesOutTheChecklist) : base(dependencies)
   {
      _restoreLeavesOutTheChecklist = restoreLeavesOutTheChecklist;
      Checklist = new SharedTentityCollection<ChecklistItem, IChecklistItemTevent, IChecklistItemTevent.Added>(Slots.Checklist.In(this));
   }

   ///<summary>A new, empty instance, to restore from a snapshot.</summary>
   internal static ProjectTaggregate Empty(TaggregateDependencies dependencies) => new(dependencies);

   internal static ProjectTaggregate CreateWhoseRestoreLeavesOutItsChecklist()
   {
      var project = new ProjectTaggregate(ContainerTaggregateDependencies.WithTheSystemClock, restoreLeavesOutTheChecklist: true);
      project.PublishCreated();
      return project;
   }

   internal static ProjectTaggregate EmptyWhoseRestoreLeavesOutItsChecklist(TaggregateDependencies dependencies) => new(dependencies, restoreLeavesOutTheChecklist: true);

   public ProjectSnapshot TakeSnapshot() => new(Id, [..Checklist.Select(it => it.TakeSnapshot())]);

   public void RestoreFrom(ProjectSnapshot snapshot)
   {
      RestoreIdentity(snapshot.Id);
      if(_restoreLeavesOutTheChecklist) return;
      foreach(var item in snapshot.Checklist) Checklist.AddWhileRestoring(item.Id).RestoreFrom(item);
   }

   public ChecklistItem AddChecklistItem(string title) => Checklist.AddByPublishing(new ChecklistItemTevent.Added(EntityId.New(), title));

   ///<summary>A new project, in no store.</summary>
   public static ProjectTaggregate Create()
   {
      var project = new ProjectTaggregate(ContainerTaggregateDependencies.WithTheSystemClock);
      project.PublishCreated();
      return project;
   }

   ///<summary>Makes this new, empty instance a project of its own id.</summary>
   internal void PublishCreated() => Publish(new ProjectTevent.Created(EntityId.New()));

   public static ProjectTaggregate LoadFromHistory(IEnumerable<ITaggregateTevent<ITaggregateTevent>> history)
   {
      var project = new ProjectTaggregate(ContainerTaggregateDependencies.WithTheSystemClock);
      ((ITaggregate)project).LoadFromHistory(history);
      return project;
   }
}
