using Compze.Abstractions;
using Compze.SerializedData;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Teventive.TeventStore.Testing.Specifications.TheConsumersDomain;

#pragma warning disable CA1812 //Built by Compze, through reflection, never by the specifications.

interface IAnimalTevent<out T> : ITaggregateTevent<T> where T : IAnimalTevent;

interface IAnimalTevent : ITaggregateTeventWithIdentity
{
   interface Born : IAnimalTevent, ITaggregateCreatedTevent;

   ///<summary>An animal was given its <see cref="Name"/>, which was stored as <c>Called</c> before version 2 of the assembly's serialized data.</summary>
   interface Named : IAnimalTevent
   {
      [RenamedFrom("Called", version: 2)] string Name { get; }
      Option<string> Nickname { get; }
   }
}

class AnimalTevent<T>(T tevent) : TaggregateTevent<T>(tevent), IAnimalTevent<T> where T : IAnimalTevent;

interface ICatTevent<out T> : IAnimalTevent<T> where T : IAnimalTevent;

class CatTevent<T>(T tevent) : AnimalTevent<T>(tevent), ICatTevent<T> where T : IAnimalTevent;

abstract class AnimalTevent : TaggregateTeventWithIdentity, IAnimalTevent
{
   protected AnimalTevent() {}
   protected AnimalTevent(EntityId taggregateId) : base(taggregateId) {}

   internal sealed class Born(EntityId animal) : AnimalTevent(animal), IAnimalTevent.Born;

   internal sealed class Named(string name, Option<string> nickname) : AnimalTevent, IAnimalTevent.Named
   {
      public string Name { get; private set; } = name;
      public Option<string> Nickname { get; private set; } = nickname;
   }
}
