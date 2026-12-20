using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Validation._internal;

namespace Compze.Tessaging.Administration._private;

///<summary>Executes administration tueries and tommands locally against <see cref="EndpointUnderAdministration"/>.<br/>
/// The navigator rejects calls inside a transaction.</summary>
class LocalAdministrationNavigator(EndpointUnderAdministration endpoint) : IAdministrationNavigator
{
   internal static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(Singleton.For<LocalAdministrationNavigator>()
                                  .CreatedBy((EndpointUnderAdministration endpoint) => new LocalAdministrationNavigator(endpoint)));

   readonly EndpointUnderAdministration _endpoint = endpoint;

   public async Task<TResult> GetAsync<TResult>(IAdministrationTuery<TResult> tuery, CancellationToken cancellationToken = default) where TResult : class
   {
      var tessage = (ITuery<TResult>)tuery;
      TessageValidator.AssertValidToSendRemote(tessage);
      return TessageValidator.RequireResult(tessage, await tuery.ExecuteAsync(_endpoint, cancellationToken).caf());
   }

   public async Task PostAsync(IAdministrationTommand tommand, CancellationToken cancellationToken = default)
   {
      TessageValidator.AssertValidToSendRemote((IAdministrationTessage)tommand);
      await tommand.ExecuteAsync(_endpoint, cancellationToken).caf();
   }
}
