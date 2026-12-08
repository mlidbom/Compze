using System.Runtime.ExceptionServices;
using Compze.Contracts;
using Compze.DependencyInjection._internal;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.LinqCE;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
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
            () => $"Component set '{setMembers.Key.FullName}' resolved {parentInstances.Count} instances for its {memberRegistrations.Count} member registrations.");

         memberRegistrations.Zip(parentInstances)
                            .ForEach(pair => childBuilder.Registrar.Register(pair.First.CreateChildRegistrationDelegatingToParentInstance(pair.Second)));
      }
   }

   protected abstract ContainerBuilder CreateConcreteBuilder();

   ///<summary>The stops this container runs as the first step of its disposal: set by the <see cref="ContainerBuilder"/> that built it.</summary>
   internal StopsThatPrecedeDisposal StopsThatPrecedeDisposal { private get; set; } = null!;

   bool _disposalHasBegun;

   ///<summary>Disposes the container, as <see cref="IDependencyInjectionContainer"/> says. First, while it still begins scopes, it stops<br/>
   /// the singletons whose stop needs it, such as a Tessaging engine that has tevents left for its observers to observe, and waits<br/>
   /// for them, holding this thread. Disposing a disposed container does nothing.</summary>
   ///<remarks>A failure to stop doesn't keep the components from being disposed: it is thrown afterwards, with the failures to<br/>
   /// dispose them, if any, in an <see cref="AggregateException"/>.</remarks>
   public void Dispose()
   {
      if(_disposalHasBegun) return;
      _disposalHasBegun = true;

      //todo:urgent: a synchronous wait on asynchronous work, through WaitUnwrappingException, which VSTHRD002 can't see: it holds
      //   this thread, and stalls while the thread pool is busy, when a stop has work left. See
      //   dev_docs/TODO/synchronous-paths-that-need-a-free-thread-pool-thread.md (Magnus, 2026-11-24).
      var failureToStop = FailureOf(() => StopsThatPrecedeDisposal.RunAsync().WaitUnwrappingException());
      //review-naming: DisposeComponents and DisposeComponentsAsync, new protected abstract members that a container adapter implements
      //   instead of overriding Dispose and DisposeAsync (2026-12-08).
      var failureToDispose = FailureOf(DisposeComponents);
      ThrowFailures(failureToStop, failureToDispose);
   }

   ///<summary>Disposes the container, as <see cref="IDependencyInjectionContainer"/> says. First, while it still begins scopes, it stops<br/>
   /// the singletons whose stop needs it, such as a Tessaging engine that has tevents left for its observers to observe, and awaits<br/>
   /// them: it may then go on disposing on the thread that the last of them completed on. Disposing a disposed container does nothing.</summary>
   ///<remarks>A failure to stop doesn't keep the components from being disposed: it is thrown afterwards, with the failures to<br/>
   /// dispose them, if any, in an <see cref="AggregateException"/>.</remarks>
   public async ValueTask DisposeAsync()
   {
      if(_disposalHasBegun) return;
      _disposalHasBegun = true;

      var failureToStop = await FailureOfAsync(StopsThatPrecedeDisposal.RunAsync).caf();
      //review-naming: DisposeComponentsAsync, as DisposeComponents in Dispose.
      var failureToDispose = await FailureOfAsync(() => DisposeComponentsAsync().AsTask()).caf();
      ThrowFailures(failureToStop, failureToDispose);
   }

   ///<summary>Disposes every component the container created, as <see cref="IDependencyInjectionContainer"/> says: called once, by<br/>
   /// <see cref="Dispose"/>, after the stops that precede it.</summary>
   protected abstract void DisposeComponents();

   ///<summary>Disposes every component the container created, as <see cref="IDependencyInjectionContainer"/> says: called once, by<br/>
   /// <see cref="DisposeAsync"/>, after the stops that precede it.</summary>
   protected abstract ValueTask DisposeComponentsAsync();

   static Exception? FailureOf(Action action)
   {
      try
      {
         action();
         return null;
      }
#pragma warning disable CA1031 // The components are disposed even when the stops fail, and every failure is thrown once they have been.
      catch(Exception failure)
#pragma warning restore CA1031
      {
         return failure;
      }
   }

   static async Task<Exception?> FailureOfAsync(Func<Task> action)
   {
      try
      {
         await action().caf();
         return null;
      }
#pragma warning disable CA1031 // The components are disposed even when the stops fail, and every failure is thrown once they have been.
      catch(Exception failure)
#pragma warning restore CA1031
      {
         return failure;
      }
   }

   static void ThrowFailures(Exception? failureToStop, Exception? failureToDispose)
   {
      if(failureToStop != null && failureToDispose != null) throw new AggregateException(failureToStop, failureToDispose);
      if((failureToStop ?? failureToDispose) is {} failure) ExceptionDispatchInfo.Throw(failure);
   }
}
