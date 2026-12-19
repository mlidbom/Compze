namespace Compze.Internals.Serialization;

///<summary>A member of a type where stored JSON holds it: the type it is a member of and its name, which a value is stored under wherever<br/>
/// the type sits, the path it sits at in that JSON, and whether it holds a value there.</summary>
///<remarks>A member holds no value when it holds null, an absence of a value, such as Compze's <c>Option&lt;T&gt;.None</c>, or a collection<br/>
/// with no items, whose items' members nothing then guards.</remarks>
public sealed class StoredMember
{
   internal StoredMember(Type type, string name, string path, bool holdsAValue)
   {
      Type = type;
      Name = name;
      Path = path;
      HoldsAValue = holdsAValue;
   }

   ///<summary>The type it is a member of.</summary>
   public Type Type { get; }

   ///<summary>The name it is stored under.</summary>
   public string Name { get; }

   ///<summary>Where it sits in the JSON, such as <c>Lines[].Product</c>.</summary>
   public string Path { get; }

   ///<summary>Whether it holds a value where it sits.</summary>
   public bool HoldsAValue { get; }

   ///<summary>The member of the type, wherever the type sits: <c>Namespace.Type.Member</c>.</summary>
   public string OfItsType => $"{Type.FullName}.{Name}";
}
