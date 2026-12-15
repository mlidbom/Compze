#:property UseAppHost=false
#:property PublishAot=false
// UseAppHost: dotnet starts this DLL through its installed host. A scenario's temporary folder can put a generated executable past Windows' path limit.
// PublishAot: not published, so it needs no NativeAOT, whose packs a file-based program restores by default: two runs restoring them at
// once, on an empty package cache, fail on each other's files.
// The public members of the C# 14 extension blocks of compiled libraries, which DocFX's metadata step skips: C-Compare-PublicApi
// compares them as it compares the declarations DocFX gives the rest of the public API.
// Arguments: <assembly path>...
// Writes one line per member, tab-separated: the assembly's name, the uid of the static class that declares the block, as
// DocFX writes a type's uid, the member's key, unique in the class, its kind, Method or Property, and its declaration, such as
// extension(IScopeFactory @this) TResult ExecuteUnitOfWork<TResult>(Func<IScopeResolver, TResult> func).
// Run with: dotnet run --file ExtensionBlockMembers.cs -- <assembly paths>

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

foreach(var assemblyPath in args)
   foreach(var member in ExtensionBlocks.MembersIn(assemblyPath))
      Console.Out.WriteLine(string.Join('\t', member.Assembly, member.ClassUid, member.Key, member.Kind, member.Declaration));

sealed class ExtensionBlockMember
{
   public required string Assembly { get; init; }
   public required string ClassUid { get; init; }
   public required string Key { get; init; }
   public required string Kind { get; init; }
   public required string Declaration { get; init; }
}

///<summary>
/// Reads the extension blocks a compiled library declares. The compiler emits each block of a static class as a nested
/// grouping type, named &lt;G&gt;$&lt;hash&gt;, that holds a skeleton of each member, as declared, marked with the name of a
/// nested marker type, &lt;M&gt;$&lt;hash&gt;, whose method &lt;Extension&gt;$ takes the block's receiver as its parameter.
///</summary>
static class ExtensionBlocks
{
   public static List<ExtensionBlockMember> MembersIn(string assemblyPath)
   {
      var members = new List<ExtensionBlockMember>();
      using var peReader = new PEReader(File.OpenRead(assemblyPath));
      var reader = peReader.GetMetadataReader();
      var assembly = reader.GetString(reader.GetAssemblyDefinition().Name);
      var names = new TypeNames();
      foreach(var classHandle in reader.TypeDefinitions)
      {
         var staticClass = reader.GetTypeDefinition(classHandle);
         if(!staticClass.GetDeclaringType().IsNil || (staticClass.Attributes & TypeAttributes.VisibilityMask) != TypeAttributes.Public) continue;
         var classUid = $"{reader.GetString(staticClass.Namespace)}.{reader.GetString(staticClass.Name)}";
         foreach(var groupingHandle in staticClass.GetNestedTypes())
         {
            var grouping = reader.GetTypeDefinition(groupingHandle);
            if(!reader.GetString(grouping.Name).StartsWith("<G>$", StringComparison.Ordinal)) continue;
            var receivers = ReceiversOfTheMarkers(reader, names, grouping);

            foreach(var methodHandle in grouping.GetMethods())
            {
               var method = reader.GetMethodDefinition(methodHandle);
               if((method.Attributes & MethodAttributes.MemberAccessMask) != MethodAttributes.Public || (method.Attributes & MethodAttributes.SpecialName) != 0) continue;
               var receiver = receivers[MarkerOf(reader, method.GetCustomAttributes())];
               var context = new GenericNames(receiver.TypeParameters, GenericParameterNames(reader, method.GetGenericParameters()));
               var signature = method.DecodeSignature(names, context);
               var name = reader.GetString(method.Name);
               var typeParameters = context.MethodParameters.Length > 0 ? $"<{string.Join(", ", context.MethodParameters)}>" : "";
               var parameters = Parameters(reader, names, method, signature.ParameterTypes);
               var isStatic = (method.Attributes & MethodAttributes.Static) != 0;
               members.Add(new ExtensionBlockMember
               {
                  Assembly = assembly, ClassUid = classUid, Kind = "Method",
                  Key = $"{receiver.Type}|{(isStatic ? "static " : "")}{name}``{context.MethodParameters.Length}({string.Join(",", signature.ParameterTypes)})",
                  Declaration = $"{receiver.Declaration} {(isStatic ? "static " : "")}{signature.ReturnType} {name}{typeParameters}({parameters})"
               });
            }

            foreach(var propertyHandle in grouping.GetProperties())
            {
               var property = reader.GetPropertyDefinition(propertyHandle);
               var accessors = property.GetAccessors();
               var publicAccessors = new[] { (handle: accessors.Getter, text: "get;"), (handle: accessors.Setter, text: "set;") }
                                    .Where(it => !it.handle.IsNil && (reader.GetMethodDefinition(it.handle).Attributes & MethodAttributes.MemberAccessMask) == MethodAttributes.Public)
                                    .ToList();
               if(publicAccessors.Count == 0) continue;
               var receiver = receivers[MarkerOf(reader, property.GetCustomAttributes())];
               var signature = property.DecodeSignature(names, new GenericNames(receiver.TypeParameters, []));
               var name = reader.GetString(property.Name);
               var isStatic = (reader.GetMethodDefinition(publicAccessors[0].handle).Attributes & MethodAttributes.Static) != 0;
               members.Add(new ExtensionBlockMember
               {
                  Assembly = assembly, ClassUid = classUid, Kind = "Property",
                  Key = $"{receiver.Type}|{(isStatic ? "static " : "")}{name}",
                  Declaration = $"{receiver.Declaration} {(isStatic ? "static " : "")}{signature.ReturnType} {name} {{ {string.Join(" ", publicAccessors.Select(it => it.text))} }}"
               });
            }
         }
      }
      return members;
   }

