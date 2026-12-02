using System.Reflection;

namespace Compze.Must._private.Serialization;

/// <summary>
/// The name Must writes each member of a type's values under in their JSON.<br/>
/// A property has its own name. A field has its own name too, unless a property, or a field of a more derived class, has it already:
/// then it is qualified with the name of the class that declares it, such as <c>Encoding._codePage</c>.<br/>
/// The backing field of an auto-property that isn't serialized itself, such as a base class's private one, has the auto-property's name.
/// </summary>
/// <remarks>
/// The names in a JSON object must differ: given two members of one name, Newtonsoft throws an <see cref="ArgumentException"/>,
/// "An item with the same key has already been added". Must could then serialize no value of a type such as System.Text.OSEncoding,
/// whose private <c>_codePage</c> hides the internal one of <see cref="System.Text.Encoding"/>.
/// </remarks>
/// <remarks>
/// The names are given over every member, whichever of them a <see cref="MemberVisibility"/> includes, so that a member has the same name
/// in every comparison and failure message.
/// </remarks>
class MemberNamesInTheJson
{
   readonly Dictionary<FieldInfo, string> _fieldNames = new();

   /// <param name="properties">The properties of the type, each of which keeps its own name.</param>
   /// <param name="fieldsFromTheMostDerivedClassUp">The fields of the type and of its base classes, the most derived class's first, so that of
   /// two fields of one name, the one a base class declares, which the other hides, is the one qualified.</param>
   public MemberNamesInTheJson(IEnumerable<PropertyInfo> properties, IEnumerable<FieldInfo> fieldsFromTheMostDerivedClassUp)
   {
      var takenNames = properties.Select(it => it.Name).ToHashSet(StringComparer.Ordinal);
      foreach(var field in fieldsFromTheMostDerivedClassUp)
      {
         var ownName = field.NameOfTheAutoPropertyItBacks ?? field.Name;
         var name = takenNames.Contains(ownName) ? $"{field.DeclaringType._assert().NotNull().Name}.{ownName}" : ownName;
         takenNames.Add(name);
         _fieldNames.Add(field, name);
      }
   }

   public string Of(MemberInfo member) => member is FieldInfo field ? _fieldNames[field] : member.Name;
}
