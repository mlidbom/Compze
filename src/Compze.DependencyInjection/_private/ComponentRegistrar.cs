using Compze.DependencyInjection.Abstractions;

namespace Compze.DependencyInjection._private;

/// <summary>The <see cref="IContainerBuilder.Registrar"/> of a <see cref="ContainerBuilder"/>: what registers components in that builder.</summary>
sealed class ComponentRegistrar : IComponentRegistrar
{
   readonly ContainerBuilder _builder;

   internal ComponentRegistrar(ContainerBuilder builder) => _builder = builder;

   public IComponentRegistrar Register(params ComponentRegistration[] registrations)
   {
      _builder.Register(registrations);
      return this;
   }

   public bool IsClone => _builder.IsClone;

   public bool IsRegistered<TComponent>() where TComponent : class => _builder.IsRegistered(typeof(TComponent));
}
