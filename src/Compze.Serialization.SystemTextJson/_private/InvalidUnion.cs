using System.Text.Json;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>System.Text.Json fills in <see cref="JsonException.Path"/> while unwinding the containing document.
/// A separate serialization of a case's payload has its own path starting at the payload.</summary>
sealed class InvalidUnion(string reason, Exception? cause = null, string pathWithinValue = "") : JsonException(reason, cause)
{
   readonly string _reason = reason;
   readonly string _pathWithinValue = pathWithinValue;
   public override string Message => $"{_reason} Path '{Path}{_pathWithinValue}'.";

   internal InvalidUnion Within(string member) =>
      new(_reason, this, member + Path?.TrimStart('$') + _pathWithinValue);
}
