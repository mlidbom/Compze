using Compze.DbPool.ServiceClient._internal;
using Compze.DbPool.ServiceClient._internal.Protocol;

namespace Compze.DbPool.ServiceClient._private;

///<summary>A <see cref="DbPoolServiceRequest"/> that the service answers with a <typeparamref name="TAnswer"/>: what the client's<br/>
/// <see cref="DbPoolServiceClient.Exchange{TAnswer}"/> reads the answer as.</summary>
abstract class RequestAnsweredWith<TAnswer> : DbPoolServiceRequest where TAnswer : AnswerOfTheDbPoolService
{
   protected RequestAnsweredWith(SqlEngine engine, Guid poolId) : base(engine, poolId) {}
}
