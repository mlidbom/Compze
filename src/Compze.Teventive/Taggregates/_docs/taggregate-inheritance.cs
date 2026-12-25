using Compze.Abstractions;
using Compze.Tessaging.TessageBus;
using Compze.Teventive;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;
using static System.Console;

#pragma warning disable // Documentation example code: deliberately illustrative fragments (empty marker interfaces, never-instantiated examples), not production code.
// ReSharper disable NotAccessedVariable
// ReSharper disable RedundantAssignment

// ReSharper disable once CheckNamespace
namespace Compze.Documentation.Teventive.Taggregates.InheritingTaggregates;

#region noises1
interface IAnimalTevent : ITaggregateTevent
{
   interface IBorn : IAnimalTevent, ITaggregateCreatedTevent;
}
#endregion
#region noises1wrapped
interface IAnimalTevent<out T> : ITaggregateTevent<T> where T : IAnimalTevent;
interface ICatTevent<out T> : IAnimalTevent<T> where T : IAnimalTevent;
interface IDogTevent<out T> : IAnimalTevent<T> where T : IAnimalTevent;
#endregion

#region tevent-classes
abstract class AnimalTevent : TaggregateTevent, IAnimalTevent
{
   protected AnimalTevent() {}
   AnimalTevent(EntityId taggregateId) : base(taggregateId) {}

   internal class Born(EntityId taggregateId) : AnimalTevent(taggregateId), IAnimalTevent.IBorn;
}

class AnimalTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IAnimalTevent<T> where T : IAnimalTevent;
class CatTevent<T>(T tevent) : AnimalTevent<T>(tevent), ICatTevent<T> where T : IAnimalTevent;
class DogTevent<T>(T tevent) : AnimalTevent<T>(tevent), IDogTevent<T> where T : IAnimalTevent;
#endregion

#region animal
abstract class Animal :
   Taggregate<Animal, IAnimalTevent, AnimalTevent, IAnimalTevent<IAnimalTevent>, AnimalTevent<AnimalTevent>>
{
   protected Animal(TaggregateDependencies dependencies) : base(dependencies) {}

   protected static readonly TeventRouting<Animal, IAnimalTevent> AnimalAppliers = DeclareAppliers(it => it
     .For<IAnimalTevent.IBorn>(static (animal, born) => animal.TimeOfBirth = born.UtcTimeStamp));

   public DateTimeOffset TimeOfBirth { get; private set; }

   public void RegisterBirth() => Publish(new AnimalTevent.Born(EntityId.New()));
}
#endregion

#region cat-and-dog
class Cat : Animal
{
   static readonly TeventRouting<Cat, IAnimalTevent> CatAppliers = AnimalAppliers.Extend<Cat>(_ => {});
   protected override TeventRouting TeventAppliers => CatAppliers;

   protected override Type WrapperTeventImplementation => typeof(CatTevent<>);

   public Cat(TaggregateDependencies dependencies) : base(dependencies) {}
}

class Dog : Animal
{
   static readonly TeventRouting<Dog, IAnimalTevent> DogAppliers = AnimalAppliers.Extend<Dog>(_ => {});
   protected override TeventRouting TeventAppliers => DogAppliers;

   protected override Type WrapperTeventImplementation => typeof(DogTevent<>);

   public Dog(TaggregateDependencies dependencies) : base(dependencies) {}
}
#endregion

class Examples
{
   public void ShowEnumerableCovariance()
   {
      #region enumerable-type-compatibility
      IEnumerable<object> objects = [new(), new()];
      IEnumerable<string> strings = ["1", "2"];
      objects = strings;
      #endregion
   }

   public void RegisterBirthHandlers()
   {
      IBestEffortTeventHandlerRegistrar registrar = null!;

      #region doglistener
      registrar
        .ForTevent<IDogTevent<IAnimalTevent.IBorn>>(born => WriteLine($"Dog Id:{born.Tevent.TaggregateId} was born!"));
      #endregion
      #region catlistener
      registrar
        .ForTevent<ICatTevent<IAnimalTevent.IBorn>>(born => WriteLine($"Cat Id:{born.Tevent.TaggregateId} was born!"));
      #endregion
      #region animallistener
      registrar
        .ForTevent<IAnimalTevent.IBorn>(born => WriteLine($"Animal Id:{born.TaggregateId} was born!"));
      #endregion

      #region wrappedanimallistener
      registrar
        .ForTevent<IAnimalTevent<IAnimalTevent.IBorn>>(born => WriteLine(born switch
         {
            ICatTevent<IAnimalTevent.IBorn> => $"A cat was born: {born.Tevent.TaggregateId}",
            IDogTevent<IAnimalTevent.IBorn> => $"A dog was born: {born.Tevent.TaggregateId}",
            _                               => $"Another animal was born: {born.Tevent.TaggregateId}"
         }));
      #endregion
   }
}
