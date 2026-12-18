using Compze.DependencyInjection.Abstractions;

namespace Compze.DependencyInjection;

public class InstantiationSpec
{
   public object? SingletonInstance { get; }
   public object RunFactoryMethod(IServiceResolver kern) => FactoryMethod(kern);
   Func<IServiceResolver, object> FactoryMethod { get; }
   internal Type FactoryMethodReturnType { get; }
   internal bool FactoryDeclaresAsyncOnlyComponent { get; }

   internal static InstantiationSpec FromInstance(object instance) => new(instance);

   internal static InstantiationSpec FromFactoryMethod(Func<IServiceResolver, object> factoryMethod, Type factoryMethodReturnType) => new(factoryMethod, factoryMethodReturnType);

   InstantiationSpec(Func<IServiceResolver, object> factoryMethod, Type factoryMethodReturnType)
   {
      FactoryMethodReturnType = factoryMethodReturnType;
      FactoryDeclaresAsyncOnlyComponent = typeof(IAsyncDisposable).IsAssignableFrom(factoryMethodReturnType) &&
                                          !typeof(IDisposable).IsAssignableFrom(factoryMethodReturnType);

      FactoryMethod = factoryMethod;
   }

   InstantiationSpec(object singletonInstance)
   {
      SingletonInstance = singletonInstance;
      FactoryMethod = _ => singletonInstance;
      FactoryMethodReturnType = singletonInstance.GetType();
   }
}
