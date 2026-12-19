using Compze.Contracts;
using Compze.DependencyInjection._internal;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemBX.LinqBX;
using Compze.SystemBX;
using Compze.Threading.Tasks;

namespace Compze.DependencyInjection;

public abstract class DependencyInjectionContainer : IDependencyInjectionContainer
{
   static readonly ILogger Log = CompzeLogger.For<DependencyInjectionContainer>();

   readonly IReadOnlyList<ComponentRegistration> _registrations;
   readonly IReadOnlySet<Type> _singularServiceTypes;
   readonly IReadOnlySet<Type> _componentSetServiceTypes;

   protected DependencyInjectionContainer(IReadOnlyList<ComponentRegistration> registrations)
   {
      _registrations = registrations;
      _singularServiceTypes = registrations.Where(it => !it.IsComponentSetMember).SelectMany(it => it.ServiceTypes).ToHashSet();
      _componentSetServiceTypes = registrations.Where(it => it.IsComponentSetMember).SelectMany(it => it.ServiceTypes).ToHashSet();
   }

   /// <summary>
   /// Resolves the singular instance of <paramref name="serviceType"/>. Delegates to <see cref="ResolveCore"/> after asserting
   /// <paramref name="serviceType"/> was not registered as a component set member (<c>ForSet(...)</c>) — those are only
   /// resolvable through <see cref="ResolveSet"/>.
   /// </summary>
   public object Resolve(Type serviceType) => ComponentSetExclusivityGuard.Resolve(serviceType, _componentSetServiceTypes, ResolveCore);

   /// <summary>
   /// Resolves every component registered as a member of the <paramref name="serviceType"/> component set (<c>ForSet(...)</c>).
   /// Delegates to <see cref="ResolveSetCore"/> after asserting <paramref name="serviceType"/> was not registered as a singular
   /// service — those are only resolvable through <see cref="Resolve"/>.
   /// </summary>
   public IEnumerable<object> ResolveSet(Type serviceType) => ComponentSetExclusivityGuard.ResolveSet(serviceType, _singularServiceTypes, ResolveSetCore);

   /// <summary>The concrete container's own singular resolution — see <see cref="Resolve"/> for the exclusivity guard around it.</summary>
   protected abstract object ResolveCore(Type serviceType);

   /// <summary>The concrete container's own component-set resolution — see <see cref="ResolveSet"/> for the exclusivity guard around it.</summary>
   protected abstract IEnumerable<object> ResolveSetCore(Type serviceType);

   //refactor: RootResolver and ScopeFactory are explicit interface implementations, and the container builders' Build() returns
   //   the concrete container (MicrosoftContainerBuilder.Build() returns MicrosoftContainer), so container.RootResolver doesn't
   //   compile on what Build() returns: a consumer has to type the builder or the container as its interface. (website-and-docs, 2026-11-24)
#pragma warning disable CA1033 // Concrete subclasses always implement IRootResolver and IScopeFactory themselves; these explicit-interface impls just downcast and there is nothing for subclasses to override.
   IRootResolver IDependencyInjectionContainer.RootResolver => (IRootResolver)this;
   IScopeFactory IDependencyInjectionContainer.ScopeFactory => (IScopeFactory)this;
#pragma warning restore CA1033

   IContainerBuilder IDependencyInjectionContainer.CreateCloneContainerBuilder() => CreateCloneContainerBuilder();

   protected virtual ContainerBuilder CreateCloneContainerBuilder()
   {
      Log.Info($"Cloning IDependencyInjectionContainer: {GetHashCode()}");
      IRootResolver sourceRootResolver = (IRootResolver)this;
      var cloneBuilder = CreateConcreteBuilder();
      cloneBuilder.IsClone = true;

      RegistrationsToCopy()
        .ForEach(action: registration => cloneBuilder.Registrar.Register(registration.CreateCloneRegistration(sourceRootResolver)));

      return cloneBuilder;
   }

   ///<summary>The registrations a clone or a child container copies: all but the defaults the container supplied itself, which it<br/>
   /// supplies again when it is built, unless a registration of its own supplies the service.</summary>
   IEnumerable<ComponentRegistration> RegistrationsToCopy() => _registrations.Where(it => !it.IsSuppliedByTheContainerItself);

   IContainerBuilder IDependencyInjectionContainer.CreateChildContainerBuilder() => CreateChildContainerBuilder();

