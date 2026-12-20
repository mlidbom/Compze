namespace Compze.Tessaging.TessageBus.AtLeastOnce;

///<summary>The durable identity of one attempt to handle a tommand. All attempts to handle a tommand share its original<br/>
/// <see cref="TommandId"/>.</summary>
public sealed class TommandHandlingAttemptId : IEquatable<TommandHandlingAttemptId>
{
   internal TommandHandlingAttemptId(TessageId tommandId, int number) => (TommandId, Number) = (tommandId, number);
   public TessageId TommandId { get; }
   public int Number { get; }

   public bool Equals(TommandHandlingAttemptId? other) => other != null && Number == other.Number && TommandId == other.TommandId;
   public override bool Equals(object? obj) => obj is TommandHandlingAttemptId other && Equals(other);
   public override int GetHashCode() => HashCode.Combine(TommandId, Number);
   public override string ToString() => $"{TommandId}, attempt {Number}";
   public static bool operator ==(TommandHandlingAttemptId? left, TommandHandlingAttemptId? right) => Equals(left, right);
   public static bool operator !=(TommandHandlingAttemptId? left, TommandHandlingAttemptId? right) => !Equals(left, right);
}
