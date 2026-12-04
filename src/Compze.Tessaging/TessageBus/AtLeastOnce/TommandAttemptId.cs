namespace Compze.Tessaging.TessageBus.AtLeastOnce;

///<summary>The durable identity of a particular try. All tries of a tommand share its original <see cref="TommandId"/>.</summary>
public sealed class TommandAttemptId : IEquatable<TommandAttemptId>
{
   internal TommandAttemptId(TessageId tommandId, int number) => (TommandId, Number) = (tommandId, number);
   public TessageId TommandId { get; }
   public int Number { get; }

   public bool Equals(TommandAttemptId? other) => other != null && Number == other.Number && TommandId == other.TommandId;
   public override bool Equals(object? obj) => obj is TommandAttemptId other && Equals(other);
   public override int GetHashCode() => HashCode.Combine(TommandId, Number);
   public override string ToString() => $"{TommandId}, try {Number}";
   public static bool operator ==(TommandAttemptId? left, TommandAttemptId? right) => Equals(left, right);
   public static bool operator !=(TommandAttemptId? left, TommandAttemptId? right) => !Equals(left, right);
}
