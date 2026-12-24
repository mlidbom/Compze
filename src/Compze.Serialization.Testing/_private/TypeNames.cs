namespace Compze.Serialization.Testing._private;

///<summary>The names that sample files give types, for whoever reads the files.</summary>
static class TypeNames
{
   extension(Type @this)
   {
      ///<summary>A name for a sample file of the type: its name, with those of the types it is nested in, without generic arities.</summary>
      internal string GetFileName() => @this.DeclaringType is {} outer ? $"{outer.GetFileName()}.{RemoveGenericArity(@this.Name)}" : RemoveGenericArity(@this.Name);

      ///<summary>The type's full name as C# writes it.</summary>
      internal string GetReadableName() =>
         @this.IsConstructedGenericType
            ? $"{@this.GetGenericTypeDefinition().GetReadableName()}<{string.Join(", ", @this.GetGenericArguments().Select(it => it.GetReadableName()))}>"
            : RemoveGenericArity(@this.FullName!.Replace('+', '.'));
   }

   static string RemoveGenericArity(string name) => name.Split('`')[0];
}
