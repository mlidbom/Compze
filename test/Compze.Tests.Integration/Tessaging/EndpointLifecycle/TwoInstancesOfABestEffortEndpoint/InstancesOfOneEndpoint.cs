using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia;

namespace Compze.Tests.Integration.Tessaging.EndpointLifecycle.TwoInstancesOfABestEffortEndpoint;

///<summary>Two instances of one best-effort endpoint, the older and the newer, as when the endpoint is started again in a new<br/>
/// process while it still runs in the old one: two declarations of one <see cref="IdentityOfBothInstances"/>. Each answers<br/>
/// <see cref="WhichInstanceAnswersTuery"/> with which of the two it is, and the newer one, as a new version of the endpoint<br/>
/// would, also answers <see cref="TueryOnlyTheNewerInstanceAnswers"/>. A <see cref="PeerDeclaration"/> asks them.</summary>
public static class InstancesOfOneEndpoint
{
   public const string TheOlderInstance = "the older instance";
   public const string TheNewerInstance = "the newer instance";

   ///<summary>What <paramref name="endpoint"/>'s <see cref="IEndpoint.Stopped"/> faulted with, inner exceptions included: none unless it<br/>
   /// faulted.</summary>
   public static IReadOnlyList<string> MessagesOfWhatStopped(IEndpoint endpoint) =>
      [..endpoint.Stopped.Exception?.Flatten().InnerExceptions.Select(it => it.Message) ?? []];

   public sealed class IdentityOfBothInstances : IEndpointIdentity
   {
      public static string Name => "EndpointStartedAgainWhileItRuns";
      public static EndpointId Id { get; } = new(Guid.Parse("c3a85f17-2e94-4b6d-9f08-7d1e4a26b5c9"));
   }

   public sealed class OlderInstanceDeclaration : BestEffortEndpointDeclaration<IdentityOfBothInstances>
   {
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery((WhichInstanceAnswersTuery _) => new Answer(answeredBy: TheOlderInstance));
   }

   public sealed class NewerInstanceDeclaration : BestEffortEndpointDeclaration<IdentityOfBothInstances>
   {
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery((WhichInstanceAnswersTuery _) => new Answer(answeredBy: TheNewerInstance))
         .ForTuery((TueryOnlyTheNewerInstanceAnswers _) => new Answer(answeredBy: TheNewerInstance));
   }

   ///<summary>Another endpoint, which asks the instances.</summary>
   public sealed class PeerDeclaration : BestEffortEndpointDeclaration<PeerDeclaration>, IEndpointIdentity
   {
      public static string Name => "PeerOfTheEndpointStartedAgain";
      public static EndpointId Id { get; } = new(Guid.Parse("5b17e9d2-a04c-4f63-8d85-e2c96f3a17b0"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();
   }

   public class WhichInstanceAnswersTuery : Remotable.NonTransactional.Tueries.Tuery<Answer>;

   public class TueryOnlyTheNewerInstanceAnswers : Remotable.NonTransactional.Tueries.Tuery<Answer>;

   public class Answer(string answeredBy)
   {
      public string AnsweredBy { get; private set; } = answeredBy;
   }
}
