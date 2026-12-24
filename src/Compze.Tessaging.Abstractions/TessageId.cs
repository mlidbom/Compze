using System.ComponentModel;
using System.Text.Json.Serialization;
using Compze.Internals.Contracts;
using Compze.Tessaging._private;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging;

///<summary>Identifies exactly one <see cref="ITessageWithIdentity"/>, generated when the tessage is created and never<br/>
/// modified afterwards. This is the identity the infrastructure deduplicates on, so it is what makes delivery guarantees<br/>
/// such as at-most-once and exactly-once expressible at all. Two are equal when their <see cref="Value"/>s are.</summary>
///<remarks><see cref="New"/> makes a version 7 <see cref="Guid"/>, time-ordered rather than random, so that<br/>
/// tessages inserted into the inbox and outbox arrive in roughly ascending key order instead of scattering across the<br/>
/// index.</remarks>
///<remarks>System.Text.Json writes it as its <see cref="Guid"/>'s string, as a value and as the key of a dictionary.</remarks>
[JsonConverter(typeof(TessageIdJsonConverter))]
[TypeConverter(typeof(TessageIdTypeConverter))]
public sealed class TessageId : IEquatable<TessageId>
{
   ///<summary>The id of <paramref name="value"/>, which must not be <see cref="Guid.Empty"/>.</summary>
   public TessageId(Guid value) => Value = Argument.Assert(value != Guid.Empty).__(value);

   ///<summary>A new <see cref="TessageId"/>, of a new version 7 <see cref="Guid"/>.</summary>
   public static TessageId New() => new(Guid.CreateVersion7());

   public Guid Value { get; }

   public bool Equals(TessageId? other) => other is not null && other.Value == Value;
   public override bool Equals(object? obj) => obj is TessageId other && Equals(other);
   public override int GetHashCode() => Value.GetHashCode();

   ///<summary>The string of the <see cref="Value"/>.</summary>
   public override string ToString() => Value.ToString();

   public static bool operator ==(TessageId? left, TessageId? right) => Equals(left, right);
   public static bool operator !=(TessageId? left, TessageId? right) => !Equals(left, right);
}
