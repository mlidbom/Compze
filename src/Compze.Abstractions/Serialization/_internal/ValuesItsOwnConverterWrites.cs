namespace Compze.Abstractions.Serialization._internal;

///<summary>What Compze's serializers refuse of a value that a converter of its own writes, such as a value object written as a single number<br/>
/// or text: to write it behind a member declared as an interface or an abstract class.</summary>
///<remarks>Behind such a member a value needs its <c>$type</c> to be read back as its own type, and a single value has no room for one.<br/>
/// Written without it, it would be stored, and fail only when read.</remarks>
static class ValuesItsOwnConverterWrites
{
   ///<summary>Why a <paramref name="valueType"/>, which a converter of its own writes, can't be written behind <paramref name="declaredType"/>.</summary>
   internal static string WhyOneCantBeWrittenAs(Type valueType, Type declaredType) =>
      $"A {valueType.FullName} can't be written where a {declaredType.FullName} is declared: a converter of its own writes it as a single value, "
    + $"which has no room for the $type it needs there, to be read back as a {valueType.Name}. Declare the member as a {valueType.Name}, or "
    + $"have {valueType.Name} written as an object.";
}
