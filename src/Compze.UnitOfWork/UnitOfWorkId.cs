using System.Transactions;
using Compze.SystemBX;

namespace Compze.UnitOfWork;

///<summary>The identity of one unit of work — one <see cref="Compze.DependencyInjection.Abstractions.IScope"/> paired with one ambient transaction. Value-equal exactly<br/>
/// when it identifies the same unit of work, so it can key logs, caches, and idempotence checks on "which unit of work did this".</summary>
///<remarks>Backed by the transaction's <see cref="TransactionInformation.LocalIdentifier"/>: the ambient transaction IS the<br/>
/// ambient unit-of-work tracker (see <c>src/Compze.UnitOfWork/dev_docs/unit-of-work.md</c>), so the transaction's<br/>
/// identity is the unit of work's identity.</remarks>
public sealed class UnitOfWorkId : IEquatable<UnitOfWorkId>
{
   internal string TransactionIdentifier { get; }

   internal UnitOfWorkId(Transaction transaction) => TransactionIdentifier = transaction.TransactionInformation.LocalIdentifier;

   ///<summary>The unit of work of the ambient transaction, the one the calling code runs in; null when there is no ambient transaction.</summary>
   internal static UnitOfWorkId? OfTheAmbientTransaction() => Transaction.Current is {} ambientTransaction ? new UnitOfWorkId(ambientTransaction) : null;

   ///<summary>True when <paramref name="other"/> identifies the same unit of work.</summary>
   public bool Equals(UnitOfWorkId? other) => other is not null && TransactionIdentifier == other.TransactionIdentifier;
   ///<summary>True when <paramref name="obj"/> is a <see cref="UnitOfWorkId"/> that identifies the same unit of work.</summary>
   public override bool Equals(object? obj) => obj is UnitOfWorkId other && Equals(other);
   ///<inheritdoc/>
   public override int GetHashCode() => TransactionIdentifier.GetHashCodeOrdinal();
   ///<summary>The transaction's <see cref="TransactionInformation.LocalIdentifier"/>.</summary>
   public override string ToString() => TransactionIdentifier;

   ///<summary>True when both identify the same unit of work, or both are null.</summary>
   public static bool operator ==(UnitOfWorkId? left, UnitOfWorkId? right) => Equals(left, right);
   ///<summary>True unless both identify the same unit of work, or both are null.</summary>
   public static bool operator !=(UnitOfWorkId? left, UnitOfWorkId? right) => !Equals(left, right);
}
