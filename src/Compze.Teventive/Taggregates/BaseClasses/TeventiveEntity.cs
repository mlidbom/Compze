using Compze.Abstractions;
using Compze.Internals.Contracts;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Teventive._private.Implementation;
using Compze.Teventive.Taggregates.Tevents;
using JetBrains.Annotations;
using Compze.Teventive.Taggregates.BaseClasses._internal;
using Compze.Teventive.Taggregates.BaseClasses._private;

namespace Compze.Teventive.Taggregates.BaseClasses;

[UsedImplicitly(ImplicitUseKindFlags.InstantiatedWithFixedConstructorSignature)]
public abstract class Tentity<TParent,
                              TParentTevent,
                              TParentTeventImplementation,
                              TTentity,
                              TTentityTeventImplementation,
                              TTentityTevent,
                              TTentityCreatedTevent,
                              TTentityTeventIdGetterSetter>
   : TeventiveComponent<TParent, TParentTevent, TParentTeventImplementation, TTentity, TTentityTevent, TTentityTeventImplementation>, IEquatable<TTentity>
   where TParent : ITeventiveInternals<TParentTevent, TParentTeventImplementation>
   where TParentTevent : class, ITaggregateTevent
   where TTentityTevent : class, TParentTevent
   where TParentTeventImplementation : TaggregateTevent, TParentTevent
   where TTentityTeventImplementation : TParentTeventImplementation, TTentityTevent
   where TTentityCreatedTevent : TTentityTevent
   where TTentity : Tentity<TParent, TParentTevent, TParentTeventImplementation, TTentity, TTentityTeventImplementation, TTentityTevent, TTentityCreatedTevent, TTentityTeventIdGetterSetter>
   where TTentityTeventIdGetterSetter : ITeventEntityIdGetterSetter<TTentityTeventImplementation, TTentityTevent>
{
   static Tentity() => TaggregateTypeValidator<TTentity, TTentityTeventImplementation, TTentityTevent>.AssertValidStaticStructure();

   static readonly TTentityTeventIdGetterSetter IdGetterSetter = Constructor.For<TTentityTeventIdGetterSetter>.DefaultConstructor.Instance();

   EntityId? _id;
   public EntityId Id => _id._assert().NotNull();

   protected Tentity(TParent taggregate) : base(taggregate) {}

   ///<summary>Whether <paramref name="obj"/> is the same tentity as this one: its actual type and its <see cref="Id"/> are the same. Their states may<br/>
   /// differ, as those of an older and a newer instance do.</summary>
   ///<remarks>A tentity gets its <see cref="Id"/> from its created tevent. Before that it equals only itself: comparing it with another of its type,<br/>
   /// or getting its hash code, throws. A subclass that overrides this changes what <see cref="Equals(TTentity)"/>, <c>==</c> and <c>!=</c> return too.</remarks>
   public override bool Equals(object? obj) => ReferenceEquals(this, obj) || obj is TTentity other && other.GetType() == GetType() && other.Id == Id;

   ///<summary>Whether <paramref name="other"/> is the same tentity as this one, as <see cref="Equals(object)"/> determines it.</summary>
   public bool Equals(TTentity? other) => Equals((object?)other);

   ///<summary>The hash code of the <see cref="Id"/>.</summary>
   public override int GetHashCode() => Id.GetHashCode();

   ///<summary>Whether both are the same tentity, as <see cref="Equals(object)"/> determines it, or both are null.</summary>
   public static bool operator ==(Tentity<TParent, TParentTevent, TParentTeventImplementation, TTentity, TTentityTeventImplementation, TTentityTevent, TTentityCreatedTevent, TTentityTeventIdGetterSetter>? left,
                                  Tentity<TParent, TParentTevent, TParentTeventImplementation, TTentity, TTentityTeventImplementation, TTentityTevent, TTentityCreatedTevent, TTentityTeventIdGetterSetter>? right) => Equals(left, right);

   ///<summary>Whether they are different tentities, as <see cref="Equals(object)"/> determines it, or only one is null.</summary>
   public static bool operator !=(Tentity<TParent, TParentTevent, TParentTeventImplementation, TTentity, TTentityTeventImplementation, TTentityTevent, TTentityCreatedTevent, TTentityTeventIdGetterSetter>? left,
                                  Tentity<TParent, TParentTevent, TParentTeventImplementation, TTentity, TTentityTeventImplementation, TTentityTevent, TTentityCreatedTevent, TTentityTeventIdGetterSetter>? right) => !Equals(left, right);

   ///<summary>Declares the tevent appliers of <typeparamref name="TTentity"/>, for it to store in a static field and return from its override of<br/>
   /// <see cref="TeventApplyingPart{TPart,TPartTevent}.TeventAppliers"/>. Every tevent dispatched to the entity must reach at least one of them.<br/>
   /// The routing starts with the entity's own applier of its created tevent, which gives it its <see cref="Id"/>. A tevent reaches every route<br/>
   /// it matches, one after another: that applier first, then those <paramref name="declare"/> declares, in the order declared.</summary>
   protected new static TeventRouting<TTentity, TTentityTevent> DeclareAppliers(Action<TeventRouting<TTentity, TTentityTevent>.Declaration> declare) => DeclareTentityAppliers(declare);

   ///<summary>What <see cref="DeclareAppliers"/> declares, for the subclasses of <see cref="Tentity{TParent,TParentTevent,TParentTeventImplementation,TTentity,TTentityTeventImplementation,TTentityTevent,TTentityCreatedTevent,TTentityTeventIdGetterSetter}"/><br/>
   /// whose own <c>DeclareAppliers</c> adds routes of theirs after the entity's.</summary>
   private protected static TeventRouting<TTentity, TTentityTevent> DeclareTentityAppliers(Action<TeventRouting<TTentity, TTentityTevent>.Declaration> declare) =>
      TeventRouting<TTentity, TTentityTevent>.DeclareAppliers(it =>
      {
         it.For<TTentityCreatedTevent>(static (entity, created) => entity._id = IdGetterSetter.GetEntityId(created)._assert().NotNull());
         declare(it);
      });

   protected override void Publish(TTentityTeventImplementation tevent)
   {
      var id = IdGetterSetter.GetEntityId(tevent);
      if(id is null)
      {
         IdGetterSetter.SetEntityId(tevent, Id);
      } else if(id != Id)
      {
         throw new Exception($"Attempted to raise tevent with EntityId: {id} from within entity with EntityId: {Id}");
      }

      base.Publish(tevent);
   }

   public interface ICollectionManager : IEntityCollectionManager<TTentity, TTentityTevent, TTentityTeventImplementation, TTentityCreatedTevent>, ITeventRoutedPart<TTentityTevent>;

#pragma warning disable CA1000 //rationale:violation-approved:Magnus-2026-12-09: Called through the concrete entity class, such as Address.CreateSelfManagingCollection(this), so no caller writes a type argument.
   public static ICollectionManager CreateSelfManagingCollection(TParent parent) => new CollectionManager(parent);
#pragma warning restore CA1000

   internal class CollectionManager : RoutedEntityCollection<TTentity, TTentityTevent>, ICollectionManager
   {
      static readonly TTentityTeventIdGetterSetter IdGetter = Constructor.For<TTentityTeventIdGetterSetter>.DefaultConstructor.Instance();

      readonly TParent _parent;

      public CollectionManager(TParent parent)
      {
         _parent = parent;
#pragma warning disable CS0618 // This is just the type of infrastructure code the member is for
         parent.TeventAppliersInternal.AssertPartRoute<TTentityTevent>(parent, this);
#pragma warning restore CS0618
      }

      protected override EntityId GetEntityId(TTentityTevent tevent) => IdGetter.GetEntityId(tevent)._assert().NotNull();
      protected override bool IsCreationTevent(TTentityTevent tevent) => tevent is TTentityCreatedTevent;

      ///<summary>A new entity of the parent. It applies its created tevent itself, which gives it its id.</summary>
      protected override TTentity CreateEntity() => Constructor.For<TTentity>.WithArguments<TParent>.Instance(_parent);

      public IReadOnlyEntityCollection<TTentity> Entities => ManagedEntities;

      public TTentity AddWhileRestoring(EntityId id)
      {
         State.Assert(((ITaggregateRestoreState)_parent).IsRestoringTaggregate,
                      $"A {typeof(TTentity).Name} is added without its created tevent only while its taggregate is being restored from a snapshot, by its RestoreFrom. Add it by publishing its created tevent, with {nameof(AddByPublishing)}.");
         var entity = CreateEntity();
         entity._id = id;
         ManagedEntities.Add(entity, id);
         return entity;
      }

      public TTentity AddByPublishing<TCreationTevent>(TCreationTevent creationTevent) where TCreationTevent : TTentityTeventImplementation, TTentityCreatedTevent
      {
#pragma warning disable CS0618 // This is just the type of infrastructure code the methods are for
         _parent.PublishInternal(creationTevent);
#pragma warning restore CS0618
         var result = ManagedEntities.InCreationOrder[^1];
         return result;
      }
   }
}
