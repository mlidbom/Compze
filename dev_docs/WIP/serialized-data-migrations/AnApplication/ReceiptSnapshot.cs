using Compze.Serialization;

[assembly: SerializedDataVersion(1)]

namespace AnApplication;

///<summary>A consumer's stored type after a renaming of three of its members, declared in version 1 of its assembly's serialized<br/>
/// data. What was stored before, at version 0, has them as <c>Offer</c>, <c>Kept</c> and <c>WhyRefused</c>.</summary>
public sealed record ReceiptSnapshot(
   [property: RenamedFrom("Offer", inVersion: 1)]      Guid    MessageId,
   [property: RenamedFrom("Kept", inVersion: 1)]       bool    Accepted,
   [property: RenamedFrom("WhyRefused", inVersion: 1)] string? RefusalReason);
