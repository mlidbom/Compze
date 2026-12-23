using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Engine.HandlerRegistration._private;

///<summary>Binds a handler that takes its dependencies as parameters to what it runs in, a <typeparamref name="TContext"/>, which<br/>
/// supplies them. It decides what each parameter receives, and which of them the container must supply. Every registrar's forms<br/>
/// bind through it but those of at-least-once tommands, which bind in two steps.</summary>
///<remarks>A parameter of the type <typeparamref name="TContext"/> receives what the handler runs in, so a handler that runs in a<br/>
/// unit of work can take the <see cref="IUnitOfWorkResolver"/> beside its components. The container can't supply that one: it<br/>
/// doesn't know which transaction its scope is paired with.</remarks>
///<typeparam name="TContext">What the handler runs in: an <see cref="IUnitOfWorkResolver"/>, or an <see cref="IScopeResolver"/> for a<br/>
/// handler that runs outside any unit of work.</typeparam>
static partial class HandlerBinder<TContext> where TContext : class, IScopeResolver
{
   static TDependency Get<TDependency>(TContext context) where TDependency : class =>
      typeof(TDependency) == typeof(TContext)
         ? (TDependency)(object)context
         : context.Resolve<TDependency>();

   static IReadOnlyList<Type> SuppliedByContainer(params ReadOnlySpan<Type> parameterTypes)
   {
      var suppliedByContainer = new List<Type>(parameterTypes.Length);
      foreach(var parameterType in parameterTypes)
         if(parameterType != typeof(TContext))
            suppliedByContainer.Add(parameterType);
      return suppliedByContainer;
   }
}
