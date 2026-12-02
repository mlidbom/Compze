using System.Diagnostics.CodeAnalysis;
using Compze.Abstractions;

namespace Compze.Teventive.Taggregates.BaseClasses;

public interface IReadOnlyEntityCollection<TEntity> : IEnumerable<TEntity> where TEntity : class
{
   IReadOnlyList<TEntity> InCreationOrder { get; }
   // ReSharper disable once UnusedMember.Global todo:write test
   bool TryGet(EntityId id, [NotNullWhen(true)]out TEntity? component);
   bool Contains(EntityId id);
   TEntity Get(EntityId id);
#pragma warning disable CA1043 // An entity collection is a store of entities keyed by their EntityId, as a dictionary is by its key: Magnus approved, 2026-11-30.
   TEntity this[EntityId id] { get; }
#pragma warning restore CA1043
}

public interface IEntityCollectionManager<TEntity, in TEntityTevent, in TEntityTeventImplementation, in TEntityCreatedTevent>
   where TEntity : class
   where TEntityTevent : class
   where TEntityCreatedTevent : TEntityTevent
{
   IReadOnlyEntityCollection<TEntity> Entities { get; }
   TEntity AddByPublishing<TCreationTevent>(TCreationTevent creationTevent) where TCreationTevent : TEntityTeventImplementation, TEntityCreatedTevent;

   ///<summary>Adds a new entity with the id <paramref name="id"/>, publishing nothing, for the restore of its taggregate from a snapshot to give<br/>
   /// the rest of its state, as that restore does a component's. Only while the taggregate is being restored: from its <c>RestoreIdentity</c><br/>
   /// until its restoring code returns to the taggregate store restoring it, or else until its first publish. At any other time an entity is<br/>
   /// added by publishing its created tevent, with <see cref="AddByPublishing{TCreationTevent}"/>.</summary>
   TEntity AddWhileRestoring(EntityId id);
}
