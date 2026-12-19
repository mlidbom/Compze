namespace Compze.Internals.Sql.Common._private.SystemBX.TransactionsBX;

///<summary>Thrown by <see cref="TransactionBX.NoTransactionEscalationScope"/> when an operation escalates the ambient<br/>
/// transaction to a distributed (MSDTC) transaction.</summary>
///<remarks>Escalation happens when a second durable resource enlists in a transaction that began with one. In this codebase<br/>
/// every transaction uses exactly one connection (see <c>DbConnectionPool</c>), so an escalation is almost always an accident -<br/>
/// a bug to fix at the operation named in the message, not a runtime condition to handle.</remarks>
class TransactionEscalatedToDistributedException(string scopeDescription)
   : InvalidOperationException($"{scopeDescription} escalated the ambient transaction to a distributed transaction. This almost "
                            + "always means a second durable resource enlisted in a transaction that must use exactly one connection.");
