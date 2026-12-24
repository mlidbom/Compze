using System.ComponentModel;
using System.Text.Json.Serialization;
using Compze.Internals.Contracts;
using Compze.Tessaging.Endpoints._private;

namespace Compze.Tessaging.Endpoints;

///<summary>Durably identifies an endpoint across processes and restarts, unlike its name, such as <see cref="IEndpointIdentity.Name"/>, which is for humans and may change.<br/>
/// Used for routing and as the endpoint's identity in persisted data, so production endpoints must pass a fixed Guid rather than use <see cref="New"/>.<br/>
/// Two are equal when their <see cref="Value"/>s are.</summary>
///<remarks>System.Text.Json writes it as its <see cref="Guid"/>'s string, as a value and as the key of a dictionary.</remarks>
[JsonConverter(typeof(EndpointIdJsonConverter))]
[TypeConverter(typeof(EndpointIdTypeConverter))]
public sealed class EndpointId : IEquatable<EndpointId>
{
   ///<summary>The id of <paramref name="value"/>, which must not be <see cref="Guid.Empty"/>.</summary>
   public EndpointId(Guid value) => Value = Argument.Assert(value != Guid.Empty).__(value);

   ///<summary>A new <see cref="EndpointId"/>, of a new random <see cref="Guid"/>: for an endpoint that lives only as long as its process, such as in a test.</summary>
   public static EndpointId New() => new(Guid.NewGuid());

   public Guid Value { get; }

   public bool Equals(EndpointId? other) => other is not null && other.Value == Value;
   public override bool Equals(object? obj) => obj is EndpointId other && Equals(other);
   public override int GetHashCode() => Value.GetHashCode();

   ///<summary>The string of the <see cref="Value"/>.</summary>
   public override string ToString() => Value.ToString();

   public static bool operator ==(EndpointId? left, EndpointId? right) => Equals(left, right);
   public static bool operator !=(EndpointId? left, EndpointId? right) => !Equals(left, right);
}
