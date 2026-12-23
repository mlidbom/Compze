using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Engine.HandlerRegistration._private;

namespace Compze.Tessaging.Typermedia._private;

///<summary>Binds the token parameter of a synchronous handler to the token of the remote call it serves, which its scope's<br/>
/// <see cref="IRemoteTypermediaCall"/> gives: a synchronous handler is run with no token of its own.</summary>
static class RemoteCallTokenBinding
{
   internal static BoundHandler<Action<TTommand, IScopeResolver>> BindRemoteCallToken<TTommand>(this BoundHandler<Action<TTommand, IScopeResolver, CancellationToken>> handler) =>
      new((tommand, scope) => handler.Handler(tommand, scope, GetRemoteCallToken(scope)), handler.Dependencies);

   internal static BoundHandler<Func<TTommand, IScopeResolver, TResult>> BindRemoteCallToken<TTommand, TResult>(this BoundHandler<Func<TTommand, IScopeResolver, CancellationToken, TResult>> handler) =>
      new((tommand, scope) => handler.Handler(tommand, scope, GetRemoteCallToken(scope)), handler.Dependencies);

   static CancellationToken GetRemoteCallToken(IScopeResolver scope) => scope.Resolve<IRemoteTypermediaCall>().CancellationToken;
}
