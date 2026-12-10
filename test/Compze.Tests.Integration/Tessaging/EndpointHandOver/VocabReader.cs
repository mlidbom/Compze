using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;

namespace Compze.Tests.Integration.Tessaging.EndpointHandOver;

///<summary>A best-effort endpoint that serves nothing of its own: a specification asks a <see cref="VocabKeeper"/> it discovers, from it, for the<br/>
/// meaning of its vocab (<see cref="TheMeaningOfTheVocab"/>), as a peer of the <see cref="VocabKeeper"/> would.</summary>
sealed class VocabReader : BestEffortEndpointDeclaration<VocabReader>, IEndpointIdentity
{
   public static string Name => nameof(VocabReader);
   public static EndpointId Id { get; } = new(Guid.Parse("2D8E5A71-4C3B-4F96-A0E2-9B17C6D4F358"));

   protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();
}
