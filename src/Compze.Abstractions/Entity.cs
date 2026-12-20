using System.Diagnostics;
using Compze.Contracts;

namespace Compze.Abstractions;

///<summary>Base class for an <see cref="IEntity"/>: an object whose identity is its <see cref="Id"/>, which it retains through every change, and<br/>
/// through any number of persist and load cycles.</summary>
[DebuggerDisplay("{GetType().Name} Id={Id}")]
public class Entity<TEntity> : IEntity where TEntity : Entity<TEntity>
{
   ///<summary>An entity whose <see cref="Id"/> is the <see cref="EntityId"/> of <paramref name="id"/>.</summary>
   protected Entity(Guid id) : this(new EntityId(id)) {}

   ///<summary>An entity whose <see cref="Id"/> is <paramref name="id"/>.</summary>
   protected Entity(EntityId id) => _id = id;

   ///<summary>An entity with a new <see cref="Id"/>.</summary>
   protected Entity() : this(EntityId.New()) {}

   EntityId _id;

   /// <inheritdoc />
   public virtual EntityId Id
   {
      get => _id._assert().NotNull();
      [Obsolete(ObsoleteMessage.ForInternalUseOnly)]
      protected set => _id = Argument.NotNull(value).__(value);
   }

   ///<summary>Returns a string similar to: MyType:MyId</summary>
   public override string ToString() => $"{GetType().Name}:{Id}";
}
