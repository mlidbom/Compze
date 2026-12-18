using Compze.Abstractions;
using Compze.Teventive;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;

namespace Compze.Serialization.SystemTextJson.Testing.Specifications.TheConsumersDomain;

#pragma warning disable CA1812 //Built by Compze, through reflection, never by the specifications.

///<summary>An animal, a taggregate whose tevents the tevent store keeps: published wrapped in an <see cref="AnimalTevent{T}"/>, unless a<br/>
/// class derived from it wraps them in a wrapper of its own.</summary>
abstract class Animal : Taggregate<Animal, IAnimalTevent, AnimalTevent, IAnimalTevent<IAnimalTevent>, AnimalTevent<AnimalTevent>>
{
   protected static readonly TeventRouting<Animal, IAnimalTevent> AnimalAppliers = DeclareAppliers(it => it
     .For<IAnimalTevent.Born>(static (_, _) => {})
     .For<IAnimalTevent.Named>(static (animal, tevent) => animal.Name = tevent.Name));

   protected override TeventRouting TeventAppliers => AnimalAppliers;

   protected Animal(TaggregateDependencies dependencies) : base(dependencies) {}

   protected string Name { get; private set; } = "";

   protected void RestoreName(string name) => Name = name;
}

///<summary>A cat: an <see cref="Animal"/> that wraps its tevents in a <see cref="CatTevent{T}"/>, and that a memory image state store keeps<br/>
/// as a <see cref="CatSnapshot"/>.</summary>
sealed class Cat : Animal, ISnapshotable<Cat, CatSnapshot>
{
   static readonly TeventRouting<Cat, IAnimalTevent> CatAppliers = AnimalAppliers.Extend<Cat>(_ => {});

   protected override TeventRouting TeventAppliers => CatAppliers;

   protected override Type WrapperTeventImplementation => typeof(CatTevent<>);

   public Cat(TaggregateDependencies dependencies) : base(dependencies) {}

   public CatSnapshot TakeSnapshot() => new(Id, Name, nickname: null, collar: Option.None, toys: [], favourite: null, livesLeft: 9);

   public void RestoreFrom(CatSnapshot snapshot)
   {
      RestoreIdentity(snapshot.Id);
      RestoreName(snapshot.Name);
   }
}
