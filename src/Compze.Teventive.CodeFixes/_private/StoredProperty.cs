namespace Compze.Teventive.CodeFixes._private;

/// <summary>
/// A generated property that stores a constructor argument and implements the corresponding interface property.<br/>
/// <c>public string Name { get; } = name;</c>.
/// </summary>
sealed class StoredProperty
{
   /// <summary>Its type, as the class's file names it.</summary>
   internal string Type { get; }
   internal string Name { get; }

   /// <summary>Its accessors, those of the interface's property: <c>get;</c>, <c>get; init;</c> or <c>get; set;</c>.</summary>
   internal string Accessors { get; }

   /// <summary>The constructor parameter that supplies the initial value.</summary>
   internal string Parameter { get; }

   internal StoredProperty(string type, string name, string accessors, string parameter)
   {
      Type = type;
      Name = name;
      Accessors = accessors;
      Parameter = parameter;
   }
}
