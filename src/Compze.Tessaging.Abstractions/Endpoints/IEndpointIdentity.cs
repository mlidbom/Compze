namespace Compze.Tessaging.Endpoints;

///<summary>An endpoint's identity as a type: the compiler-enforced static <see cref="Name"/> and <see cref="Id"/> an<br/>
/// endpoint declaration, Compze.Tessaging's <c>EndpointDeclaration&lt;TIdentity&gt;</c>, builds under, always addressable<br/>
/// without an instance — <c>SomeEndpointDeclaration.Id</c> — which is what cross-declaration references (<c>RequiredPeers</c>)<br/>
/// speak. Usually implemented by the concrete declaration itself, beside its declaration base; a standalone identity type works<br/>
/// too, for identities that live apart from their declarations, such as in a tapi that the processes of an application<br/>
/// share: the assembly of the tessages they converse through, which needs only this package.</summary>
public interface IEndpointIdentity
{
   ///<summary>The endpoint's human-readable name.</summary>
   static abstract string Name { get; }

   ///<summary>The endpoint's durable identity: addresses are per-instance and change across restarts; the <see cref="EndpointId"/> never does.</summary>
   static abstract EndpointId Id { get; }
}