   public virtual ContainerBuilder CreateChildContainerBuilder()
   {
      Log.Info($"Creating child container builder from IDependencyInjectionContainer: {GetHashCode()}");
      IRootResolver parentRootResolver = (IRootResolver)this;
      var childBuilder = CreateConcreteBuilder();

      RegistrationsToCopy().Where(it => !it.IsComponentSetMember)
                    .ForEach(registration => childBuilder.Registrar.Register(registration.CreateChildRegistration(parentRootResolver)));

      RegistrationsToCopy().Where(it => it.IsComponentSetMember)
                    .GroupBy(it => it.ServiceTypes.Single())
                    .ForEach(RegisterComponentSetInChild);

      return childBuilder;

      void RegisterComponentSetInChild(IGrouping<Type, ComponentRegistration> setMembers)
      {
         if(setMembers.All(it => it.Lifestyle != Lifestyle.Singleton))
         {
            // Non-singleton set members follow the same child semantics as their singular counterparts: the registration is copied and the child creates fresh instances.
            setMembers.ForEach(member => childBuilder.Registrar.Register(member.CreateChildRegistration(parentRootResolver)));
            return;
         }

         if(setMembers.Any(it => it.Lifestyle != Lifestyle.Singleton))
            throw new InvalidOperationException(
               $"Component set '{setMembers.Key.FullName}' mixes {Lifestyle.Singleton} members with other lifestyles. "
             + "A child container fetches the parent's singleton set members through ResolveSet, which would also instantiate the set's non-singleton members from the root scope, "
             + "so such a set cannot cross into a child container. Register the set's members with a single lifestyle.");

         // Singleton set members delegate to the parent like every other singleton — same instances, not disposed by the child.
         // Singular resolution is forbidden for a component set's service type, so the parent's whole set is resolved once and
         // handed out one instance per member registration. Which instance lands on which member registration is unobservable —
         // the child's set contains exactly the parent's instances either way.
         var parentInstances = ResolveSet(setMembers.Key).ToList();
         var memberRegistrations = setMembers.ToList();
         Contract.State.Assert(parentInstances.Count == memberRegistrations.Count,
            $"Component set '{setMembers.Key.FullName}' resolved {parentInstances.Count} instances for its {memberRegistrations.Count} member registrations.");

         memberRegistrations.Zip(parentInstances)
                            .ForEach(pair => childBuilder.Registrar.Register(pair.First.CreateChildRegistrationDelegatingToParentInstance(pair.Second)));
      }
   }

   protected abstract ContainerBuilder CreateConcreteBuilder();

   ///<summary>The asynchronous disposals of the scopes of synchronous runs, which this container finishes before it disposes its<br/>
   /// components.</summary>
   internal PendingScopeDisposals PendingScopeDisposals { get; } = new();

   internal DisposalRequirements DisposalRequirements { get; init; } = new();

   bool _disposalHasBegun;

   ///<summary>Disposes components on the calling thread. If a component requires asynchronous disposal, or the asynchronous disposal<br/>
   /// of a synchronous run's scope is still running, throws <see cref="InvalidOperationException"/> before disposing anything. Use<br/>
   /// <see cref="DisposeAsync"/> to dispose them. Disposing a disposed container does nothing.</summary>
   public void Dispose()
   {
      if(_disposalHasBegun) return;
      DisposalRequirements.AssertCanDisposeSynchronously();
      PendingScopeDisposals.AssertAllFinished();
      _disposalHasBegun = true;

      FailureGatherer.RunEach(BothTheScopesAndTheComponentsFailedToDispose,
                              PendingScopeDisposals.ThrowWhatTheyFailedOn,
                              //review-naming: DisposeComponents and DisposeComponentsAsync, new protected abstract members that a container
                              //   adapter implements instead of overriding Dispose and DisposeAsync (2026-12-08).
                              DisposeComponents);
   }

   ///<summary>Disposes the container, as <see cref="IDependencyInjectionContainer"/> says. First it finishes the asynchronous disposals<br/>
   /// of the scopes of synchronous runs, whose components may depend on its own: it may then go on disposing on the thread that the<br/>
   /// last of them completed on. Disposing a disposed container does nothing.</summary>
   ///<remarks>A scope's failure to dispose doesn't keep the components from being disposed: it is thrown afterwards, with the<br/>
   /// failures to dispose them, if any, in an <see cref="AggregateException"/>.</remarks>
   public async ValueTask DisposeAsync()
   {
      if(_disposalHasBegun) return;
      _disposalHasBegun = true;

      await FailureGatherer.RunEachAsync(BothTheScopesAndTheComponentsFailedToDispose,
                                         PendingScopeDisposals.FinishAsync,
                                         //review-naming: DisposeComponentsAsync, as DisposeComponents in Dispose.
                                         () => DisposeComponentsAsync().AsTask()).caf();
   }

   const string BothTheScopesAndTheComponentsFailedToDispose = "The container failed both to finish disposing the scopes of synchronous runs, and to dispose its components.";

   ///<summary>Disposes every component the container created, as <see cref="IDependencyInjectionContainer"/> says: called once, by<br/>
   /// <see cref="Dispose"/>, after the scopes of synchronous runs have been disposed.</summary>
   protected abstract void DisposeComponents();

   ///<summary>Disposes every component the container created, as <see cref="IDependencyInjectionContainer"/> says: called once, by<br/>
   /// <see cref="DisposeAsync"/>, after the scopes of synchronous runs have been disposed.</summary>
   protected abstract ValueTask DisposeComponentsAsync();
}