   ///<summary>
   /// Each marker type's receiver, by the marker type's name, from its &lt;Extension&gt;$ method's parameter. The marker type
   /// has the block's type parameters, as declared, where the grouping type has names of the compiler's own, such as $T0.
   ///</summary>
   static Dictionary<string, Receiver> ReceiversOfTheMarkers(MetadataReader reader, TypeNames names, TypeDefinition grouping)
   {
      var receivers = new Dictionary<string, Receiver>(StringComparer.Ordinal);
      foreach(var markerHandle in grouping.GetNestedTypes())
      {
         var marker = reader.GetTypeDefinition(markerHandle);
         var markerName = reader.GetString(marker.Name);
         if(!markerName.StartsWith("<M>$", StringComparison.Ordinal)) continue;
         var markerContext = new GenericNames(GenericParameterNames(reader, marker.GetGenericParameters()), []);
         foreach(var methodHandle in marker.GetMethods())
         {
            var method = reader.GetMethodDefinition(methodHandle);
            if(reader.GetString(method.Name) != "<Extension>$") continue;
            var signature = method.DecodeSignature(names, markerContext);
            var type = signature.ParameterTypes.Single();
            var parameterName = method.GetParameters().Select(it => reader.GetParameter(it)).Where(it => it.SequenceNumber == 1).Select(it => reader.GetString(it.Name)).FirstOrDefault();
            var typeParameters = markerContext.TypeParameters.Length > 0 ? $"<{string.Join(", ", markerContext.TypeParameters)}>" : "";
            var receiverName = parameterName switch { null or "" => "", "this" => " @this", _ => " " + parameterName };
            receivers[markerName] = new Receiver(type, $"extension{typeParameters}({type}{receiverName})", markerContext.TypeParameters);
         }
      }
      return receivers;
   }

   ///<summary>The marker type's name that the compiler's ExtensionMarkerAttribute on a skeleton member holds.</summary>
   static string MarkerOf(MetadataReader reader, CustomAttributeHandleCollection attributes)
   {
      foreach(var handle in attributes)
      {
         var attribute = reader.GetCustomAttribute(handle);
         if(AttributeTypeName(reader, attribute) != "ExtensionMarkerAttribute") continue;
         var value = reader.GetBlobReader(attribute.Value);
         value.ReadUInt16();
         return value.ReadSerializedString() ?? "";
      }
      throw new InvalidOperationException("An extension block's member has no ExtensionMarkerAttribute naming its marker type.");
   }

