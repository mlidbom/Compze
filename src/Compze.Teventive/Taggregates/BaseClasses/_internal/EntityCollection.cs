using System.Collections;
using System.Diagnostics.CodeAnalysis;
using Compze.Abstractions;

namespace Compze.Teventive.Taggregates.BaseClasses._internal;

class EntityCollection<TEntity> : IReadOnlyEntityCollection<TEntity> where TEntity : class
{
   readonly Dictionary<EntityId, TEntity> _entities = new();
   readonly List<TEntity> _entitiesInCreationOrder = [];


   public IReadOnlyList<TEntity> InCreationOrder => _entitiesInCreationOrder;

   public bool TryGet(EntityId id, [NotNullWhen(true)]out TEntity? component) => _entities.TryGetValue(id, out component);
   public bool Contains(EntityId id) => _entities.ContainsKey(id);
   public TEntity Get(EntityId id) => _entities[id];
   public TEntity this[EntityId id] => _entities[id];

   public void Remove(EntityId id)
   {
      var toRemove = _entities[id];
      _entities.Remove(id);
      _entitiesInCreationOrder.Remove(toRemove);
   }

   ///<summary>Each entity, paired with its id, in the order the entities were created.</summary>
   internal IReadOnlyList<KeyValuePair<EntityId, TEntity>> EntriesInCreationOrder
   {
      get
      {
         var idsByEntity = new Dictionary<TEntity, EntityId>(ReferenceEqualityComparer.Instance);
         foreach(var (id, entity) in _entities) idsByEntity.Add(entity, id);
         return [.._entitiesInCreationOrder.Select(entity => new KeyValuePair<EntityId, TEntity>(idsByEntity[entity], entity))];
      }
   }

   public void Add(TEntity entity, EntityId id)
   {
      _entities.Add(id, entity);
      _entitiesInCreationOrder.Add(entity);
   }

   public IEnumerator<TEntity> GetEnumerator() => _entitiesInCreationOrder.GetEnumerator();
   IEnumerator IEnumerable.GetEnumerator() => _entitiesInCreationOrder.GetEnumerator();
}