// ReSharper disable All

using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers.DependencyInjection;
using Compze.Tessaging.Documentation.DeclaringEndpoints;
using Compze.UnitOfWork;

#pragma warning disable // Documentation example code: deliberately illustrative, not production code.

namespace Compze.Tessaging.Documentation.DeliveryGuarantees;

#region declaring_a_retry_policy
class BillingEndpoint : ExactlyOnceEndpointDeclaration<BillingEndpoint>, IEndpointIdentity
{
   public static string Name => "Billing";
   public static EndpointId Id { get; } = new(Guid.Parse("4D7A2E91-B6C3-4F58-8A10-E39C5B72D6F4"));

   //A tessage whose handling keeps failing is retried for 30 minutes, instead of the default 5, before it is marked failed.
   protected override RetryPolicy? RetryPolicy => RetryPolicy.GiveUpAfter(TimeSpan.FromMinutes(30));

   protected override void RegisterComponents(IComponentRegistrar registrar) => registrar
      .RequireMappedTypesFromAssemblyContaining<RegisterAccountTommand>();
}
#endregion

#region requiring_an_endpoint
class ShopEndpoint : ExactlyOnceEndpointDeclaration<ShopEndpoint>, IEndpointIdentity
{
   public static string Name => "Shop";
   public static EndpointId Id { get; } = new(Guid.Parse("b6d0f3c8-27a5-4e94-8c1f-5a93e07d2b46"));

   protected override IReadOnlyList<EndpointId> RequiredPeers => [BillingEndpoint.Id];

   protected override void RegisterComponents(IComponentRegistrar registrar) => registrar
      .RequireMappedTypesFromAssemblyContaining<RegisterAccountTommand>();
}
#endregion

interface IInvoiceList
{
   Task RefreshFromBillingAsync(CancellationToken stopping);
}

class InvoiceListEndpoint : BestEffortEndpointDeclaration<InvoiceListEndpoint>, IEndpointIdentity
{
   public static string Name => "Invoice list";
   public static EndpointId Id { get; } = new(Guid.Parse("f7ec4770-4779-4efe-a82f-86cc4869ca29"));

   #region reading_a_baseline
   protected override void Declare(BestEffortEndpointBuilder endpoint)
   {
      endpoint.BestEffortSubscriptionNotifications.OnDeliveryStartedOrResumedFrom(
         BillingEndpoint.Id,
         (scope, stopping) => scope.Resolve<IInvoiceList>().RefreshFromBillingAsync(stopping));
   }
   #endregion
}

#region deferring_a_tommand_handler
public class SendWelcomeEmailTommand(Guid accountId, string email) : Remotable.ExactlyOnce.Tommand
{
   public Guid AccountId { get; private set; } = accountId;
   public string Email { get; private set; } = email;
}

class OnboardingEndpoint : ExactlyOnceEndpointDeclaration<OnboardingEndpoint>, IEndpointIdentity
{
   public static string Name => "Onboarding";
   public static EndpointId Id { get; } = new(Guid.Parse("8C2E5F17-4A93-4B6D-9E01-D7B36A58C4F2"));

   protected override void RegisterComponents(IComponentRegistrar registrar) => registrar
      .RequireMappedTypesFromAssemblyContaining<RegisterAccountTommand>()
      .Register(Singleton.For<IEmailSender>().CreatedBy(() => new ConsoleEmailSender()));

   //Runs within the unit of work of whoever sends RegisterAccountTommand: the registration and its next step commit together.
   protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
      .ForTommand((RegisterAccountTommand tommand, IUnitOfWorkTommandSender tommandSender) =>
                     tommandSender.SendAsync(new SendWelcomeEmailTommand(tommand.AccountId, tommand.Email)));

   //Never runs within its sender's unit of work: once the registration has committed, the endpoint's inbox runs it in a
   //unit of work of its own, and retries it while it fails. One account's welcome email needn't wait for another's,
   //so it is unordered: one that keeps failing blocks no other.
   protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => handle
      .ForTommand((SendWelcomeEmailTommand tommand, IUnitOfWorkResolver unitOfWork) =>
                     unitOfWork.Resolve<IEmailSender>().SendWelcomeEmailAsync(tommand.Email),
                  HandlingOrder.Unordered);
}
#endregion
