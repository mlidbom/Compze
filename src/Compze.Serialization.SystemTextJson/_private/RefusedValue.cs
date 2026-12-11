using System.Text.Json;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>The failure of Compze's serializer to write or read a value it refuses, such as a union with no active case, or a value of a type<br/>
/// that nothing reading stored data could build: its message names the path of the member that holds the value, from the root of the<br/>
/// document written or read.</summary>
///<remarks>System.Text.Json fills in <see cref="JsonException.Path"/> while unwinding the containing document. A value that a converter<br/>
/// writes or reads in a separate serialization of its own, such as a union case's payload or the items of a collection, has a path of its own,<br/>
/// starting at that value: the converter catches the failure, and throws it again <see cref="Within"/> the value it writes or reads.</remarks>
sealed class RefusedValue(string reason, Exception? cause = null, string pathWithinValue = "") : JsonException(reason, cause)
{
   readonly string _reason = reason;
   readonly string _pathWithinValue = pathWithinValue;
   public override string Message => $"{_reason} Path '{Path}{_pathWithinValue}'.";

   ///<summary>This failure, of a value within the value at <paramref name="member"/>, such as <c>.$value</c> or <c>[2]</c>, of the value its<br/>
   /// converter writes or reads: to be thrown again from that converter, so that System.Text.Json fills in the path to that value.</summary>
   internal RefusedValue Within(string member) =>
      new(_reason, this, member + Path?.TrimStart('$') + _pathWithinValue);
}
