// Who uses each public type and member of Compze's libraries: the other Compze libraries, Compze's own tests, and the
// repositories that use Compze's packages. C-Get-PublicApiUsage runs it and says what it reports.
// Arguments: --compze <root> [--repository <path>]... [--max-users <n>] [--project <wildcard>]... [--tsv <file>]
// Writes the report, as Markdown, to standard output. Run with: dotnet run --file PublicApiUsage.cs -- <arguments>

using System.Diagnostics;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;
using System.Text.RegularExpressions;

var commandLine = new CommandLine(args);
var compze = new CompzeCheckout(commandLine.CompzeRoot, commandLine.ProjectPatterns);
var repositories = commandLine.RepositoryPaths.Select(it => new ConsumerRepository(it)).ToList();
var report = new UsageReport(compze, repositories.Where(it => it.ReferencesCompze).ToList(), repositories.Where(it => !it.ReferencesCompze).ToList(), commandLine.MaxUsers);
Console.Out.Write(report.Markdown());
if(commandLine.TsvPath != null) File.WriteAllText(commandLine.TsvPath, report.Tsv());

sealed class CommandLine
{
   public string CompzeRoot { get; } = "";
   public List<string> RepositoryPaths { get; } = [];
   public List<string> ProjectPatterns { get; } = [];
   public int MaxUsers { get; } = 1;
   public string? TsvPath { get; }

   public CommandLine(string[] args)
   {
      for(var index = 0; index < args.Length; index += 2)
      {
         var value = args[index + 1];
         switch(args[index])
         {
            case "--compze": CompzeRoot = Path.GetFullPath(value); break;
            case "--repository": RepositoryPaths.Add(Path.GetFullPath(value)); break;
            case "--project": ProjectPatterns.Add(value); break;
            case "--max-users": MaxUsers = int.Parse(value); break;
            case "--tsv": TsvPath = Path.GetFullPath(value); break;
            default: throw new ArgumentException($"Unknown argument {args[index]}");
         }
      }
   }
}

///<summary>The files git tracks in a repository, and the names that occur in each: every identifier, comments and strings included.</summary>
sealed class TrackedSource
{
   static readonly Regex Identifier = new("[A-Za-z_][A-Za-z0-9_]*", RegexOptions.Compiled);
   static readonly Regex UsingDirectiveOrNamespace = new(@"^\s*((global\s+)?using\s+(static\s+)?[\w.]+\s*;|namespace\s+[\w.]+)", RegexOptions.Compiled | RegexOptions.Multiline);
   readonly Dictionary<string, List<string>> _filesByName = new(StringComparer.Ordinal);

   public TrackedSource(string repository)
   {
      foreach(var relativePath in Git.TrackedFiles(repository, "*.cs", "*.xaml", "*.axaml"))
      {
         var path = Path.Combine(repository, relativePath);
         if(!File.Exists(path)) continue;
         var text = UsingDirectiveOrNamespace.Replace(File.ReadAllText(path), "");
         foreach(var name in Identifier.Matches(text).Select(it => it.Value).Distinct())
         {
            if(!_filesByName.TryGetValue(name, out var files)) _filesByName[name] = files = [];
            files.Add(relativePath);
         }
      }
   }

   ///<summary>The repository-relative paths, with forward slashes, of the files in which <paramref name="name"/> occurs.</summary>
   public IReadOnlyList<string> FilesMentioning(string name) => _filesByName.TryGetValue(name, out var files) ? files : [];
}

static class Git
{
   public static string[] TrackedFiles(string repository, params string[] pathspecs)
      => Run(repository, ["ls-files", "-z", "--", .. pathspecs]).Split('\0', StringSplitOptions.RemoveEmptyEntries);

   public static string ShortHead(string repository) => Run(repository, ["rev-parse", "--short", "HEAD"]).Trim();

   static string Run(string repository, string[] arguments)
   {
      var start = new ProcessStartInfo("git") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
      start.ArgumentList.Add("-C");
      start.ArgumentList.Add(repository);
      foreach(var argument in arguments) start.ArgumentList.Add(argument);
      using var process = Process.Start(start)!;
      var output = process.StandardOutput.ReadToEnd();
      process.WaitForExit();
      return output;
   }
}

