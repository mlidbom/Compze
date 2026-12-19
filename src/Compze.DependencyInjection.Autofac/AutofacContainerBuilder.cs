using Autofac;
using Autofac.Builder;
using Compze.DependencyInjection._internal;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Autofac._private;
using Compze.DependencyInjection.Autofac._private.SystemBX.LinqBX;

namespace Compze.DependencyInjection.Autofac;

public sealed class AutofacContainerBuilder : ContainerBuilder, IAutofacBuilderInternals
{
   readonly global::Autofac.ContainerBuilder _containerBuilder = new();

   public override AutofacContainer Build(ContainerOptions? options = null) => (AutofacContainer)base.Build(options);

   protected override void RegisterInContainer(ComponentRegistration[] registrations)
   {
      // Guards a component-factory-injected or scope-level IServiceResolver against resolving through the wrong one of
      // Resolve/ResolveSet — see DependencyInjectionContainer.Resolve/ResolveSet for the equivalent root-level guard.
      var componentSetServiceTypes = registrations.Where(it => it.IsComponentSetMember).SelectMany(it => it.ServiceTypes).ToHashSet();
      var singularServiceTypes = registrations.Where(it => !it.IsComponentSetMember).SelectMany(it => it.ServiceTypes).ToHashSet();

      _containerBuilder.Register(componentContext =>
      {
         var scope = componentContext.Resolve<ILifetimeScope>();
         return new ScopeResolver(
            serviceType => ComponentSetExclusivityGuard.Resolve(serviceType, componentSetServiceTypes, scope.Resolve),
            serviceType => ComponentSetExclusivityGuard.ResolveSet(serviceType, singularServiceTypes, resolvedServiceType => ResolveAll(scope, resolvedServiceType)));
      }).InstancePerLifetimeScope();
      _containerBuilder.Register(componentContext => (IScopeResolver)componentContext.Resolve<ScopeResolver>())
                       .As<IScopeResolver>()
                       .InstancePerLifetimeScope();
      ComponentDisposal.RegisterIn(_containerBuilder);

      foreach(var registration in registrations)
      {
         var serviceTypes = registration.ServiceTypes.ToArray();

         switch(registration.Lifestyle)
         {
            case Lifestyle.Singleton:
               if(registration.InstantiationSpec.SingletonInstance is {} instance)
               {
                  serviceTypes.ForEach(serviceType => _containerBuilder.RegisterInstance(instance)
                                                                       .As(serviceType)
                                                                       .ExternallyOwned());
               } else
               {
                  RegisterComponentThatCompzeDisposes(registration.InstantiationSpec, componentContext => registration.InstantiationSpec.RunFactoryMethod(LifetimeStableResolver(componentContext, componentSetServiceTypes, singularServiceTypes)))
                    .As(serviceTypes)
                    .SingleInstance();
               }

               break;
            case Lifestyle.Scoped:
               RegisterComponentThatCompzeDisposes(registration.InstantiationSpec, componentContext =>
                  {
                     if(!Options.AllowScopedResolutionFromRoot)
                     {
                        var currentScope = componentContext.Resolve<ILifetimeScope>();
                        if(currentScope.Tag is "root")
                           throw new InvalidOperationException(
                              $"Cannot resolve scoped service '{serviceTypes[0].FullName}' from the root container. "
                              + "Scoped services must be resolved within a scope. Call BeginScope() first, or set "
                              + "ContainerOptions.AllowScopedResolutionFromRoot to opt into the broken-by-design behavior.");
                     }

                     return registration.InstantiationSpec.RunFactoryMethod(componentContext.Resolve<ScopeResolver>());
                  })
                 .As(serviceTypes)
                 .InstancePerLifetimeScope();
               break;
            case Lifestyle.TrackedTransient:
               RegisterComponentThatCompzeDisposes(registration.InstantiationSpec, componentContext => registration.InstantiationSpec.RunFactoryMethod(LifetimeStableResolver(componentContext, componentSetServiceTypes, singularServiceTypes)))
                 .As(serviceTypes)
                 .InstancePerDependency();
               break;
            default:
               throw new ArgumentOutOfRangeException(nameof(registrations), registration.Lifestyle, $"Unsupported lifestyle: {registration.Lifestyle}");
         }
      }
   }

   ///<summary>
   /// Registers a component that <paramref name="createComponent"/> creates, and that Compze, not Autofac, disposes when its lifetime<br/>
   /// scope is disposed: through the scope's <see cref="ComponentDisposal"/>, which disposes them all even when some fail to dispose.
   ///</summary>
   IRegistrationBuilder<object, SimpleActivatorData, SingleRegistrationStyle> RegisterComponentThatCompzeDisposes(InstantiationSpec factory, Func<IComponentContext, object> createComponent) =>
      _containerBuilder.Register(componentContext =>
                        {
                           if(factory.FactoryDeclaresAsyncOnlyComponent)
                              componentContext.Resolve<DisposalRequirements>().AssertCanCreate(factory.FactoryMethodReturnType);
                           var component = createComponent(componentContext);
                           ComponentDisposal.DisposeWithItsLifetimeScope(component, componentContext);
                           return component;
                        })
                       .ExternallyOwned();

   // Wraps the Resolve of the owning ILifetimeScope, NOT of the IComponentContext. The context is only valid during the
   // current resolve operation, but a component may hold onto its IServiceResolver and resolve through it later — e.g. an
   // IServiceResolver<T> taken to break a circular dependency. The lifetime scope stays valid for the component's lifetime.
   static ServiceResolver LifetimeStableResolver(IComponentContext componentContext, IReadOnlySet<Type> componentSetServiceTypes, IReadOnlySet<Type> singularServiceTypes)
   {
      var scope = componentContext.Resolve<ILifetimeScope>();
      return new ServiceResolver(
         serviceType => ComponentSetExclusivityGuard.Resolve(serviceType, componentSetServiceTypes, scope.Resolve),
         serviceType => ComponentSetExclusivityGuard.ResolveSet(serviceType, singularServiceTypes, resolvedServiceType => ResolveAll(scope, resolvedServiceType)));
   }

   static IEnumerable<object> ResolveAll(IComponentContext componentContext, Type serviceType) =>
      (IEnumerable<object>)componentContext.Resolve(typeof(IEnumerable<>).MakeGenericType(serviceType));

   protected override DependencyInjectionContainer BuildInternal()
   {
      // Auto-register intrinsic container types via closures that will be filled after build
      AutofacContainer builtContainer = null!;
      // ReSharper disable AccessToModifiedClosure
      _containerBuilder.Register(_ => (IDependencyInjectionContainer)builtContainer).As<IDependencyInjectionContainer>().SingleInstance().ExternallyOwned();
      _containerBuilder.Register(_ => (IRootResolver)builtContainer).As<IRootResolver>().SingleInstance().ExternallyOwned();
      _containerBuilder.Register(_ => (IScopeFactory)builtContainer).As<IScopeFactory>().SingleInstance().ExternallyOwned();
      _containerBuilder.Register(_ => builtContainer).SingleInstance().ExternallyOwned();
      // ReSharper restore AccessToModifiedClosure
      var container = _containerBuilder.Build();
      builtContainer = new AutofacContainer(container, RegisteredComponents());
      return builtContainer;
   }
   global::Autofac.ContainerBuilder IAutofacBuilderInternals.ContainerBuilder => _containerBuilder;
}
