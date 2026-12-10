namespace Compze.Teventive.CodeFixes._private;

/// <summary>
/// A property an added tevent class keeps the value of a constructor parameter in, implementing its interface's property of that name:<br/>
/// <c>public string Name { get; } = name;</c>.
/// </summary>
sealed class KeptProperty
{
   /// <summary>Its type, as the class's file names it.</summary>
   internal string Type { get; }
   internal string Name { get; }

   /// <summary>Its accessors, those of the interface's property: <c>get;</c>, <c>get; init;</c> or <c>get; set;</c>.</summary>
   internal string Accessors { get; }

   /// <summary>The constructor parameter it keeps.</summary>
   internal string Parameter { get; }

   internal KeptProperty(string type, string name, string accessors, string parameter)
   {
      Type = type;
      Name = name;
      Accessors = accessors;
      Parameter = parameter;
   }
}
