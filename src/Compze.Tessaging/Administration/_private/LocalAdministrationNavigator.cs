using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia._private;
using Compze.Tessaging.Validation._internal;

namespace Compze.Tessaging.Administration._private;

///<summary>Executes administration tueries and tommands locally against <see cref="EndpointUnderAdministration"/>.<br/>
/// The navigator rejects calls inside a transaction, and tueries and tommands addressed to another endpoint.</summary>
class LocalAdministrationNavigator(EndpointUnderAdministration endpoint) : IAdministrationNavigator
{
   internal static void RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(Singleton.For<LocalAdministrationNavigator>()
                                  .CreatedBy((EndpointUnderAdministration endpoint) => new LocalAdministrationNavigator(endpoint)));

   readonly EndpointUnderAdministration _endpoint = endpoint;

   public async Task<TResult> GetAsync<TResult>(IAdministrationTuery<TResult> tuery, CancellationToken cancellationToken = default) where TResult : class
   {
      var tessage = (ITuery<TResult>)tuery;
      AssertNavigable(tessage);
      return TessageValidator.RequireResult(tessage, await tuery.ExecuteAsync(_endpoint, cancellationToken).caf());
   }

   public async Task PostAsync(IAdministrationTommand tommand, CancellationToken cancellationToken = default)
   {
      AssertNavigable((IAdministrationTessage)tommand);
      await tommand.ExecuteAsync(_endpoint, cancellationToken).caf();
   }

   void AssertNavigable(ITypermediaTessage tessage)
   {
      TessageValidator.AssertValidToSendRemote(tessage);
      tessage.AssertExecutableBy(_endpoint.Id);
   }
}