///<summary>A Compze library's public type, or a public or protected member of one, read from the library's compiled assembly.</summary>
sealed class PublicApiItem
{
   public required string Library { get; init; }
   public required string FullTypeName { get; init; }
   public required string TypeName { get; init; }
   public required string TypeKind { get; init; }
   ///<summary>"type", or the member's kind: "method", "property", "field" or "event".</summary>
   public required string MemberKind { get; init; }
   public required string MemberName { get; init; }
   ///<summary>The source files, relative to the Compze checkout with forward slashes, that declare it, as far as its PDB tells.</summary>
   public required HashSet<string> DeclaringFiles { get; init; }

   public bool IsType => MemberKind == "type";
   public bool IsStaticClass => TypeKind == "static class";
   ///<summary>The name a use of it spells in source: the type's own name, without its namespace or the types it is nested in, or the member's.</summary>
   public string SpelledName => IsType ? TypeName.Split('.')[^1] : MemberName;
   public string DisplayName => IsType ? TypeName : $"{TypeName}.{MemberName}";
}

///<summary>What a compiled assembly references of Compze's assemblies: each type, and each member, from its TypeRef and MemberRef tables.</summary>
sealed class CompzeReferences
{
   readonly HashSet<(string assembly, string type)> _types = [];
   readonly HashSet<(string assembly, string type, string member)> _members = [];

   public CompzeReferences(string assemblyPath)
   {
      using var peReader = new PEReader(File.OpenRead(assemblyPath));
      if(!peReader.HasMetadata) return;
      var reader = peReader.GetMetadataReader();
      foreach(var handle in reader.TypeReferences)
         if(Resolve(reader, handle) is { } type && type.assembly.StartsWith("Compze.", StringComparison.Ordinal)) _types.Add(type);
      foreach(var handle in reader.MemberReferences)
      {
         var reference = reader.GetMemberReference(handle);
         if(ResolveParent(reader, reference.Parent) is not { } type || !type.assembly.StartsWith("Compze.", StringComparison.Ordinal)) continue;
         _members.Add((type.assembly, type.type, PublicSurface.MemberNameOf(reader.GetString(reference.Name))));
      }
   }

   public bool ReferencesType(string assembly, string type) => _types.Contains((assembly, type));
   public bool ReferencesMember(string assembly, string type, string member) => _members.Contains((assembly, type, member));

   static (string assembly, string type)? Resolve(MetadataReader reader, TypeReferenceHandle handle)
   {
      var reference = reader.GetTypeReference(handle);
      var name = PublicSurface.WithoutArity(reader.GetString(reference.Name));
      var scope = reference.ResolutionScope;
      if(scope.Kind == HandleKind.TypeReference)
         return Resolve(reader, (TypeReferenceHandle)scope) is { } outer ? (outer.assembly, outer.type + "." + name) : null;
      if(scope.Kind != HandleKind.AssemblyReference) return null;
      var assembly = reader.GetString(reader.GetAssemblyReference((AssemblyReferenceHandle)scope).Name);
      var ns = reader.GetString(reference.Namespace);
      return (assembly, ns.Length > 0 ? ns + "." + name : name);
   }

   static (string assembly, string type)? ResolveParent(MetadataReader reader, EntityHandle parent)
   {
      if(parent.Kind == HandleKind.TypeReference) return Resolve(reader, (TypeReferenceHandle)parent);
      if(parent.Kind != HandleKind.TypeSpecification) return null;
      var signature = reader.GetBlobReader(reader.GetTypeSpecification((TypeSpecificationHandle)parent).Signature);
      if(signature.ReadSignatureTypeCode() != SignatureTypeCode.GenericTypeInstance) return null;
      signature.ReadSignatureTypeCode();
      var genericType = signature.ReadTypeHandle();
      return genericType.Kind == HandleKind.TypeReference ? Resolve(reader, (TypeReferenceHandle)genericType) : null;
   }
}

