using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging.IntegrationSpecifications.EndpointLifecycle.BestEffortEndpointInstances;

///<summary>Two best-effort instances share <see cref="SharedEndpointIdentity"/> and return their identities<br/>
/// for <see cref="RespondingInstanceTuery"/>. Only the newer instance handles <see cref="NewerInstanceOnlyTuery"/>.</summary>
public static class EndpointInstances
{
   public const string OlderInstance = "the older instance";
   public const string NewerInstance = "the newer instance";

   ///<summary>What <paramref name="endpoint"/>'s <see cref="IEndpoint.Stopped"/> faulted with, inner exceptions included: none unless it<br/>
   /// faulted.</summary>
   public static IReadOnlyList<string> GetStopFailureMessages(IEndpoint endpoint) =>
      [..endpoint.Stopped.Exception?.Flatten().InnerExceptions.Select(it => it.Message) ?? []];

   public sealed class SharedEndpointIdentity : IEndpointIdentity
   {
      public static string Name => "EndpointStartedAgainWhileItRuns";
      public static EndpointId Id { get; } = new(Guid.Parse("c3a85f17-2e94-4b6d-9f08-7d1e4a26b5c9"));
   }

   public sealed class OlderInstanceDeclaration : BestEffortEndpointDeclaration<SharedEndpointIdentity>
   {
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery((RespondingInstanceTuery _) => new InstanceResponse(answeredBy: OlderInstance));
   }

   public sealed class NewerInstanceDeclaration : BestEffortEndpointDeclaration<SharedEndpointIdentity>
   {
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery((RespondingInstanceTuery _) => new InstanceResponse(answeredBy: NewerInstance))
         .ForTuery((NewerInstanceOnlyTuery _) => new InstanceResponse(answeredBy: NewerInstance));
   }

   ///<summary>A peer that sends tueries to the instances.</summary>
   public sealed class PeerDeclaration : BestEffortEndpointDeclaration<PeerDeclaration>, IEndpointIdentity
   {
      public static string Name => "PeerOfTheEndpointStartedAgain";
      public static EndpointId Id { get; } = new(Guid.Parse("5b17e9d2-a04c-4f63-8d85-e2c96f3a17b0"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();
   }

   public class RespondingInstanceTuery : Remotable.NonTransactional.Tueries.Tuery<InstanceResponse>;

   public class NewerInstanceOnlyTuery : Remotable.NonTransactional.Tueries.Tuery<InstanceResponse>;

   public class InstanceResponse(string answeredBy)
   {
      public string AnsweredBy { get; private set; } = answeredBy;
   }
}
