using System.Reflection;
using System.Reflection.Metadata;

namespace Compze.TypeIdentifiers._private;

///<summary>Looks for a type declaration or forwarder by name without loading unrelated types in the assembly.</summary>
sealed class AssemblyTypeDeclarations
{
   readonly TypeName _requested;
   internal TypeName OutermostType { get; }
   internal enum Declaration { Absent, Defined, OutermostTypeForwarded }

   internal AssemblyTypeDeclarations(TypeName name)
   {
      while(name.IsArray || name.IsPointer || name.IsByRef) name = name.GetElementType();
      _requested = name;
      while(name.IsNested) name = name.DeclaringType;
      OutermostType = name;
   }

   internal unsafe Declaration FindIn(Assembly assembly)
   {
      if(!assembly.TryGetRawMetadata(out var metadata, out var length))
         return assembly.DefinedTypes.Any(it => it.FullName == _requested.FullName)
             || (!assembly.IsDynamic && assembly.GetForwardedTypes().Any(it => it.FullName == _requested.FullName))
                   ? Declaration.Defined : Declaration.Absent;

      try
      {
         var reader = new MetadataReader(metadata, length);
         if(reader.TypeDefinitions.Any(it => Matches(reader, reader.GetTypeDefinition(it), _requested))) return Declaration.Defined;

         return reader.ExportedTypes.Select(reader.GetExportedType).Any(it =>
                   it.IsForwarder && reader.StringComparer.Equals(it.Name, TypeName.Unescape(OutermostType.Name))
                                  && reader.StringComparer.Equals(it.Namespace, TypeName.Unescape(OutermostType.Namespace)))
                   ? Declaration.OutermostTypeForwarded : Declaration.Absent;
      }
      finally
      {
         GC.KeepAlive(assembly); // The metadata pointer is valid only while its assembly is alive.
      }
   }

   static bool Matches(MetadataReader reader, TypeDefinition definition, TypeName name)
   {
      if(!reader.StringComparer.Equals(definition.Name, TypeName.Unescape(name.Name))) return false;
      var declaringType = definition.GetDeclaringType();
      return name.IsNested
                ? !declaringType.IsNil && Matches(reader, reader.GetTypeDefinition(declaringType), name.DeclaringType)
                : declaringType.IsNil && reader.StringComparer.Equals(definition.Namespace, TypeName.Unescape(name.Namespace));
   }
}