///<summary>Reads a compiled library's public types and their public and protected members, with the files the PDB says declare them.</summary>
static class PublicSurface
{
   ///<summary>Members every caller reaches through a .NET interface or base type, or the compiler calls: how often a name occurs says nothing of them.</summary>
   static readonly HashSet<string> NamesTheRuntimeOrCompilerCall =
   [
      "Equals", "GetHashCode", "ToString", "Dispose", "DisposeAsync", "GetEnumerator", "GetAsyncEnumerator", "MoveNext",
      "MoveNextAsync", "Current", "Reset", "CompareTo", "Deconstruct", "AppendLiteral", "AppendFormatted", "GetAwaiter"
   ];

   ///<summary>What an await calls on an awaiter, a type with a GetResult method.</summary>
   static readonly HashSet<string> AwaiterPattern = ["IsCompleted", "GetResult", "OnCompleted", "UnsafeOnCompleted"];

   public static string WithoutArity(string name) => name.IndexOf('`') is var tick and >= 0 ? name[..tick] : name;

   ///<summary>A property's or event's name for its accessor's, which is also how C# 14 compiles an extension block's property.</summary>
   public static string MemberNameOf(string metadataName)
   {
      foreach(var prefix in new[] { "get_", "set_", "add_", "remove_" })
         if(metadataName.StartsWith(prefix, StringComparison.Ordinal)) return metadataName[prefix.Length..];
      return metadataName;
   }

   public static List<PublicApiItem> Of(string library, string assemblyPath, string compzeRoot)
   {
      var items = new List<PublicApiItem>();
      using var peReader = new PEReader(File.OpenRead(assemblyPath));
      var reader = peReader.GetMetadataReader();
      var pdbPath = Path.ChangeExtension(assemblyPath, ".pdb");
      using var pdbProvider = File.Exists(pdbPath) ? MetadataReaderProvider.FromPortablePdbStream(File.OpenRead(pdbPath)) : null;
      var pdb = pdbProvider?.GetMetadataReader();

      string? FileOf(MethodDefinitionHandle method)
      {
         if(pdb == null) return null;
         var document = pdb.GetMethodDebugInformation(method).Document;
         if(document.IsNil) return null;
         var path = pdb.GetString(pdb.GetDocument(document).Name);
         return Path.GetRelativePath(compzeRoot, path).Replace('\\', '/');
      }

      foreach(var typeHandle in reader.TypeDefinitions)
      {
         var type = reader.GetTypeDefinition(typeHandle);
         if(!IsPubliclyVisible(reader, type) || reader.GetString(type.Name).StartsWith('<')) continue;
         var typeName = TypeName(reader, type);
         var fullTypeName = NamespaceOf(reader, type) is { Length: > 0 } ns ? ns + "." + typeName : typeName;
         var kind = KindOf(reader, type);
         var typeFiles = type.GetMethods().Select(FileOf).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);

         PublicApiItem Item(string memberKind, string memberName, IEnumerable<string?> files) => new()
         {
            Library = library, FullTypeName = fullTypeName, TypeName = typeName, TypeKind = kind, MemberKind = memberKind, MemberName = memberName,
            DeclaringFiles = files.OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase)
         };

         items.Add(Item("type", "", typeFiles));
         if(kind is "enum" or "delegate") continue;
         var isAnAwaiter = type.GetMethods().Any(it => reader.GetString(reader.GetMethodDefinition(it).Name) == "GetResult");

