#:property PublishAot=false
// Not published, so it needs no NativeAOT, whose packs a file-based program restores by default: two runs restoring them at once, on an
// empty package cache, fail on each other's files.
// What compiled assemblies use of others: each type and member a consumer assembly references in a provider assembly, with
// whether the provider's declaration is visible outside it, read from the metadata, exact: an overload is matched by its
// signature. C-Get-AssemblyUses runs it and says what it reports.
// Arguments: --consumer <assembly path>... --provider <assembly path>...
// Writes one tab-separated line per use to standard output: consumer, provider, type, member, signature, visibility
// (public, internal or unknown). The member and signature are empty for a type referenced with none of its members.
// Run with: dotnet run --file AssemblyUses.cs -- <arguments>

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

var consumerPaths = new List<string>();
var providerPaths = new List<string>();
for(var index = 0; index < args.Length; index += 2)
{
   switch(args[index])
   {
      case "--consumer": consumerPaths.Add(Path.GetFullPath(args[index + 1])); break;
      case "--provider": providerPaths.Add(Path.GetFullPath(args[index + 1])); break;
      default: throw new ArgumentException($"Unknown argument {args[index]}");
   }
}

var providers = providerPaths.Select(it => new CompiledAssembly(it)).ToDictionary(it => it.Name, StringComparer.OrdinalIgnoreCase);
foreach(var consumerPath in consumerPaths)
{
   using var consumer = new CompiledAssembly(consumerPath);
   foreach(var use in consumer.UsesOf(providers).DistinctBy(it => (it.Provider, it.Type, it.Member, it.Signature)).OrderBy(it => it.Provider, StringComparer.Ordinal).ThenBy(it => it.Type, StringComparer.Ordinal).ThenBy(it => it.Member, StringComparer.Ordinal).ThenBy(it => it.Signature, StringComparer.Ordinal))
      Console.Out.WriteLine(string.Join('\t', consumer.Name, use.Provider, use.Type, use.Member, use.Signature, use.Visibility));
}
foreach(var provider in providers.Values) provider.Dispose();

///<summary>One type or member of a provider assembly that a consumer assembly references.</summary>
sealed class Use
{
   public string Provider { get; }
   public string Type { get; }
   public string Member { get; }
   public string Signature { get; }
   public string Visibility { get; }

   public Use(string provider, string type, string member, string signature, string visibility)
   {
      Provider = provider;
      Type = type;
      Member = member;
      Signature = signature;
      Visibility = visibility;
   }
}

///<summary>An assembly file, read through its metadata, without loading it.</summary>
sealed class CompiledAssembly : IDisposable
{
   readonly FileStream _stream;
   readonly PEReader _peReader;
   readonly MetadataReader _reader;
   readonly SignatureAsText _signatures;
   readonly Lazy<Dictionary<string, TypeDefinitionHandle>> _typesByFullName;

   public string Name { get; }

   public CompiledAssembly(string path)
   {
      _stream = File.OpenRead(path);
      _peReader = new PEReader(_stream);
      _reader = _peReader.GetMetadataReader();
      _signatures = new SignatureAsText(_reader);
      Name = _reader.GetString(_reader.GetAssemblyDefinition().Name);
      _typesByFullName = new(() => _reader.TypeDefinitions.ToDictionary(it => FullNameOf(it), StringComparer.Ordinal));
   }

   public IEnumerable<Use> UsesOf(IReadOnlyDictionary<string, CompiledAssembly> providers)
   {
      var typesWithReferencedMembers = new HashSet<(string Provider, string Type)>();
      foreach(var handle in _reader.MemberReferences)
      {
         var reference = _reader.GetMemberReference(handle);
         if(TypeReferenceOf(reference.Parent) is not { } typeReference) continue;
         var (assembly, type) = _signatures.AssemblyAndFullNameOf(typeReference);
         if(assembly == null || !providers.TryGetValue(assembly, out var provider)) continue;
         typesWithReferencedMembers.Add((provider.Name, type));
         var member = _reader.GetString(reference.Name);
         var signature = reference.GetKind() == MemberReferenceKind.Method
                            ? SignatureAsText.Format(reference.DecodeMethodSignature(_signatures, null))
                            : reference.DecodeFieldSignature(_signatures, null);
         yield return new Use(provider.Name, type, member, signature, provider.VisibilityOfMember(type, member, signature));
      }

      foreach(var handle in _reader.TypeReferences)
      {
         var (assembly, type) = _signatures.AssemblyAndFullNameOf(handle);
         if(assembly == null || !providers.TryGetValue(assembly, out var provider) || typesWithReferencedMembers.Contains((provider.Name, type))) continue;
         yield return new Use(provider.Name, type, "", "", provider.VisibilityOfType(type));
      }
   }

