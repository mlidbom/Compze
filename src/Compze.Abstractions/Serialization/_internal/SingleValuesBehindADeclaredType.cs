namespace Compze.Abstractions.Serialization._internal;

///<summary>What Compze's serializers refuse of a value written as a single value, such as a number, a text, a <see cref="Guid"/>, one of<br/>
/// Compze's ids, or a value object that a converter of its own writes so: to write it behind a member declared as <see cref="object"/>, an<br/>
/// interface or an abstract class.</summary>
///<remarks>Behind such a member a value needs its <c>$type</c> to be read back as its own type, and a single value has no room for one.<br/>
/// Written without it, it would be stored, and fail when read, or be read back as another type without a word: Newtonsoft reads an<br/>
/// <see cref="int"/> back as a <see cref="long"/>, and a <see cref="Guid"/> as a <see cref="string"/>.</remarks>
static class SingleValuesBehindADeclaredType
{
   ///<summary>Why a <paramref name="valueType"/>, which is written as a single value, can't be written behind <paramref name="declaredType"/>.</summary>
   internal static string WhyOneCantBeWrittenAs(Type valueType, Type declaredType) =>
      $"A {valueType.FullName} can't be written where a {declaredType.FullName} is declared: it is written as a single value, which has no room for "
    + $"the $type it needs there, to be read back as a {valueType.Name}. Declare the member as a {valueType.Name}, or hold the value in a type of your own.";
}
