using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;

namespace Compze.Teventive.Tessaging.Testing.Specifications.TheConsumersDomain;

#pragma warning disable CA1812 //Built by the consumer's application, never by the specifications.

///<summary>An animal, a taggregate whose exactly-once tevents an endpoint stores: published wrapped in an <see cref="AnimalTevent{T}"/>, unless a<br/>
/// class derived from it wraps them in a wrapper of its own.</summary>
abstract class Animal : Taggregate<Animal, IAnimalTevent, AnimalTevent, IAnimalTevent<IAnimalTevent>, AnimalTevent<AnimalTevent>>
{
   protected static readonly TeventRouting<Animal, IAnimalTevent> AnimalAppliers = DeclareAppliers(it => it.IgnoreUnhandled<IAnimalTevent>());

   protected override TeventRouting TeventAppliers => AnimalAppliers;

   protected Animal(TaggregateDependencies dependencies) : base(dependencies) {}
}

///<summary>A cat: an <see cref="Animal"/> that wraps its tevents in a <see cref="CatTevent{T}"/>.</summary>
sealed class Cat : Animal
{
   static readonly TeventRouting<Cat, IAnimalTevent> CatAppliers = AnimalAppliers.Extend<Cat>(_ => {});

   protected override TeventRouting TeventAppliers => CatAppliers;

   protected override Type WrapperTeventImplementation => typeof(CatTevent<>);

   public Cat(TaggregateDependencies dependencies) : base(dependencies) {}
}
