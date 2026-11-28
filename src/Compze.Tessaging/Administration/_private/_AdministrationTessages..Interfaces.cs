using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Administration._private;

///<summary>A tuery or tommand of the administration API, as a typermedia tessage: every <see cref="IAdministrationTuery{TResult}"/><br/>
/// and <see cref="IAdministrationTommand"/> is one. The application's navigator refuses one, should a cast get one to it.</summary>
interface IAdministrationTessage : ITypermediaTessage
{
   //todo: Pin the administration API's wire contract when increment 3 carries these tessages over the administration bus
   //   (Magnus, 2026-11-28): a specification that round-trips every class implementing this interface through the bus's
   //   serializer, and fails when one's serialized form changes, since a Retry taken from one version of an endpoint must
   //   deserialize in the next. See "Increments" in dev_docs/WIP/tessaging-administration-bus.md.
}
