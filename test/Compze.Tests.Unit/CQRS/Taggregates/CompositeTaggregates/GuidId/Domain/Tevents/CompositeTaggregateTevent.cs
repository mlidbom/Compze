using Compze.Abstractions;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using JetBrains.Annotations;

// ReSharper disable ClassNeverInstantiated.Global

// ReSharper disable MemberHidesStaticFromOuterClass
// ReSharper disable RedundantNameQualifier
#pragma warning  disable CA1812 // Avoid uninstantiated internal classes # used via reflection

namespace Compze.Tests.Unit.CQRS.Taggregates.CompositeTaggregates.GuidId.Domain.Tevents;

class CompositeTaggregateTevent<T>(T tevent) : TaggregateTevent<T>(tevent), ICompositeTaggregateTevent<T> where T : ICompositeTaggregateTevent;

abstract class CompositeTaggregateTevent : TaggregateTevent, ICompositeTaggregateTevent
{
   protected CompositeTaggregateTevent() {}
   CompositeTaggregateTevent(EntityId taggregateId) : base(taggregateId) {}

   internal class Created(EntityId id, string name) : CompositeTaggregateTevent(id), ICompositeTaggregateTevent.Created
   {
      public string Name { get; } = name;
   }

   public abstract class Component : CompositeTaggregateTevent, ICompositeTaggregateTevent.Component
   {
      internal class Renamed(string name) : Component, ICompositeTaggregateTevent.Component.Renamed
      {
         public string Name { get; } = name;
      }

      internal abstract class NestedComponent : Component, ICompositeTaggregateTevent.Component.NestedComponent
      {
         public new class Renamed(string name) : NestedComponent, ICompositeTaggregateTevent.Component.NestedComponent.Renamed
         {
            public string Name { get; } = name;
         }
      }

      public new abstract class Entity : Component, ICompositeTaggregateTevent.Component.Entity
      {
         public EntityId EntityId { get; private set; } = null!;

#pragma warning disable CA1812 // Used via reflection in taggregate infrastructure
         [UsedImplicitly] public class IdGetterSetter : IGetSetTaggregateEntityTeventEntityId<Entity, ICompositeTaggregateTevent.Component.Entity>
#pragma warning restore CA1812
         {
            public void SetEntityId(Entity tevent, EntityId id) => tevent.EntityId = id;
            public EntityId GetId(ICompositeTaggregateTevent.Component.Entity tevent) => tevent.EntityId;
         }

         public new class Created : Entity, ICompositeTaggregateTevent.Component.Entity.Created
         {
            public Created(EntityId entityId, string name)
            {
               EntityId = entityId;
               Name = name;
            }

            public string Name { get; }
         }

         public new class Renamed(string name) : Entity, ICompositeTaggregateTevent.Component.Entity.Renamed
         {
            public string Name { get; } = name;
         }

         internal class Removed : Entity, ICompositeTaggregateTevent.Component.Entity.Removed;
      }

      public abstract class NonRemovableEntity : Component, ICompositeTaggregateTevent.Component.NonRemovableEntity
      {
         public EntityId NonRemovableEntityId { get; private set; } = null!;

#pragma warning disable CA1812 // Used via reflection in taggregate infrastructure
         [UsedImplicitly] public class IdGetterSetter : IGetSetTaggregateEntityTeventEntityId<NonRemovableEntity, ICompositeTaggregateTevent.Component.NonRemovableEntity>
#pragma warning restore CA1812
         {
            public void SetEntityId(NonRemovableEntity tevent, EntityId id) => tevent.NonRemovableEntityId = id;
            public EntityId GetId(ICompositeTaggregateTevent.Component.NonRemovableEntity tevent) => tevent.NonRemovableEntityId;
         }

         public new class Created : NonRemovableEntity, ICompositeTaggregateTevent.Component.NonRemovableEntity.Created
         {
            public Created(EntityId nonRemovableEntityId, string name)
            {
               NonRemovableEntityId = nonRemovableEntityId;
               Name = name;
            }

            public string Name { get; }
         }

         public new class Renamed(string name) : NonRemovableEntity, ICompositeTaggregateTevent.Component.NonRemovableEntity.Renamed
         {
            public string Name { get; } = name;
         }
      }
   }

   public abstract class Entity : CompositeTaggregateTevent, ICompositeTaggregateTevent.Entity
   {
      public EntityId EntityId { get; private set; } = null!;

#pragma warning disable CA1812 // Used via reflection in taggregate infrastructure
      [UsedImplicitly] public class IdGetterSetter : IGetSetTaggregateEntityTeventEntityId<Entity, ICompositeTaggregateTevent.Entity>
#pragma warning restore CA1812
      {
         public void SetEntityId(Entity tevent, EntityId id) => tevent.EntityId = id;
         public EntityId GetId(ICompositeTaggregateTevent.Entity tevent) => tevent.EntityId;
      }

      public new class Created : Entity, ICompositeTaggregateTevent.Entity.Created
      {
         public Created(EntityId entityId, string name)
         {
            EntityId = entityId;
            Name = name;
         }

         public string Name { get; }
      }

      internal class Renamed(string name) : Entity, ICompositeTaggregateTevent.Entity.Renamed
      {
         public string Name { get; } = name;
      }

      internal class Removed : Entity, ICompositeTaggregateTevent.Entity.Removed;

      public abstract class NestedEntity : Entity, ICompositeTaggregateTevent.Entity.NestedEntity
      {
         public EntityId NestedEntityId { get; private set; } = null!;

#pragma warning disable CA1812 // Used via reflection in taggregate infrastructure
         [UsedImplicitly] public new class IdGetterSetter : IGetSetTaggregateEntityTeventEntityId<NestedEntity, ICompositeTaggregateTevent.Entity.NestedEntity>
#pragma warning restore CA1812
         {
            public void SetEntityId(NestedEntity tevent, EntityId id) => tevent.NestedEntityId = id;
            public EntityId GetId(ICompositeTaggregateTevent.Entity.NestedEntity tevent) => tevent.NestedEntityId;
         }

         public new class Created : NestedEntity, ICompositeTaggregateTevent.Entity.NestedEntity.Created
         {
            public Created(EntityId id, string name)
            {
               NestedEntityId = id;
               Name = name;
            }

            public string Name { get; }
         }

         public new class Renamed(string name) : NestedEntity, ICompositeTaggregateTevent.Entity.NestedEntity.Renamed
         {
            public string Name { get; } = name;
         }

         public new class Removed : NestedEntity, ICompositeTaggregateTevent.Entity.NestedEntity.Removed;
      }
   }
}