         foreach(var methodHandle in type.GetMethods())
         {
            var method = reader.GetMethodDefinition(methodHandle);
            var name = reader.GetString(method.Name);
            if(!IsVisible(method.Attributes) || (method.Attributes & MethodAttributes.SpecialName) != 0 || name.Contains('<') || name.Contains('.')) continue;
            if(IsOverride(method.Attributes)) continue;
            var memberName = MemberNameOf(name);
            if(NamesTheRuntimeOrCompilerCall.Contains(memberName) || isAnAwaiter && AwaiterPattern.Contains(memberName)) continue;
            items.Add(Item(memberName == name ? "method" : "property", memberName, [FileOf(methodHandle)]));
         }
         foreach(var propertyHandle in type.GetProperties())
         {
            var property = reader.GetPropertyDefinition(propertyHandle);
            var accessors = property.GetAccessors();
            var accessor = accessors.Getter.IsNil ? accessors.Setter : accessors.Getter;
            var name = reader.GetString(property.Name);
            if(accessor.IsNil || name.Contains('.') || NamesTheRuntimeOrCompilerCall.Contains(name)) continue;
            var attributes = reader.GetMethodDefinition(accessor).Attributes;
            if(!IsVisible(attributes) || IsOverride(attributes)) continue;
            items.Add(Item("property", name, [FileOf(accessor)]));
         }
         foreach(var fieldHandle in type.GetFields())
         {
            var field = reader.GetFieldDefinition(fieldHandle);
            var access = field.Attributes & FieldAttributes.FieldAccessMask;
            if(access is not (FieldAttributes.Public or FieldAttributes.Family or FieldAttributes.FamORAssem) || (field.Attributes & FieldAttributes.SpecialName) != 0) continue;
            items.Add(Item("field", reader.GetString(field.Name), typeFiles));
         }
         foreach(var eventHandle in type.GetEvents())
         {
            var @event = reader.GetEventDefinition(eventHandle);
            var adder = @event.GetAccessors().Adder;
            if(adder.IsNil || !IsVisible(reader.GetMethodDefinition(adder).Attributes)) continue;
            items.Add(Item("event", reader.GetString(@event.Name), [FileOf(adder)]));
         }
      }
      return items;
   }

   static bool IsVisible(MethodAttributes attributes) => (attributes & MethodAttributes.MemberAccessMask) is MethodAttributes.Public or MethodAttributes.Family or MethodAttributes.FamORAssem;

   ///<summary>An override is called through the member it overrides, so its own name says nothing of its use.</summary>
   static bool IsOverride(MethodAttributes attributes) => (attributes & MethodAttributes.Virtual) != 0 && (attributes & MethodAttributes.NewSlot) == 0;

   static bool IsPubliclyVisible(MetadataReader reader, TypeDefinition type) => (type.Attributes & TypeAttributes.VisibilityMask) switch
   {
      TypeAttributes.Public => true,
      TypeAttributes.NestedPublic or TypeAttributes.NestedFamily or TypeAttributes.NestedFamORAssem => IsPubliclyVisible(reader, reader.GetTypeDefinition(type.GetDeclaringType())),
      _ => false
   };

   static string TypeName(MetadataReader reader, TypeDefinition type)
   {
      var name = WithoutArity(reader.GetString(type.Name));
      var declaring = type.GetDeclaringType();
      return declaring.IsNil ? name : TypeName(reader, reader.GetTypeDefinition(declaring)) + "." + name;
   }

   static string NamespaceOf(MetadataReader reader, TypeDefinition type)
   {
      var declaring = type.GetDeclaringType();
      return declaring.IsNil ? reader.GetString(type.Namespace) : NamespaceOf(reader, reader.GetTypeDefinition(declaring));
   }

   static string KindOf(MetadataReader reader, TypeDefinition type)
   {
      if((type.Attributes & TypeAttributes.Interface) != 0) return "interface";
      var baseName = type.BaseType.Kind == HandleKind.TypeReference ? reader.GetString(reader.GetTypeReference((TypeReferenceHandle)type.BaseType).Name) : "";
      return baseName switch
      {
         "Enum" => "enum",
         "ValueType" => "struct",
         "MulticastDelegate" => "delegate",
         _ => (type.Attributes & (TypeAttributes.Abstract | TypeAttributes.Sealed)) == (TypeAttributes.Abstract | TypeAttributes.Sealed) ? "static class" : "class"
      };
   }
}

