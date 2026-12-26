using Compze.Abstractions;
using Compze.Internals.Contracts;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.BaseClasses._internal;
using Compze.Teventive.Taggregates.Tevents;
using JetBrains.Annotations;

namespace Compze.Teventive.TeventStore.QueryModels.SelfGeneratingQueryModels;

public abstract partial class SelfGeneratingQueryModel<TQueryModel, TTaggregateTevent>
   where TQueryModel : SelfGeneratingQueryModel<TQueryModel, TTaggregateTevent>
   where TTaggregateTevent : class, ITaggregateTevent
{
   ///<summary>An entity of a query model, or of one of its components: one of a collection of parts with ids, which its parent holds in the collection<br/>
   /// <see cref="CreateSelfManagingCollection"/> creates, and its parent's routing routes to with <c>Entities(...)</c>. A <typeparamref name="TEntityCreatedTevent"/><br/>
   /// adds an entity to the collection, and every tevent of <typeparamref name="TEntityTevent"/> reaches the entity whose id it carries.</summary>
   ///<remarks>The collection creates an entity with its parameterless constructor.</remarks>
   [UsedImplicitly(ImplicitUseKindFlags.InstantiatedWithFixedConstructorSignature)]
   public abstract class Entity<TEntity, TEntityTevent, TEntityCreatedTevent, TTeventEntityIdGetter> : Component<TEntity, TEntityTevent>, IEquatable<TEntity>
      where TEntityTevent : class, TTaggregateTevent
      where TEntityCreatedTevent : TEntityTevent
      where TEntity : Entity<TEntity, TEntityTevent, TEntityCreatedTevent, TTeventEntityIdGetter>
      where TTeventEntityIdGetter : ITeventEntityIdGetter<TEntityTevent>
   {
      static readonly TTeventEntityIdGetter IdGetter = Constructor.For<TTeventEntityIdGetter>.DefaultConstructor.Instance();

      EntityId? _id;
      public EntityId Id => _id._assert().NotNull();

      ///<summary>Whether <paramref name="obj"/> is the same entity as this one: its actual type and its <see cref="Id"/> are the same. Their states may<br/>
      /// differ, as those of an older and a newer instance do.</summary>
      ///<remarks>An entity gets its <see cref="Id"/> from its created tevent. Before that it equals only itself: comparing it with another of its type,<br/>
      /// or getting its hash code, throws. A subclass that overrides this changes what <see cref="Equals(TEntity)"/>, <c>==</c> and <c>!=</c> return too.</remarks>
      public override bool Equals(object? obj) => ReferenceEquals(this, obj) || obj is TEntity other && other.GetType() == GetType() && other.Id == Id;

      ///<summary>Whether <paramref name="other"/> is the same entity as this one, as <see cref="Equals(object)"/> determines it.</summary>
      public bool Equals(TEntity? other) => Equals((object?)other);

      ///<summary>The hash code of the <see cref="Id"/>.</summary>
      public override int GetHashCode() => Id.GetHashCode();

      ///<summary>Whether both are the same entity, as <see cref="Equals(object)"/> determines it, or both are null.</summary>
      public static bool operator ==(Entity<TEntity, TEntityTevent, TEntityCreatedTevent, TTeventEntityIdGetter>? left,
                                     Entity<TEntity, TEntityTevent, TEntityCreatedTevent, TTeventEntityIdGetter>? right) => Equals(left, right);

      ///<summary>Whether they are different entities, as <see cref="Equals(object)"/> determines it, or only one is null.</summary>
      public static bool operator !=(Entity<TEntity, TEntityTevent, TEntityCreatedTevent, TTeventEntityIdGetter>? left,
                                     Entity<TEntity, TEntityTevent, TEntityCreatedTevent, TTeventEntityIdGetter>? right) => !Equals(left, right);

      ///<summary>Declares the tevent appliers of <typeparamref name="TEntity"/>, for it to store in a static field and return from its override of<br/>
      /// <see cref="TeventApplyingPart{TPart,TPartTevent}.TeventAppliers"/>. Every tevent dispatched to the entity must reach at least one of them.<br/>
      /// The routing starts with the entity's own applier of its created tevent, which gives it its <see cref="Id"/>. A tevent reaches every route<br/>
      /// it matches, one after another: that applier first, then those <paramref name="declare"/> declares, in the order declared.</summary>
      protected new static TeventRouting<TEntity, TEntityTevent> DeclareAppliers(Action<TeventRouting<TEntity, TEntityTevent>.Declaration> declare) => DeclareEntityAppliers(declare);

      ///<summary>What <see cref="DeclareAppliers"/> declares, for the removable entity, whose own adds its routes after the entity's.</summary>
      private protected static TeventRouting<TEntity, TEntityTevent> DeclareEntityAppliers(Action<TeventRouting<TEntity, TEntityTevent>.Declaration> declare) =>
         TeventRouting<TEntity, TEntityTevent>.DeclareAppliers(it =>
         {
            it.For<TEntityCreatedTevent>(static (entity, created) => entity._id = IdGetter.GetEntityId(created)._assert().NotNull());
            declare(it);
         });

      ///<summary>The collection that holds a parent's entities, which the parent's routing routes to with <c>Entities(...)</c>.</summary>
      public interface ICollectionManager : ITeventRoutedPart<TEntityTevent>
      {
         ///<summary>The entities, by id and in the order they were created.</summary>
         IReadOnlyEntityCollection<TEntity> Entities { get; }
      }

      ///<summary>A collection of the entities of <paramref name="parent"/>, the query model or component whose routing routes their tevents to it.</summary>
#pragma warning disable CA1000 //rationale:violation-approved:Magnus-2026-12-09: Called through the concrete entity class, such as Address.CreateSelfManagingCollection(this), so no caller writes a type argument.
      public static ICollectionManager CreateSelfManagingCollection(IParent parent) => new CollectionManager(parent);
#pragma warning restore CA1000

      internal class CollectionManager : RoutedEntityCollection<TEntity, TEntityTevent>, ICollectionManager
      {
#pragma warning disable CS0618 // This is just the type of infrastructure code the member is for
         internal CollectionManager(IParent parent) => parent.TeventAppliersInternal.AssertPartRoute<TEntityTevent>(parent, this);
#pragma warning restore CS0618

         public IReadOnlyEntityCollection<TEntity> Entities => ManagedEntities;

         protected override EntityId GetEntityId(TEntityTevent tevent) => IdGetter.GetEntityId(tevent)._assert().NotNull();
         protected override bool IsCreationTevent(TEntityTevent tevent) => tevent is TEntityCreatedTevent;
         protected override TEntity CreateEntity() => Constructor.For<TEntity>.DefaultConstructor.Instance();
      }
   }
}
