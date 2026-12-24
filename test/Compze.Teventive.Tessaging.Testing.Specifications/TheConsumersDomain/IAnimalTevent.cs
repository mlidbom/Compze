using Compze.Abstractions;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Teventive.Tessaging.Testing.Specifications.TheConsumersDomain;

#pragma warning disable CA1812 //Built by Compze, through reflection, never by the specifications.

interface IAnimalTevent<out T> : ITaggregateTevent<T> where T : IAnimalTevent;

interface IAnimalTevent : ITaggregateTeventWithIdentity, IExactlyOnceTevent
{
   interface Born : IAnimalTevent, ITaggregateCreatedTevent;

   interface Named : IAnimalTevent
   {
      string Name { get; }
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

   internal sealed class Named(string name) : AnimalTevent, IAnimalTevent.Named
   {
      public string Name { get; private set; } = name;
   }
}