   static string AttributeTypeName(MetadataReader reader, CustomAttribute attribute) => attribute.Constructor.Kind switch
   {
      HandleKind.MemberReference when reader.GetMemberReference((MemberReferenceHandle)attribute.Constructor).Parent is { Kind: HandleKind.TypeReference } parent
         => reader.GetString(reader.GetTypeReference((TypeReferenceHandle)parent).Name),
      HandleKind.MethodDefinition => reader.GetString(reader.GetTypeDefinition(reader.GetMethodDefinition((MethodDefinitionHandle)attribute.Constructor).GetDeclaringType()).Name),
      _ => ""
   };

   static ImmutableArray<string> GenericParameterNames(MetadataReader reader, GenericParameterHandleCollection parameters)
      => [..parameters.Select(it => reader.GetString(reader.GetGenericParameter(it).Name))];

   ///<summary>A method's parameters as C# declares them: <c>ref</c>, <c>out</c>, <c>in</c> and <c>params</c>, the type, the name, and a default value.</summary>
   static string Parameters(MetadataReader reader, TypeNames names, MethodDefinition method, ImmutableArray<string> types)
   {
      var byPosition = method.GetParameters().Select(it => reader.GetParameter(it)).Where(it => it.SequenceNumber > 0).ToDictionary(it => it.SequenceNumber);
      var declarations = new List<string>();
      for(var index = 0; index < types.Length; index++)
      {
         var type = types[index];
         if(!byPosition.TryGetValue(index + 1, out var parameter))
         {
            declarations.Add(type);
            continue;
         }
         var attributeNames = parameter.GetCustomAttributes().Select(it => AttributeTypeName(reader, reader.GetCustomAttribute(it))).ToHashSet(StringComparer.Ordinal);
         if(type.StartsWith("ref ", StringComparison.Ordinal))
            type = (parameter.Attributes & ParameterAttributes.Out) != 0 ? "out " + type[4..]
                 : attributeNames.Contains("IsReadOnlyAttribute") || attributeNames.Contains("RequiresLocationAttribute") ? "in " + type[4..]
                 : type;
         if(attributeNames.Contains("ParamArrayAttribute") || attributeNames.Contains("ParamCollectionAttribute")) type = "params " + type;
         var declaration = $"{type} {reader.GetString(parameter.Name)}";
         if((parameter.Attributes & ParameterAttributes.HasDefault) != 0) declaration += " = " + DefaultValue(reader, parameter.GetDefaultValue());
         else if((parameter.Attributes & ParameterAttributes.Optional) != 0) declaration += " = default";
         declarations.Add(declaration);
      }
      return string.Join(", ", declarations);
   }

   static string DefaultValue(MetadataReader reader, ConstantHandle handle)
   {
      if(handle.IsNil) return "default";
      var constant = reader.GetConstant(handle);
      var value = reader.GetBlobReader(constant.Value);
      return constant.TypeCode switch
      {
         ConstantTypeCode.NullReference => "null",
         ConstantTypeCode.Boolean => value.ReadBoolean() ? "true" : "false",
         ConstantTypeCode.Char => $"'{value.ReadChar()}'",
         ConstantTypeCode.SByte => value.ReadSByte().ToString(System.Globalization.CultureInfo.InvariantCulture),
         ConstantTypeCode.Byte => value.ReadByte().ToString(System.Globalization.CultureInfo.InvariantCulture),
         ConstantTypeCode.Int16 => value.ReadInt16().ToString(System.Globalization.CultureInfo.InvariantCulture),
         ConstantTypeCode.UInt16 => value.ReadUInt16().ToString(System.Globalization.CultureInfo.InvariantCulture),
         ConstantTypeCode.Int32 => value.ReadInt32().ToString(System.Globalization.CultureInfo.InvariantCulture),
         ConstantTypeCode.UInt32 => value.ReadUInt32().ToString(System.Globalization.CultureInfo.InvariantCulture),
         ConstantTypeCode.Int64 => value.ReadInt64().ToString(System.Globalization.CultureInfo.InvariantCulture),
         ConstantTypeCode.UInt64 => value.ReadUInt64().ToString(System.Globalization.CultureInfo.InvariantCulture),
         ConstantTypeCode.Single => value.ReadSingle().ToString(System.Globalization.CultureInfo.InvariantCulture),
         ConstantTypeCode.Double => value.ReadDouble().ToString(System.Globalization.CultureInfo.InvariantCulture),
         ConstantTypeCode.String => $"\"{value.ReadUTF16(value.Length)}\"",
         _ => "default"
      };
   }
}

