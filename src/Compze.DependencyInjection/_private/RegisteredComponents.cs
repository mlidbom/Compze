using System.Collections;

namespace Compze.DependencyInjection._private;

/// <summary>
/// A <see cref="ContainerBuilder"/>'s registrations, in the order they were added, and which of them provide each service type.<br/>
/// A service type is provided by one singular registration, or by any number of component set members: it refuses registrations<br/>
/// that would break that.
/// </summary>
/// <remarks>
/// Finding the registrations of a service type costs the same however many registrations there are. A clone's or a child's builder<br/>
/// receives each of its source container's registrations in a call of its own, each checked against those before it, and<br/>
/// <see cref="ContainerBuilder.Build"/> looks up the registrations providing each dependency of every registration.
/// </remarks>
sealed class RegisteredComponents : IReadOnlyList<ComponentRegistration>
{
   readonly List<ComponentRegistration> _inTheOrderAdded = [];
   readonly Dictionary<Type, List<ComponentRegistration>> _byServiceType = [];

   /// <summary>Adds <paramref name="registrations"/>, or none of them when any is refused.</summary>
   internal void Add(IReadOnlyCollection<ComponentRegistration> registrations)
   {
      AssertCanBeAdded(registrations);
      foreach(var registration in registrations)
      {
         _inTheOrderAdded.Add(registration);
         foreach(var serviceType in registration.ServiceTypes) ProvidersListOf(serviceType).Add(registration);
      }
   }

   /// <summary>The registrations that provide <paramref name="serviceType"/>, in the order they were added: none, one singular<br/>
   /// registration, or a component set's members.</summary>
   internal IReadOnlyList<ComponentRegistration> ProvidersOf(Type serviceType) => _byServiceType.TryGetValue(serviceType, out var providers) ? providers : [];

   internal bool ProvideService(Type serviceType) => _byServiceType.ContainsKey(serviceType);

   internal bool IsAComponentSetServiceType(Type serviceType) => ProvidersOf(serviceType) is [{ IsComponentSetMember: true }, ..];

   public int Count => _inTheOrderAdded.Count;
   public ComponentRegistration this[int index] => _inTheOrderAdded[index];
   public IEnumerator<ComponentRegistration> GetEnumerator() => _inTheOrderAdded.GetEnumerator();
   IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

   List<ComponentRegistration> ProvidersListOf(Type serviceType)
   {
      if(!_byServiceType.TryGetValue(serviceType, out var providers)) _byServiceType[serviceType] = providers = [];
      return providers;
   }

   /// <summary>Checks each of <paramref name="registrations"/> against those already added, and against those before it among<br/>
   /// <paramref name="registrations"/>, before any is added.</summary>
   void AssertCanBeAdded(IEnumerable<ComponentRegistration> registrations)
   {
      var providersAmongTheAddedOnes = new Dictionary<Type, ComponentRegistration>();
      foreach(var registration in registrations)
      {
         foreach(var serviceType in registration.ServiceTypes)
         {
            if((AnyProviderOf(serviceType) ?? providersAmongTheAddedOnes.GetValueOrDefault(serviceType)) is {} alreadyProviding)
               AssertCanProvideAlongside(serviceType, registration, alreadyProviding);
            providersAmongTheAddedOnes.TryAdd(serviceType, registration);
         }
      }
   }

   ComponentRegistration? AnyProviderOf(Type serviceType) => _byServiceType.TryGetValue(serviceType, out var providers) ? providers[0] : null;

   static void AssertCanProvideAlongside(Type serviceType, ComponentRegistration registration, ComponentRegistration alreadyProviding)
   {
      // Multiple registrations sharing a component set's service type is the entire point of a component set.
      if(registration.IsComponentSetMember && alreadyProviding.IsComponentSetMember) return;

      if(registration.IsComponentSetMember)
         throw new InvalidOperationException($"Service type '{serviceType.FullName}' is already registered as a singular service and cannot also be registered as a component set member.");

      if(alreadyProviding.IsComponentSetMember)
         throw new InvalidOperationException($"Service type '{serviceType.FullName}' is already registered as a component set member and cannot also be registered as a singular service.");

      throw new InvalidOperationException($"Service type '{serviceType.FullName}' is already registered.");
   }
}
