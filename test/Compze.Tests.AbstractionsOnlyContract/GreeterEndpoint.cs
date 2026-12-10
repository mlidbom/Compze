using Compze.Tessaging.Endpoints;

namespace Compze.Tests.AbstractionsOnlyContract;

///<summary>The identity of the endpoint that serves <see cref="GreeterApi"/> and publishes <see cref="IGreeterTevent.Greeted"/>: a type of its<br/>
/// own, beside the tessages, so that the endpoints that converse with it can name it without its declaration.</summary>
public sealed class GreeterEndpoint : IEndpointIdentity
{
   public static string Name => "Greeter";
   public static EndpointId Id { get; } = new(Guid.Parse("6b0e2d47-93a1-4c58-b7f2-0e5d81c4a936"));
}