///<summary>An extension block's receiver: its type, the block's declaration, such as <c>extension&lt;T&gt;(Box&lt;T&gt; box)</c>, and the block's type parameters.</summary>
sealed class Receiver(string type, string declaration, ImmutableArray<string> typeParameters)
{
   public string Type { get; } = type;
   public string Declaration { get; } = declaration;
   public ImmutableArray<string> TypeParameters { get; } = typeParameters;
}

///<summary>The names of the generic parameters in scope: the type's, and the method's.</summary>
sealed class GenericNames(ImmutableArray<string> typeParameters, ImmutableArray<string> methodParameters)
{
   public ImmutableArray<string> TypeParameters { get; } = typeParameters;
   public ImmutableArray<string> MethodParameters { get; } = methodParameters;
}

///<summary>Writes the types of signatures as C# names them in a declaration, without their namespaces, as DocFX does.</summary>
sealed class TypeNames : ISignatureTypeProvider<string, GenericNames>
{
   public string GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode switch
   {
      PrimitiveTypeCode.Boolean => "bool", PrimitiveTypeCode.Byte => "byte", PrimitiveTypeCode.SByte => "sbyte", PrimitiveTypeCode.Char => "char",
      PrimitiveTypeCode.Int16 => "short", PrimitiveTypeCode.UInt16 => "ushort", PrimitiveTypeCode.Int32 => "int", PrimitiveTypeCode.UInt32 => "uint",
      PrimitiveTypeCode.Int64 => "long", PrimitiveTypeCode.UInt64 => "ulong", PrimitiveTypeCode.Single => "float", PrimitiveTypeCode.Double => "double",
      PrimitiveTypeCode.String => "string", PrimitiveTypeCode.Object => "object", PrimitiveTypeCode.IntPtr => "nint", PrimitiveTypeCode.UIntPtr => "nuint",
      PrimitiveTypeCode.Void => "void", _ => typeCode.ToString()
   };

   public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind)
   {
      var type = reader.GetTypeDefinition(handle);
      var name = WithoutArity(reader.GetString(type.Name));
      var declaring = type.GetDeclaringType();
      return declaring.IsNil ? name : GetTypeFromDefinition(reader, declaring, rawTypeKind) + "." + name;
   }

   public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind)
   {
      var reference = reader.GetTypeReference(handle);
      var name = WithoutArity(reader.GetString(reference.Name));
      return reference.ResolutionScope.Kind == HandleKind.TypeReference
                ? GetTypeFromReference(reader, (TypeReferenceHandle)reference.ResolutionScope, rawTypeKind) + "." + name
                : name;
   }

   public string GetTypeFromSpecification(MetadataReader reader, GenericNames genericContext, TypeSpecificationHandle handle, byte rawTypeKind)
      => reader.GetTypeSpecification(handle).DecodeSignature(this, genericContext);

   public string GetSZArrayType(string elementType) => elementType + "[]";
   public string GetArrayType(string elementType, ArrayShape shape) => $"{elementType}[{new string(',', shape.Rank - 1)}]";
   public string GetByReferenceType(string elementType) => "ref " + elementType;
   public string GetPointerType(string elementType) => elementType + "*";
   public string GetPinnedType(string elementType) => elementType;
   public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => unmodifiedType;
   public string GetGenericTypeParameter(GenericNames genericContext, int index) => genericContext.TypeParameters[index];
   public string GetGenericMethodParameter(GenericNames genericContext, int index) => genericContext.MethodParameters[index];

   public string GetFunctionPointerType(MethodSignature<string> signature)
      => $"delegate*<{string.Join(", ", signature.ParameterTypes.Append(signature.ReturnType))}>";

   public string GetGenericInstantiation(string genericType, ImmutableArray<string> typeArguments) => genericType switch
   {
      "Nullable" when typeArguments.Length == 1 => typeArguments[0] + "?",
      "ValueTuple" => $"({string.Join(", ", typeArguments)})",
      _ => $"{genericType}<{string.Join(", ", typeArguments)}>"
   };

   static string WithoutArity(string name) => name.IndexOf('`') is var tick and >= 0 ? name[..tick] : name;
}
