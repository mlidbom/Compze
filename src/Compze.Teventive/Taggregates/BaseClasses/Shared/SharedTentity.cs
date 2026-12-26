using Compze.Abstractions;
using Compze.Internals.Contracts;
using Compze.Tessaging;
using Compze.Tessaging.TessageTypes;
using JetBrains.Annotations;

namespace Compze.Teventive.Taggregates.BaseClasses.Shared;

///<summary>The tevent contract of a <see cref="SharedTentity{TTentity,TTentityTevent,TTentityCreatedTevent}"/>: every tevent carries the<br/>
/// <see cref="EntityId"/> of the tentity it belongs to, as ordinary domain data. That id is how a<br/>
/// <see cref="SharedTentityCollection{TTentity,TTentityTevent,TTentityCreatedTevent}"/> routes each tevent to the right tentity instance -<br/>
/// it is entity identity ("which tentity"), a different thing entirely from a tessage's <see cref="TessageId"/> ("which publication"),<br/>
/// which a shared teventive's tevents do not carry at all.</summary>
public interface ISharedTentityTevent : ITevent
{
   EntityId EntityId { get; }
}

///<summary>Base class for shared tentities: tevent-sourced entities-with-identity that, like a <see cref="SharedTomponent{TTomponentTevent}"/>, are NOT<br/>
/// tied to one specific taggregate. Shared tentities live in a <see cref="SharedTentityCollection{TTentity,TTentityTevent,TTentityCreatedTevent}"/>,<br/>
/// which occupies one slot of its owner's class: the whole collection publishes through one adopting wrapper tevent type, and individual tentities<br/>
/// are distinguished by the <see cref="ISharedTentityTevent.EntityId"/> their tevents carry.</summary>
[UsedImplicitly(ImplicitUseKindFlags.InstantiatedWithFixedConstructorSignature)]
public abstract class SharedTentity<TTentity, TTentityTevent, TTentityCreatedTevent> : IEquatable<TTentity>
   where TTentity : SharedTentity<TTentity, TTentityTevent, TTentityCreatedTevent>
   where TTentityTevent : class, ISharedTentityTevent
   where TTentityCreatedTevent : class, TTentityTevent
{
   readonly ISharedTomponentInternals<TTentityTevent> _collection;

   EntityId? _id;
   public EntityId Id => _id._assert().NotNull();

   protected SharedTentity(SharedTentityCollection<TTentity, TTentityTevent, TTentityCreatedTevent> collection)
   {
      // ReSharper disable once VirtualMemberCallInConstructor The routing is a table in a static field, and the assertion that the class declares its own must run at construction.
      TeventRouting.AssertTeventAppliersDeclared(this, TeventAppliers);
      _collection = collection;
   }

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
   public static bool operator ==(SharedTentity<TTentity, TTentityTevent, TTentityCreatedTevent>? left,
                                  SharedTentity<TTentity, TTentityTevent, TTentityCreatedTevent>? right) => Equals(left, right);

   ///<summary>Whether they are different tentities, as <see cref="Equals(object)"/> determines it, or only one is null.</summary>
   public static bool operator !=(SharedTentity<TTentity, TTentityTevent, TTentityCreatedTevent>? left,
                                  SharedTentity<TTentity, TTentityTevent, TTentityCreatedTevent>? right) => !Equals(left, right);

   ///<summary>The routing of this tentity's class to its tevent appliers: the table the class declares with <see cref="DeclareAppliers"/>, or a<br/>
   /// subclass with <see cref="TeventRouting{TInstance,TTevent}.Extend{TSubclass}"/>, stores in a static field, and returns from its override:<br/>
   /// <c>protected override TeventRouting TeventAppliers => Appliers;</c><br/>
   /// Every class overrides it with its own: one that inherits its base class's is rejected when it is constructed. A shared tentity has no<br/>
   /// tevent handlers.</summary>
   protected abstract TeventRouting TeventAppliers { get; }

   ///<summary>Declares the tevent appliers of <typeparamref name="TTentity"/>, for it to store in a static field and return from its override of<br/>
   /// <see cref="TeventAppliers"/>. Every tevent the tentity publishes must reach at least one of them.<br/>
   /// The routing starts with the tentity's own applier of its created tevent, which gives it its <see cref="Id"/>. A tevent reaches every route<br/>
   /// it matches, one after another: that applier first, then those <paramref name="declare"/> declares, in the order declared.</summary>
   protected static TeventRouting<TTentity, TTentityTevent> DeclareAppliers(Action<TeventRouting<TTentity, TTentityTevent>.Declaration> declare) =>
      TeventRouting<TTentity, TTentityTevent>.DeclareAppliers(it =>
      {
         it.For<TTentityCreatedTevent>(static (tentity, created) => tentity._id = created.EntityId);
         declare(it);
      });

   ///<summary>Publishes <paramref name="tevent"/> through the collection's slot. The tevent must carry this tentity's <see cref="Id"/> -<br/>
   /// a shared tentity's tevents state their <see cref="ISharedTentityTevent.EntityId"/> explicitly at creation; nothing stamps it in later.</summary>
   protected void Publish(TTentityTevent tevent)
   {
      State.Assert(Equals(tevent.EntityId, Id), $"Attempted to publish a tevent with {nameof(ISharedTentityTevent.EntityId)}: {tevent.EntityId} from within the tentity with {nameof(Id)}: {Id}");
#pragma warning disable CS0618 // This is just the type of infrastructure code the member is for
      _collection.PublishInternal(tevent);
#pragma warning restore CS0618
   }

   ///<summary>Gives this new tentity, being restored with its owner from a snapshot, its id, as its created tevent would.</summary>
   internal void RestoreId(EntityId id) => _id = id;

   ///<summary>Applies a tevent the collection routes to this tentity, still in its slot's adopting wrapper tevent.</summary>
   internal void ApplyAdopted(IPublisherTevent<TTentityTevent> adopted) => TeventAppliers.Dispatch(this, adopted);
}
