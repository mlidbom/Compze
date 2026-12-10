namespace Compze.Teventive.CodeFixes._private;

/// <summary>A parameter of a constructor an added tevent class declares: its type, as the class's file names it, and its name.</summary>
sealed class ConstructorParameter
{
   internal string Type { get; }
   internal string Name { get; }

   internal ConstructorParameter(string type, string name)
   {
      Type = type;
      Name = name;
   }
}
