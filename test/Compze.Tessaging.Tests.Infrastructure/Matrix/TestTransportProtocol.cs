namespace Compze.Tessaging.Tests.Infrastructure.Matrix;

///<summary>The version of the transport protocol that the Compze under test speaks, as the specifications that play a peer by<br/>
/// hand, with nothing of the transport's own code, write it: in the preface either side of a connection says first, and in<br/>
/// a named pipe's name.</summary>
public static class TestTransportProtocol
{
   ///<summary>The version that the Compze under test speaks.</summary>
   public const byte Version = 7;

   ///<summary>A pipe name of its own, as an endpoint of <see cref="Version"/> names its pipes: <c>Compze.v&lt;version&gt;.</c>, and<br/>
   /// what makes the name unique.</summary>
   public static string CreateUniquePipeName() => $"Compze.v{Version}.{Guid.NewGuid():N}";
}
