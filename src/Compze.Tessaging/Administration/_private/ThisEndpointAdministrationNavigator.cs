using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Validation._internal;

namespace Compze.Tessaging.Administration._private;

///<summary>Navigates the endpoint's own administration API in its own process (<see cref="ITessagingAdministration.ThisEndpoint"/>):<br/>
/// each tuery and tommand of the API is answered or executed against <see cref="EndpointUnderAdministration"/>, with no<br/>
/// transport and no serialization. As every navigator of remote APIs does, it refuses navigating within a transaction.</summary>
class ThisEndpointAdministrationNavigator(EndpointUnderAdministration endpoint) : IAdministrationNavigator
{
   internal static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(Singleton.For<ThisEndpointAdministrationNavigator>()
                                  .CreatedBy((EndpointUnderAdministration endpoint) => new ThisEndpointAdministrationNavigator(endpoint)));

   readonly EndpointUnderAdministration _endpoint = endpoint;

   public async Task<TResult> GetAsync<TResult>(IAdministrationTuery<TResult> tuery, CancellationToken cancellationToken = default) where TResult : class
   {
      var tessage = (ITuery<TResult>)tuery;
      TessageValidator.AssertValidToSendRemote(tessage);
      return TessageValidator.RequireResult(tessage, await tuery.AnswerAsync(_endpoint, cancellationToken).caf());
   }

   public async Task PostAsync(IAdministrationTommand tommand, CancellationToken cancellationToken = default)
   {
      TessageValidator.AssertValidToSendRemote((IAdministrationTessage)tommand);
      await tommand.ExecuteAsync(_endpoint, cancellationToken).caf();
   }
}