   string VisibilityOfType(string type) =>
      !_typesByFullName.Value.TryGetValue(type, out var handle) ? "unknown" : IsVisibleOutside(handle) ? "public" : "internal";

   string VisibilityOfMember(string type, string member, string signature)
   {
      if(!_typesByFullName.Value.TryGetValue(type, out var handle)) return "unknown";
      for(TypeDefinitionHandle? declaring = handle; declaring is { } current; declaring = FindLocalBaseType(current))
      {
         if(DeclarationOf(current, member, signature) is { } isVisible)
            return IsVisibleOutside(handle) && isVisible ? "public" : "internal";
      }
      return "unknown";
   }

   bool? DeclarationOf(TypeDefinitionHandle typeHandle, string member, string signature)
   {
      var type = _reader.GetTypeDefinition(typeHandle);
      foreach(var methodHandle in type.GetMethods())
      {
         var method = _reader.GetMethodDefinition(methodHandle);
         if(_reader.GetString(method.Name) != member || SignatureAsText.Format(method.DecodeSignature(_signatures, null)) != signature) continue;
         return (method.Attributes & MethodAttributes.MemberAccessMask) is MethodAttributes.Public or MethodAttributes.Family or MethodAttributes.FamORAssem;
      }
      foreach(var fieldHandle in type.GetFields())
      {
         var field = _reader.GetFieldDefinition(fieldHandle);
         if(_reader.GetString(field.Name) != member || field.DecodeSignature(_signatures, null) != signature) continue;
         return (field.Attributes & FieldAttributes.FieldAccessMask) is FieldAttributes.Public or FieldAttributes.Family or FieldAttributes.FamORAssem;
      }
      return null;
   }

   TypeDefinitionHandle? FindLocalBaseType(TypeDefinitionHandle handle)
   {
      var baseType = _reader.GetTypeDefinition(handle).BaseType;
      if(baseType.IsNil) return null;
      if(baseType.Kind == HandleKind.TypeDefinition) return (TypeDefinitionHandle)baseType;
      if(baseType.Kind == HandleKind.TypeSpecification
      && _signatures.GenericTypeDefinitionOf((TypeSpecificationHandle)baseType) is { Kind: HandleKind.TypeDefinition } definition)
         return (TypeDefinitionHandle)definition;
      return null;
   }

   bool IsVisibleOutside(TypeDefinitionHandle handle)
   {
      var type = _reader.GetTypeDefinition(handle);
      var visibility = type.Attributes & TypeAttributes.VisibilityMask;
      var declaring = type.GetDeclaringType();
      return declaring.IsNil
                ? visibility == TypeAttributes.Public
                : visibility is TypeAttributes.NestedPublic or TypeAttributes.NestedFamily or TypeAttributes.NestedFamORAssem && IsVisibleOutside(declaring);
   }

   TypeReferenceHandle? TypeReferenceOf(EntityHandle parent) => parent.Kind switch
   {
      HandleKind.TypeReference => (TypeReferenceHandle)parent,
      HandleKind.TypeSpecification when _signatures.GenericTypeDefinitionOf((TypeSpecificationHandle)parent) is { Kind: HandleKind.TypeReference } definition => (TypeReferenceHandle)definition,
      _ => null
   };

   string FullNameOf(TypeDefinitionHandle handle)
   {
      var type = _reader.GetTypeDefinition(handle);
      var name = _reader.GetString(type.Name);
      var declaring = type.GetDeclaringType();
      if(!declaring.IsNil) return $"{FullNameOf(declaring)}+{name}";
      var @namespace = _reader.GetString(type.Namespace);
      return @namespace.Length == 0 ? name : $"{@namespace}.{name}";
   }

