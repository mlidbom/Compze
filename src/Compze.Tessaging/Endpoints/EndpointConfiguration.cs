namespace Compze.Tessaging.Endpoints;

///<summary>An endpoint's identity and naming, fixed at registration: the human-readable <see cref="Name"/> and the durable <see cref="Id"/>.</summary>
public class EndpointConfiguration(string name, EndpointId id)
{
   internal string Name { get; } = name;
   public EndpointId Id { get; } = id;
}
