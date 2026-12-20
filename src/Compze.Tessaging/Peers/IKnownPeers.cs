using Compze.Tessaging.Peers._internal;

namespace Compze.Tessaging.Peers;

///<summary>The endpoint's known peers, read-only: every peer whose advertisement the endpoint has, connected<br/>
/// or not (see <c>src/Compze.Tessaging/dev_docs/peers.md</c>). The wait predicate for "has this endpoint discovered that peer yet",<br/>
/// and the read side any future peer-administration surface will build on<br/>
/// (see <c>src/Compze.Tessaging/dev_docs/WIP/peer-administration.md</c>). Every transport-speaking endpoint registers one,<br/>
/// alongside its <see cref="IPeerRegistry"/>.</summary>
public interface IKnownPeers
{
   ///<summary>The endpoint's known peers — each peer's identity and its last-known advertisement.</summary>
   IReadOnlyList<KnownPeer> Peers { get; }
}