   public void Dispose()
   {
      _peReader.Dispose();
      _stream.Dispose();
   }
}

///<summary>Signatures as text in which a type is named by its full name, the same in every assembly, so that a member<br/>
/// reference's signature in one assembly can be compared with the signature of a declaration in another.</summary>
sealed class SignatureAsText : ISignatureTypeProvider<string, object?>
{
   readonly MetadataReader _reader;

   public SignatureAsText(MetadataReader reader) => _reader = reader;

   public static string Format(MethodSignature<string> signature) =>
      $"{(signature.GenericParameterCount > 0 ? $"<{signature.GenericParameterCount}>" : "")}({string.Join(", ", signature.ParameterTypes)}) : {signature.ReturnType}";

   ///<summary>The assembly a type reference resolves to, or null for one in the referencing assembly's own module, and the<br/>
   /// type's full name, with + between a nested type and the type it is nested in.</summary>
   public (string? Assembly, string FullName) AssemblyAndFullNameOf(TypeReferenceHandle handle)
   {
      var reference = _reader.GetTypeReference(handle);
      var name = _reader.GetString(reference.Name);
      var scope = reference.ResolutionScope;
      if(scope.Kind == HandleKind.TypeReference)
      {
         var (assembly, outer) = AssemblyAndFullNameOf((TypeReferenceHandle)scope);
         return (assembly, $"{outer}+{name}");
      }
      var @namespace = _reader.GetString(reference.Namespace);
      var fullName = @namespace.Length == 0 ? name : $"{@namespace}.{name}";
      return scope.Kind == HandleKind.AssemblyReference
                ? (_reader.GetString(_reader.GetAssemblyReference((AssemblyReferenceHandle)scope).Name), fullName)
                : (null, fullName);
   }

   ///<summary>The generic type a type specification instantiates, or null when it instantiates none.</summary>
   public EntityHandle? GenericTypeDefinitionOf(TypeSpecificationHandle handle)
   {
      var blob = _reader.GetBlobReader(_reader.GetTypeSpecification(handle).Signature);
      if(blob.ReadSignatureTypeCode() != SignatureTypeCode.GenericTypeInstance) return null;
      blob.ReadSignatureTypeCode();
      return blob.ReadTypeHandle();
   }

   public string GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode.ToString();
   public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) => FullNameOf(reader, handle);
   public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) => AssemblyAndFullNameOf(handle).FullName;
   public string GetTypeFromSpecification(MetadataReader reader, object? genericContext, TypeSpecificationHandle handle, byte rawTypeKind) =>
      reader.GetTypeSpecification(handle).DecodeSignature(this, genericContext);
   public string GetSZArrayType(string elementType) => $"{elementType}[]";
   public string GetArrayType(string elementType, ArrayShape shape) => $"{elementType}[{new string(',', shape.Rank - 1)}]";
   public string GetByReferenceType(string elementType) => $"{elementType}&";
   public string GetPointerType(string elementType) => $"{elementType}*";
   public string GetPinnedType(string elementType) => $"{elementType} pinned";
   public string GetGenericInstantiation(string genericType, ImmutableArray<string> typeArguments) => $"{genericType}<{string.Join(", ", typeArguments)}>";
   public string GetGenericTypeParameter(object? genericContext, int index) => $"!{index}";
   public string GetGenericMethodParameter(object? genericContext, int index) => $"!!{index}";
   public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => $"{unmodifiedType} {(isRequired ? "modreq" : "modopt")}({modifier})";
   public string GetFunctionPointerType(MethodSignature<string> signature) => $"method {Format(signature)}";

   static string FullNameOf(MetadataReader reader, TypeDefinitionHandle handle)
   {
      var type = reader.GetTypeDefinition(handle);
      var name = reader.GetString(type.Name);
      var declaring = type.GetDeclaringType();
      if(!declaring.IsNil) return $"{FullNameOf(reader, declaring)}+{name}";
      var @namespace = reader.GetString(type.Namespace);
      return @namespace.Length == 0 ? name : $"{@namespace}.{name}";
   }
}