///<summary>The Compze checkout: its built libraries in src, their public API, what each references of the others, and its tracked source.</summary>
sealed class CompzeCheckout
{
   public string Root { get; }
   public string Head { get; }
   public TrackedSource Source { get; }
   ///<summary>Each library under src that has been built, by its project's name, with its assembly.</summary>
   public IReadOnlyDictionary<string, string> LibraryAssemblies { get; }
   ///<summary>The libraries whose public API is reported: all of them, or those -Projects names.</summary>
   public IReadOnlyList<string> ReportedLibraries { get; }
   public IReadOnlyList<PublicApiItem> PublicApi { get; }
   public IReadOnlyDictionary<string, CompzeReferences> ReferencesByLibrary { get; }

   public CompzeCheckout(string root, IReadOnlyList<string> projectPatterns)
   {
      Root = root;
      Head = Git.ShortHead(root);
      Source = new TrackedSource(root);
      LibraryAssemblies = Directory.GetDirectories(Path.Combine(root, "src"))
                                   .Select(folder => (library: Path.GetFileName(folder), assembly: NewestAssembly(folder)))
                                   .Where(it => it.assembly != null)
                                   .ToDictionary(it => it.library, it => it.assembly!, StringComparer.OrdinalIgnoreCase);
      ReportedLibraries = LibraryAssemblies.Keys.Where(library => projectPatterns.Count == 0 || projectPatterns.Any(pattern => Matches(library, pattern))).Order().ToList();
      PublicApi = ReportedLibraries.SelectMany(library => PublicSurface.Of(library, LibraryAssemblies[library], root)).ToList();
      ReferencesByLibrary = LibraryAssemblies.ToDictionary(it => it.Key, it => new CompzeReferences(it.Value), StringComparer.OrdinalIgnoreCase);
   }

   static string? NewestAssembly(string projectFolder)
   {
      var name = Path.GetFileName(projectFolder);
      if(!File.Exists(Path.Combine(projectFolder, name + ".csproj"))) return null;
      var bin = Path.Combine(projectFolder, "bin");
      return Directory.Exists(bin)
                ? new DirectoryInfo(bin).EnumerateFiles(name + ".dll", SearchOption.AllDirectories).OrderByDescending(it => it.LastWriteTimeUtc).FirstOrDefault()?.FullName
                : null;
   }

   static bool Matches(string name, string wildcard) => Regex.IsMatch(name, "^" + Regex.Escape(wildcard).Replace(@"\*", ".*").Replace(@"\?", ".") + "$", RegexOptions.IgnoreCase);

   ///<summary>Where in the checkout a tracked file is: a library's source, a library's published documentation, or a test project.</summary>
   public static (string area, string project) AreaOf(string relativePath)
   {
      var parts = relativePath.Split('/');
      if(parts.Length < 3) return ("other", "");
      if(parts[0] == "src") return parts[1] == "Websites" || parts.Contains("_docs") ? ("docs", parts[1]) : ("src", parts[1]);
      return parts[0] == "test" ? ("test", parts[1]) : ("other", "");
   }

   ///<summary>
   /// A library for tests: Compze's own test projects are among its real users, as asserting with Compze.Must in a test is,
   /// so a use by one counts.
   ///</summary>
   public static bool IsTestingLibrary(string library)
      => library.EndsWith(".Testing", StringComparison.Ordinal) || library == "Compze.Must" || library.StartsWith("Compze.xUnit", StringComparison.Ordinal);
}

///<summary>A repository that may use Compze's packages: its tracked source, and the newest build of each project it tracks.</summary>
sealed class ConsumerRepository
{
   static readonly Regex CompzeReference = new("Include=\"[^\"]*Compze\\.", RegexOptions.Compiled);
   static readonly Regex AssemblyName = new("<AssemblyName>([^<$]+)</AssemblyName>", RegexOptions.Compiled);

   public string Path { get; }
   public string Name { get; }
   public bool ReferencesCompze { get; }
   public TrackedSource? Source { get; }
   public List<(string project, DateTime built, CompzeReferences references)> BuiltProjects { get; } = [];
   public List<string> ProjectsWithoutABuild { get; } = [];

