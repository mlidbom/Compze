namespace Compze.DependencyInjection._private;

/// <summary>
/// The service types a <see cref="ContainerBuilder"/>'s registrations provide, each either a singular service's or a component set's.<br/>
/// It refuses registrations that would register a singular service type twice, or a service type both as a singular service and as a<br/>
/// component set member.
/// </summary>
/// <remarks>
/// It is kept up to date as registrations are added, so checking a registration costs the same however many came before it.<br/>
/// That matters because a clone or child container builder receives each of its source container's registrations in a call of its own.
/// </remarks>
sealed class RegisteredServiceTypes
{
   readonly HashSet<Type> _singular = [];
   readonly HashSet<Type> _componentSet = [];

   /// <summary>Adds the service types of <paramref name="registrations"/>, or none of them when any is refused.</summary>
   internal void Add(IEnumerable<ComponentRegistration> registrations)
   {
      var theAddedOnes = new RegisteredServiceTypes();
      foreach(var registration in registrations) theAddedOnes.AddServiceTypesOf(registration);

      foreach(var serviceType in theAddedOnes._singular) AssertCanBeRegisteredAsSingular(serviceType);
      foreach(var serviceType in theAddedOnes._componentSet) AssertCanBeRegisteredAsAComponentSetMember(serviceType);

      _singular.UnionWith(theAddedOnes._singular);
      _componentSet.UnionWith(theAddedOnes._componentSet);
   }

   internal bool Contains(Type serviceType) => _singular.Contains(serviceType) || _componentSet.Contains(serviceType);

   internal bool IsAComponentSetServiceType(Type serviceType) => _componentSet.Contains(serviceType);

   void AddServiceTypesOf(ComponentRegistration registration)
   {
      foreach(var serviceType in registration.ServiceTypes)
      {
         if(registration.IsComponentSetMember)
         {
            AssertCanBeRegisteredAsAComponentSetMember(serviceType);
            _componentSet.Add(serviceType);
         } else
         {
            AssertCanBeRegisteredAsSingular(serviceType);
            _singular.Add(serviceType);
         }
      }
   }

   void AssertCanBeRegisteredAsSingular(Type serviceType)
   {
      if(_componentSet.Contains(serviceType))
         throw new InvalidOperationException($"Service type '{serviceType.FullName}' is already registered as a component set member and cannot also be registered as a singular service.");

      if(_singular.Contains(serviceType))
         throw new InvalidOperationException($"Service type '{serviceType.FullName}' is already registered.");
   }

   void AssertCanBeRegisteredAsAComponentSetMember(Type serviceType)
   {
      // Multiple registrations sharing a component set's service type is the entire point of a component set — no duplicate check here.
      if(_singular.Contains(serviceType))
         throw new InvalidOperationException($"Service type '{serviceType.FullName}' is already registered as a singular service and cannot also be registered as a component set member.");
   }
}
