using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Specifications.Administration;

///<summary>A consumer tommand whose identity getter depends on state that does not survive serialization.</summary>
public sealed class TommandWhoseDeserializedIdentityCannotBeRead : Remotable.ExactlyOnce.Tommand, ITessageWithIdentity
{
   internal const string FailureMessage = "The tommand's identity is unavailable after deserialization.";
   bool _identityIsAvailable;
   public static TommandWhoseDeserializedIdentityCannotBeRead Create() => new() { _identityIsAvailable = true };

   TessageId ITessageWithIdentity.Id => _identityIsAvailable ? Id : throw new InvalidOperationException(FailureMessage);
}