   public ConsumerRepository(string path)
   {
      Path = path;
      Name = System.IO.Path.GetFileName(path);
      var projectFiles = Git.TrackedFiles(path, "*.csproj", "*.props", "*.targets").Select(it => System.IO.Path.Combine(path, it)).Where(File.Exists).ToList();
      ReferencesCompze = projectFiles.Any(file => CompzeReference.IsMatch(File.ReadAllText(file)));
      if(!ReferencesCompze) return;
      Source = new TrackedSource(path);
      foreach(var projectFile in projectFiles.Where(it => it.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)))
      {
         var match = AssemblyName.Match(File.ReadAllText(projectFile));
         var assemblyName = match.Success ? match.Groups[1].Value : System.IO.Path.GetFileNameWithoutExtension(projectFile);
         var bin = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(projectFile)!, "bin");
         var newest = Directory.Exists(bin)
                         ? new DirectoryInfo(bin).EnumerateFiles(assemblyName + ".dll", SearchOption.AllDirectories).Where(it => it.Length > 0).MaxBy(it => it.LastWriteTimeUtc)
                         : null;
         var project = System.IO.Path.GetRelativePath(path, projectFile).Replace('\\', '/');
         if(newest == null) ProjectsWithoutABuild.Add(project);
         else BuiltProjects.Add((project, newest.LastWriteTime, new CompzeReferences(newest.FullName)));
      }
   }

   ///<summary>Whether a compiled project of this repository references the item: exact, but only as current as the builds.</summary>
   public bool CompiledReferenceTo(PublicApiItem item)
      => BuiltProjects.Any(it => item.IsType ? it.references.ReferencesType(item.Library, item.FullTypeName) : it.references.ReferencesMember(item.Library, item.FullTypeName, item.MemberName));

   ///<summary>Whether the item's name occurs in this repository's source: current, but another type's member of the same name counts too.</summary>
   public bool MentionsInSource(PublicApiItem item) => Source!.FilesMentioning(item.SpelledName).Count > 0;
}

///<summary>Where one public type or member is used.</summary>
sealed class Usage
{
   public required PublicApiItem Item { get; init; }
   public required List<string> CompzeLibraries { get; init; }
   public required int FilesInItsOwnLibrary { get; init; }
   public required List<string> CompzeTestProjects { get; init; }
   public required List<string> PublishedDocs { get; init; }
   public required List<string> RepositoriesByCompiledReference { get; init; }
   public required List<string> RepositoriesBySourceOnly { get; init; }

   public int RepositoryCount => RepositoriesByCompiledReference.Count + RepositoriesBySourceOnly.Count;
   public string Users => string.Join(", ", RepositoriesByCompiledReference.Concat(RepositoriesBySourceOnly.Select(it => "~" + it)));
}

sealed class UsageReport
{
   readonly CompzeCheckout _compze;
   readonly List<ConsumerRepository> _consumers;
   readonly List<ConsumerRepository> _notConsumers;
   readonly int _maxUsers;
   readonly List<Usage> _usages;

   public UsageReport(CompzeCheckout compze, List<ConsumerRepository> consumers, List<ConsumerRepository> notConsumers, int maxUsers)
   {
      _compze = compze;
      _consumers = consumers;
      _notConsumers = notConsumers;
      _maxUsers = maxUsers;
      _usages = compze.PublicApi.GroupBy(it => (it.Library, it.FullTypeName, it.MemberKind == "type", it.MemberName))
                      .Select(group => UsageOf(Merged(group.ToList())))
                      .ToList();
   }

   ///<summary>Overloads, and a property with an accessor read as a method, are one item: a use of either is a use of the name.</summary>
   static PublicApiItem Merged(List<PublicApiItem> overloads)
   {
      var first = overloads[0];
      return new PublicApiItem
      {
         Library = first.Library, FullTypeName = first.FullTypeName, TypeName = first.TypeName, TypeKind = first.TypeKind, MemberKind = first.MemberKind,
         MemberName = first.MemberName, DeclaringFiles = overloads.SelectMany(it => it.DeclaringFiles).ToHashSet(StringComparer.OrdinalIgnoreCase)
      };
   }

