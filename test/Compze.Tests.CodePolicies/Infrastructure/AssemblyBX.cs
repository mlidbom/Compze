using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Compze.Tests.CodePolicies.Infrastructure;

///<summary>What an assembly's compiled code refers to, read from its metadata.</summary>
static class AssemblyBX
{
   extension(Assembly @this)
   {
      ///<summary>Each top-level type of another assembly that this assembly refers to, or has a reference to a type nested in: the name of the<br/>
      /// assembly that declares it, its namespace and its sname.</summary>
      public IEnumerable<(string DeclaringAssembly, string Namespace, string Name)> GetReferencedTopLevelTypes()
      {
         using var peReader = new PEReader(File.OpenRead(@this.Location));
         var metadata = peReader.GetMetadataReader();
         foreach(var handle in metadata.TypeReferences)
         {
            var type = FindTopLevelType(metadata, handle);
            if(type.ResolutionScope.Kind != HandleKind.AssemblyReference) continue;

            var declaringAssembly = metadata.GetAssemblyReference((AssemblyReferenceHandle)type.ResolutionScope);
            yield return (metadata.GetString(declaringAssembly.Name), metadata.GetString(type.Namespace), metadata.GetString(type.Name));
         }
      }
   }

   ///<summary>The type that <paramref name="handle"/> refers to, or, of a nested type, the outermost type that contains it.</summary>
   static TypeReference FindTopLevelType(MetadataReader metadata, TypeReferenceHandle handle)
   {
      var type = metadata.GetTypeReference(handle);
      while(type.ResolutionScope.Kind == HandleKind.TypeReference)
         type = metadata.GetTypeReference((TypeReferenceHandle)type.ResolutionScope);
      return type;
   }
}
