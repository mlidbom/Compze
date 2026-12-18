namespace Compze.Serialization.SystemTextJson._internal;

///<summary>A member of a type where stored JSON holds it: the type it is a member of and its name, which a value is stored under wherever<br/>
/// the type sits, the path it sits at in that JSON, and whether it holds a value there.</summary>
///<remarks>A member holds no value when it holds null, <see cref="Compze.Abstractions.Option{T}.None"/>, which is Compze's absence of a value,<br/>
/// or a collection with no items, whose items' members nothing then guards.</remarks>
sealed class StoredMember
{
   internal StoredMember(Type type, string name, string path, bool holdsAValue)
   {
      Type = type;
      Name = name;
      Path = path;
      HoldsAValue = holdsAValue;
   }

   ///<summary>The type it is a member of.</summary>
   internal Type Type { get; }

   ///<summary>The name it is stored under.</summary>
   internal string Name { get; }

   ///<summary>Where it sits in the JSON, such as <c>Lines[].Product</c>.</summary>
   internal string Path { get; }

   internal bool HoldsAValue { get; }

   ///<summary>The member of the type, wherever the type sits: <c>Namespace.Type.Member</c>.</summary>
   internal string OfItsType => $"{Type.FullName}.{Name}";
}