   Usage UsageOf(PublicApiItem item)
   {
      var compzeLibraries = _compze.ReferencesByLibrary
                                   .Where(it => !it.Key.Equals(item.Library, StringComparison.OrdinalIgnoreCase))
                                   .Where(it => item.IsType ? it.Value.ReferencesType(item.Library, item.FullTypeName) : it.Value.ReferencesMember(item.Library, item.FullTypeName, item.MemberName))
                                   .Select(it => it.Key).Order().ToList();
      var typeFiles = _compze.PublicApi.Where(it => it.IsType && it.Library == item.Library && it.FullTypeName == item.FullTypeName).SelectMany(it => it.DeclaringFiles);
      var ownFiles = item.DeclaringFiles.Concat(typeFiles).ToHashSet(StringComparer.OrdinalIgnoreCase);
      var areas = _compze.Source.FilesMentioning(item.SpelledName).Select(file => (file, area: CompzeCheckout.AreaOf(file))).ToList();
      var byCompiledReference = _consumers.Where(it => it.CompiledReferenceTo(item)).Select(it => it.Name).ToList();
      return new Usage
      {
         Item = item,
         CompzeLibraries = compzeLibraries,
         FilesInItsOwnLibrary = areas.Count(it => it.area == ("src", item.Library) && !ownFiles.Contains(it.file) && !DeclaresTheType(it.file, item)),
         CompzeTestProjects = areas.Where(it => it.area.area == "test").Select(it => it.area.project).Distinct().Order().ToList(),
         PublishedDocs = areas.Where(it => it.area.area == "docs").Select(it => it.area.project).Distinct().Order().ToList(),
         RepositoriesByCompiledReference = byCompiledReference,
         RepositoriesBySourceOnly = _consumers.Where(it => !byCompiledReference.Contains(it.Name) && it.MentionsInSource(item)).Select(it => it.Name).ToList()
      };
   }

   ///<summary>A type's declaring files are what its PDB names, which an interface without method bodies, or an enum, leaves empty: then its declaration says.</summary>
   bool DeclaresTheType(string relativePath, PublicApiItem item)
      => item.IsType && Regex.IsMatch(File.ReadAllText(Path.Combine(_compze.Root, relativePath)), $@"\b(class|interface|struct|enum|record|delegate\s[^(]*)\s+{Regex.Escape(item.SpelledName)}\b");

   bool IsCandidate(Usage usage)
   {
      if(usage.CompzeLibraries.Count > 0 || usage.RepositoryCount > _maxUsers) return false;
      if(!CompzeCheckout.IsTestingLibrary(usage.Item.Library)) return true;
      return !usage.CompzeTestProjects.Any(project => !project.StartsWith(usage.Item.Library, StringComparison.OrdinalIgnoreCase));
   }

   ///<summary>
   /// A type that is listed stands for its members, which aren't listed too. A static class is the exception: a call to its
   /// extension methods doesn't spell its name, so only its members are listed.
   ///</summary>
   List<Usage> Listed()
   {
      var candidates = _usages.Where(IsCandidate).ToList();
      var listedTypes = candidates.Where(it => it.Item.IsType && !it.Item.IsStaticClass).Select(it => (it.Item.Library, it.Item.FullTypeName)).ToHashSet();
      return candidates.Where(it => it.Item.IsType ? !it.Item.IsStaticClass : !listedTypes.Contains((it.Item.Library, it.Item.FullTypeName))).ToList();
   }

   public string Markdown()
   {
      var text = new StringBuilder();
      text.AppendLine($"# Who uses Compze's public API, at {_compze.Head}");
      text.AppendLine();
      text.AppendLine($"{_compze.PublicApi.Count(it => it.IsType)} public types and {_compze.PublicApi.Count(it => !it.IsType)} public members in {_compze.ReportedLibraries.Count} libraries.");
      text.AppendLine();
      text.AppendLine("## The repositories searched");
      text.AppendLine();
      foreach(var consumer in _consumers)
      {
         var builds = consumer.BuiltProjects.Count == 0 ? "no builds" : $"built {consumer.BuiltProjects.Min(it => it.built):yyyy-MM-dd} to {consumer.BuiltProjects.Max(it => it.built):yyyy-MM-dd}";
         text.AppendLine($"- **{consumer.Name}** ({consumer.Path}): {consumer.BuiltProjects.Count + consumer.ProjectsWithoutABuild.Count} projects, {consumer.BuiltProjects.Count} of them built, {builds}.");
      }
      foreach(var other in _notConsumers) text.AppendLine($"- **{other.Name}** ({other.Path}): references no Compze package; not searched.");
      text.AppendLine();
      text.AppendLine("## Who uses each library");
      text.AppendLine();
      text.AppendLine("| Library | Compze libraries that reference it | Repositories whose builds reference it | Repositories that name one of its types in source only |");
      text.AppendLine("|---|---|---|---|");
      foreach(var library in _compze.ReportedLibraries)
      {
         var usages = _usages.Where(it => it.Item.Library == library).ToList();
         var libraries = usages.SelectMany(it => it.CompzeLibraries).Distinct().Count();
         var compiled = usages.SelectMany(it => it.RepositoriesByCompiledReference).Distinct().Order().ToList();
         var sourceOnly = usages.Where(it => it.Item.IsType).SelectMany(it => it.RepositoriesBySourceOnly).Distinct().Except(compiled).Order().ToList();
         text.AppendLine($"| {library} | {libraries} | {string.Join(", ", compiled)} | {string.Join(", ", sourceOnly)} |");
      }
      text.AppendLine();
      text.AppendLine($"## What no other Compze library references, and at most {_maxUsers} of the repositories use");
      text.AppendLine();
      text.AppendLine("- **Users:** a repository whose builds reference it, exactly; `~` marks one where only its name occurs in source,");
      text.AppendLine("  which another type's member of the same name also makes. A listed type stands for its members.");
      text.AppendLine("- **In its library:** the files of its own library, besides those that declare it, in which its name occurs.");
      text.AppendLine("- **Constants** are inlined by the compiler, so no build references one: their users show only as `~`.");
      foreach(var library in Listed().GroupBy(it => it.Item.Library).OrderBy(it => it.Key))
      {
         text.AppendLine();
         text.AppendLine($"### {library.Key}");
         text.AppendLine();
         text.AppendLine("| Type or member | Kind | In its library | Compze's tests | Published docs | Users |");
         text.AppendLine("|---|---|---|---|---|---|");
         foreach(var usage in library.OrderBy(it => it.RepositoryCount).ThenBy(it => it.Item.DisplayName, StringComparer.Ordinal))
         {
            var kind = usage.Item.IsType ? usage.Item.TypeKind : usage.Item.MemberKind;
            text.AppendLine($"| `{usage.Item.DisplayName}` | {kind} | {usage.FilesInItsOwnLibrary} | {usage.CompzeTestProjects.Count} | {(usage.PublishedDocs.Count > 0 ? "yes" : "")} | {usage.Users} |");
         }
      }
      return text.ToString();
   }

   public string Tsv()
   {
      var text = new StringBuilder();
      text.AppendLine(string.Join('\t', "library", "type", "typeKind", "memberKind", "member", "compzeLibraries", "filesInItsOwnLibrary", "compzeTestProjects", "publishedDocs", "repositoriesByCompiledReference", "repositoriesBySourceOnly", "listed"));
      var listed = Listed().ToHashSet();
      foreach(var usage in _usages)
         text.AppendLine(string.Join('\t', usage.Item.Library, usage.Item.FullTypeName, usage.Item.TypeKind, usage.Item.MemberKind, usage.Item.MemberName, string.Join(' ', usage.CompzeLibraries),
                                     usage.FilesInItsOwnLibrary, string.Join(' ', usage.CompzeTestProjects), string.Join(' ', usage.PublishedDocs),
                                     string.Join(' ', usage.RepositoriesByCompiledReference), string.Join(' ', usage.RepositoriesBySourceOnly), listed.Contains(usage)));
      return text.ToString();
   }
}
