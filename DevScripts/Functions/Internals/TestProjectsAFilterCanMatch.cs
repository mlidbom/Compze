#:property Nullable=enable
#:property NuGetAuditMode=direct
#:property PublishAot=false

// Determines for C-Test which of a solution's projects can hold a test that a dotnet test filter matches, so that a run with a
// filter starts the test hosts of those projects alone, where dotnet test on the whole solution starts one for every test
// project. Run with dotnet run --file:
//
//   TestProjectsAFilterCanMatch.cs match <solution> <filter>
//     Writes JSON: the built projects of the solution that can hold a test the filter matches, each by its path as the
//     solution gives it, with why it runs, or, when it can't read the filter, every built project and why; and the names of
//     the test projects the solution builds that aren't built.
//   TestProjectsAFilterCanMatch.cs check <folder>
//     Checks what match rests on against the tests that ran, by the TRX files in the folder, such as those C-Test
//     -KeepResultsIn stores: that each test's name is among those it reads in the test's assembly. Writes those that aren't,
//     and exits 1 if there are any. Run it after an upgrade of xUnit, or of the VSTest adapter.
//
// It errs on the side of running: a project it wrongly leaves out would hide its tests, while one it wrongly includes only
// costs a test host that runs no test. A project that isn't built is left out: C-Test's dotnet test doesn't build, so its
// tests can't run, and C-Test lists it instead.

using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;

switch(args[0])
{
   case "match":
      Console.Out.Write(JsonSerializer.Serialize(TestProjectsAFilterCanMatch.Of(Path.GetFullPath(args[1]), args[2])));
      return 0;
   case "check":
      var testsWithNamesItDoesNotRead = TestsThatRan.In(args[1]).WithNamesItDoesNotRead();
      foreach(var test in testsWithNamesItDoesNotRead) Console.Out.WriteLine(test);
      return testsWithNamesItDoesNotRead.Count == 0 ? 0 : 1;
   default:
      Console.Error.WriteLine($"Unknown command {args[0]}: give match or check.");
      return 2;
}

/// <summary>The tests that ran, by the TRX files a test run left: for each, its fully qualified name and its assembly.</summary>
class TestsThatRan
{
   static readonly XNamespace TrxNamespace = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010";
   readonly IReadOnlyList<(string FullyQualifiedName, string Assembly)> _tests;

   TestsThatRan(IReadOnlyList<(string FullyQualifiedName, string Assembly)> tests) => _tests = tests;

   /// <summary>The tests of the TRX files in the folder and its subfolders. A TRX file gives each test's class and method,
   /// which VSTest split its fully qualified name into at the last dot, and the path of its assembly.</summary>
   public static TestsThatRan In(string folder) =>
      new(Directory.EnumerateFiles(folder, "*.trx", SearchOption.AllDirectories)
                   .SelectMany(file => XDocument.Load(file).Descendants(TrxNamespace + "TestMethod"))
                   .Select(method => ($"{method.Attribute("className")!.Value}.{method.Attribute("name")!.Value}", method.Attribute("codeBase")!.Value))
                   .Distinct()
                   .ToList());

   /// <summary>Each test whose name isn't among those match reads in its assembly, or whose assembly isn't there to read.</summary>
   public IReadOnlyList<string> WithNamesItDoesNotRead() =>
      _tests.GroupBy(test => test.Assembly, StringComparer.OrdinalIgnoreCase)
            .AsParallel()
            .SelectMany(testsOfAnAssembly => WithNamesItDoesNotRead(testsOfAnAssembly.Key, testsOfAnAssembly.Select(test => test.FullyQualifiedName).ToList()))
            .Order(StringComparer.Ordinal)
            .ToList();

   static IEnumerable<string> WithNamesItDoesNotRead(string assemblyFile, IReadOnlyList<string> fullyQualifiedNames)
   {
      if(!File.Exists(assemblyFile)) return [$"{assemblyFile} isn't there to read"];
      using var outputFolder = new OutputFolder(Path.GetDirectoryName(assemblyFile)!);
      var assembly = outputFolder.Assembly(Path.GetFileNameWithoutExtension(assemblyFile))!;
      var namesItReads = assembly.TestNamesItCanHold().ToHashSet(StringComparer.Ordinal);
      return fullyQualifiedNames.Where(name => !namesItReads.Contains(name)).Select(name => $"{name}, in {assemblyFile}").ToList();
   }
}

/// <summary>The built projects of a solution that can hold a test a filter matches, with why each runs, or every built
/// project, and why, when the filter can't be read; and the test projects the solution builds that aren't built, whose
/// tests can't run.</summary>
class TestProjectsAFilterCanMatch
{
   TestProjectsAFilterCanMatch(string? whyEveryBuiltProjectRuns, IReadOnlyList<ProjectThatRuns> projects, IReadOnlyList<string> namesOfTheTestProjectsNotBuilt)
   {
      WhyEveryBuiltProjectRuns = whyEveryBuiltProjectRuns;
      Projects = projects;
      NamesOfTheTestProjectsNotBuilt = namesOfTheTestProjectsNotBuilt;
   }

   public string? WhyEveryBuiltProjectRuns { get; }
   public IReadOnlyList<ProjectThatRuns> Projects { get; }
   public IReadOnlyList<string> NamesOfTheTestProjectsNotBuilt { get; }

   public static TestProjectsAFilterCanMatch Of(string solution, string filterText)
   {
      var projectsTheSolutionBuilds = SolutionProject.AllIn(solution).Where(project => project.TheSolutionBuildsIt).ToList();
      var builtProjects = projectsTheSolutionBuilds.Where(project => !project.IsNotBuilt()).ToList();
      var namesOfTheTestProjectsNotBuilt = projectsTheSolutionBuilds.Where(project => project.IsInATestFolder && project.IsNotBuilt())
                                                                    .Select(project => project.Name)
                                                                    .Order(StringComparer.Ordinal)
                                                                    .ToList();

      TestFilter filter;
      try
      {
         filter = TestFilter.Parse(filterText);
      }
      catch(UnreadableFilterException exception)
      {
         var whyEveryBuiltProjectRuns = $"it can't read the filter: {exception.Message}";
         return new TestProjectsAFilterCanMatch(whyEveryBuiltProjectRuns,
                                                builtProjects.Select(project => project.ThatRuns(whyEveryBuiltProjectRuns))
                                                             .OrderBy(it => it.Name, StringComparer.Ordinal)
                                                             .ToList(),
                                                namesOfTheTestProjectsNotBuilt);
      }

      var projects = builtProjects.AsParallel()
                                  .Select(project => (Project: project, WhyItRuns: project.WhyItRuns(filter)))
                                  .Where(it => it.WhyItRuns is not null)
                                  .Select(it => it.Project.ThatRuns(it.WhyItRuns!))
                                  .OrderBy(it => it.Name, StringComparer.Ordinal)
                                  .ToList();
      return new TestProjectsAFilterCanMatch(whyEveryBuiltProjectRuns: null, projects, namesOfTheTestProjectsNotBuilt);
   }
}

/// <summary>A project that runs under the filter: its path as the solution gives it, its name, and why it runs.</summary>
class ProjectThatRuns
{
   public ProjectThatRuns(string path, string name, string whyItRuns)
   {
      Path = path;
      Name = name;
      WhyItRuns = whyItRuns;
   }

   public string Path { get; }
   public string Name { get; }
   public string WhyItRuns { get; }
}

/// <summary>A project of the solution, by its path as the solution gives it, relative to the solution's folder.</summary>
class SolutionProject
{
   readonly string _solutionFolder;

   SolutionProject(string solutionFolder, string pathInSolution, bool theSolutionBuildsIt)
   {
      _solutionFolder = solutionFolder;
      PathInSolution = pathInSolution;
      TheSolutionBuildsIt = theSolutionBuildsIt;
   }

   /// <summary>The projects the solution file lists, in the .slnx format: a Project element for each, with its Path.</summary>
   public static IReadOnlyList<SolutionProject> AllIn(string solution) =>
      XDocument.Load(solution)
               .Descendants("Project")
               .Select(project => new SolutionProject(Path.GetDirectoryName(solution)!, project.Attribute("Path")!.Value, TheSolutionBuilds(project)))
               .ToList();

   /// <summary>Whether the solution builds the project: not when a Build element of it says Project="false" in every
   /// configuration of the solution, as for a project that only shows files in the IDE.</summary>
   static bool TheSolutionBuilds(XElement project) =>
      !project.Elements("Build").Any(build => build.Attribute("Solution") is null
                                           && string.Equals(build.Attribute("Project")?.Value, "false", StringComparison.OrdinalIgnoreCase));

   public string PathInSolution { get; }
   public string Name => Path.GetFileNameWithoutExtension(PathInSolution);
   public bool TheSolutionBuildsIt { get; }

   /// <summary>Whether it is in a folder named test, where Compze's test projects reside: test/&lt;project name&gt;/, and
   /// samples/AccountManagement/test/&lt;project name&gt;/ for the sample's. Only MSBuild can determine which projects contain tests.
   /// The folder identifies unbuilt test projects to report as not run.</summary>
   public bool IsInATestFolder => PathInSolution.Split('/', '\\').SkipLast(1).Any(folder => folder.Equals("test", StringComparison.OrdinalIgnoreCase));

   string ProjectFile => Path.GetFullPath(Path.Combine(_solutionFolder, PathInSolution));
   string ProjectFolder => Path.GetDirectoryName(ProjectFile)!;

   public ProjectThatRuns ThatRuns(string whyItRuns) => new(PathInSolution, Name, whyItRuns);

   /// <summary>Whether it has no built assembly where the dotnet test of C-Test runs it, which doesn't build: its tests can't
   /// run. One whose project file sets its assembly name may be built under that name, which only MSBuild can evaluate, so
   /// it isn't counted as not built.</summary>
   public bool IsNotBuilt() => !SetsItsOwnAssemblyName() && BuiltAssemblies().Count == 0;

   /// <summary>Why the project runs: it can hold a test the filter matches, or this cannot be determined without running it.
   /// Null when it can hold no such test. Only for a project that isn't <see cref="IsNotBuilt"/>.</summary>
   public string? WhyItRuns(TestFilter filter)
   {
      if(SetsItsOwnAssemblyName()) return "its project file sets its assembly name, which only MSBuild can evaluate";

      var bestMatch = Match.No;
      foreach(var builtAssembly in BuiltAssemblies())
      {
         using var outputFolder = new OutputFolder(Path.GetDirectoryName(builtAssembly)!);
         var assembly = outputFolder.Assembly(Path.GetFileNameWithoutExtension(builtAssembly))!;
         try
         {
            foreach(var testName in assembly.TestNamesItCanHold())
            {
               var match = filter.MatchOf(testName);
               if(match == Match.Yes) return $"the filter matches {testName}";
               if(match > bestMatch) bestMatch = match;
            }
         }
         catch(BaseClassNotFoundException exception)
         {
            return exception.Message;
         }
      }
      return bestMatch == Match.Maybe ? "the filter tests what a test's name doesn't indicate, such as its traits" : null;
   }

   bool SetsItsOwnAssemblyName() => XDocument.Load(ProjectFile).Descendants().Any(element => element.Name.LocalName == "AssemblyName");

   /// <summary>The assembly it builds for each target framework, where the dotnet test of C-Test runs it:
   /// bin/Debug/&lt;target framework&gt;/&lt;project name&gt;.dll.</summary>
   IReadOnlyList<string> BuiltAssemblies()
   {
      var debugFolder = Path.Combine(ProjectFolder, "bin", "Debug");
      //bug: Every target framework's folder counts, also one an earlier target framework left behind. With -NoBuild in a
      //   checkout last built before the projects changed target framework, a project whose only assembly is in the stale
      //   folder counts as built and runs, and dotnet test --no-build, which looks in the current target framework's
      //   folder, fails the run on its missing assembly. Get-BuiltOutputFolder.ps1 passes over such a folder by taking the
      //   one written last; the current target framework, which MSBuild evaluates, would identify the correct folder.
      return Directory.Exists(debugFolder)
                ? Directory.GetDirectories(debugFolder)
                           .Select(targetFrameworkFolder => Path.Combine(targetFrameworkFolder, $"{Name}.dll"))
                           .Where(File.Exists)
                           .ToList()
                : [];
   }
}

/// <summary>The assemblies of one output folder, read for their metadata: a test assembly, and those beside it that hold the
/// classes its test classes derive from.</summary>
sealed class OutputFolder : IDisposable
{
   readonly string _path;
   readonly Dictionary<string, AssemblyInOutputFolder?> _assemblies = new(StringComparer.OrdinalIgnoreCase);

   public OutputFolder(string path) => _path = path;

   /// <summary>The assembly of this name in the folder, or null when it isn't there. A test project's output folder holds
   /// every assembly its tests load but those of .NET's shared frameworks, so an assembly that isn't there is one of .NET's
   /// own, whose classes declare no test methods.</summary>
   public AssemblyInOutputFolder? Assembly(string name)
   {
      if(!_assemblies.TryGetValue(name, out var assembly))
      {
         var file = Path.Combine(_path, $"{name}.dll");
         _assemblies[name] = assembly = File.Exists(file) ? new AssemblyInOutputFolder(file, this) : null;
      }
      return assembly;
   }

   public void Dispose()
   {
      foreach(var assembly in _assemblies.Values) assembly?.Dispose();
   }
}

/// <summary>An assembly in an output folder, read for its metadata: its classes, their methods, and the classes they derive
/// from.</summary>
sealed class AssemblyInOutputFolder : IDisposable
{
   readonly PEReader _peReader;
   readonly OutputFolder _outputFolder;
   readonly Lazy<Dictionary<(string Namespace, string Name), TypeDefinitionHandle>> _topLevelClasses;
   readonly Dictionary<TypeDefinitionHandle, IReadOnlyList<string>> _methodNamesOfClasses = [];

   public AssemblyInOutputFolder(string file, OutputFolder outputFolder)
   {
      _peReader = new PEReader(File.OpenRead(file));
      _outputFolder = outputFolder;
      Metadata = _peReader.GetMetadataReader();
      _topLevelClasses = new Lazy<Dictionary<(string, string), TypeDefinitionHandle>>(TopLevelClasses);
   }

   MetadataReader Metadata { get; }

   public void Dispose() => _peReader.Dispose();

   /// <summary>The fully qualified name of every test it can hold, and more: for each class it declares, each method the class
   /// declares or inherits, as &lt;class&gt;.&lt;method&gt;.</summary>
   /// <remarks>xUnit names a test by its class's full name and its method's name, with a + between a nested class and the
   /// class it is nested in, as .NET's Type.FullName does: Compze.Tests.Given_a_thing+when_it_moves.it_moved. Each name is
   /// also given with a . in place of each such +, in case a test is named so.<br/>
   /// <br/>
   /// Every class counts, and every method, of any kind and accessibility: a name that names no test only costs a test host
   /// that runs no test, while a test whose name were left out could be hidden.</remarks>
   public IEnumerable<string> TestNamesItCanHold()
   {
      foreach(var classHandle in Metadata.TypeDefinitions)
      {
         var fullNameWithPluses = FullNameOf(classHandle);
         var fullNameWithDots = fullNameWithPluses.Replace('+', '.');
         foreach(var methodName in MethodNamesOf(classHandle))
         {
            yield return $"{fullNameWithPluses}.{methodName}";
            if(fullNameWithDots != fullNameWithPluses) yield return $"{fullNameWithDots}.{methodName}";
         }
      }
   }

   string FullNameOf(TypeDefinitionHandle classHandle)
   {
      var definition = Metadata.GetTypeDefinition(classHandle);
      var name = Metadata.GetString(definition.Name);
      var declaringClass = definition.GetDeclaringType();
      if(!declaringClass.IsNil) return $"{FullNameOf(declaringClass)}+{name}";
      var @namespace = Metadata.GetString(definition.Namespace);
      return @namespace.Length == 0 ? name : $"{@namespace}.{name}";
   }

   /// <summary>The names of the methods the class declares, and those it inherits from the classes it derives from, in this
   /// output folder.</summary>
   IReadOnlyList<string> MethodNamesOf(TypeDefinitionHandle classHandle)
   {
      if(!_methodNamesOfClasses.TryGetValue(classHandle, out var methodNames))
      {
         var definition = Metadata.GetTypeDefinition(classHandle);
         var declared = definition.GetMethods().Select(method => Metadata.GetString(Metadata.GetMethodDefinition(method).Name));
         var inherited = ClassIn(definition.BaseType) is { } baseClass ? baseClass.Assembly.MethodNamesOf(baseClass.Class) : [];
         _methodNamesOfClasses[classHandle] = methodNames = declared.Concat(inherited).Distinct(StringComparer.Ordinal).ToList();
      }
      return methodNames;
   }

   /// <summary>The class a handle in this assembly's metadata refers to, where it is declared in the output folder. Null for no
   /// class, or a class of .NET's own: see <see cref="OutputFolder.Assembly"/>.</summary>
   (AssemblyInOutputFolder Assembly, TypeDefinitionHandle Class)? ClassIn(EntityHandle handle)
   {
      if(handle.IsNil) return null;
      switch(handle.Kind)
      {
         case HandleKind.TypeDefinition:
            return (this, (TypeDefinitionHandle)handle);
         case HandleKind.TypeSpecification: // A generic class with its type arguments: the generic class is the one that counts.
            var signature = Metadata.GetBlobReader(Metadata.GetTypeSpecification((TypeSpecificationHandle)handle).Signature);
            if(signature.ReadSignatureTypeCode() != SignatureTypeCode.GenericTypeInstance) throw new BaseClassNotFoundException($"a type specification that isn't a generic class's in {Metadata.GetString(Metadata.GetAssemblyDefinition().Name)}");
            signature.ReadSignatureTypeCode();
            return ClassIn(signature.ReadTypeHandle());
         case HandleKind.TypeReference:
            var reference = Metadata.GetTypeReference((TypeReferenceHandle)handle);
            var @namespace = Metadata.GetString(reference.Namespace);
            var name = Metadata.GetString(reference.Name);
            switch(reference.ResolutionScope.Kind)
            {
               case HandleKind.AssemblyReference:
                  var assemblyName = Metadata.GetString(Metadata.GetAssemblyReference((AssemblyReferenceHandle)reference.ResolutionScope).Name);
                  return _outputFolder.Assembly(assemblyName)?.TopLevelClass(@namespace, name);
               case HandleKind.TypeReference:
                  return ClassIn(reference.ResolutionScope) is { } declaringClass ? declaringClass.Assembly.NestedClass(declaringClass.Class, name) : null;
               case HandleKind.ModuleDefinition:
                  return TopLevelClass(@namespace, name);
               default:
                  throw new BaseClassNotFoundException($"{@namespace}.{name} is referred to by a {reference.ResolutionScope.Kind}, which it can't follow");
            }
         default:
            throw new BaseClassNotFoundException($"a base class is given as a {handle.Kind}, which it can't follow");
      }
   }

   /// <summary>The class of this namespace and name, declared in this assembly, or in the one it forwards the class to.</summary>
   (AssemblyInOutputFolder Assembly, TypeDefinitionHandle Class)? TopLevelClass(string @namespace, string name)
   {
      if(_topLevelClasses.Value.TryGetValue((@namespace, name), out var classHandle)) return (this, classHandle);

      foreach(var exportedTypeHandle in Metadata.ExportedTypes)
      {
         var exportedType = Metadata.GetExportedType(exportedTypeHandle);
         if(exportedType.IsForwarder
         && exportedType.Implementation.Kind == HandleKind.AssemblyReference
         && Metadata.GetString(exportedType.Namespace) == @namespace
         && Metadata.GetString(exportedType.Name) == name)
         {
            var assemblyName = Metadata.GetString(Metadata.GetAssemblyReference((AssemblyReferenceHandle)exportedType.Implementation).Name);
            return _outputFolder.Assembly(assemblyName)?.TopLevelClass(@namespace, name);
         }
      }
      throw new BaseClassNotFoundException($"its test classes derive from {@namespace}.{name}, which {Metadata.GetString(Metadata.GetAssemblyDefinition().Name)} doesn't declare");
   }

   (AssemblyInOutputFolder Assembly, TypeDefinitionHandle Class) NestedClass(TypeDefinitionHandle declaringClass, string name)
   {
      foreach(var nestedClass in Metadata.GetTypeDefinition(declaringClass).GetNestedTypes())
         if(Metadata.GetString(Metadata.GetTypeDefinition(nestedClass).Name) == name) return (this, nestedClass);
      throw new BaseClassNotFoundException($"its test classes derive from {FullNameOf(declaringClass)}+{name}, which isn't there");
   }

   Dictionary<(string Namespace, string Name), TypeDefinitionHandle> TopLevelClasses() =>
      Metadata.TypeDefinitions
              .Select(handle => (Handle: handle, Definition: Metadata.GetTypeDefinition(handle)))
              .Where(it => it.Definition.GetDeclaringType().IsNil)
              .ToDictionary(it => (Metadata.GetString(it.Definition.Namespace), Metadata.GetString(it.Definition.Name)), it => it.Handle);
}

/// <summary>A class that a test class derives from can't be found in the output folder, so the methods the test class
/// inherits aren't known.</summary>
class BaseClassNotFoundException(string message) : Exception(message);

/// <summary>Whether a test may match a filter: it can't, it may, or it does.</summary>
/// <remarks>May: the filter tests a property of the test that its name doesn't indicate, such as its display name or its traits.</remarks>
enum Match { No, Maybe, Yes }

/// <summary>A dotnet test filter, as VSTest reads it: conditions on a test's properties, such as
/// FullyQualifiedName~Compze.Tests, joined by &amp; and |, and grouped in parentheses, &amp; binding tighter than |. A
/// condition with no property and operator is a FullyQualifiedName~. A \ makes the character after it plain.</summary>
/// <remarks>It determines whether a test can match from its fully qualified name alone. A condition on any other property, such as
/// DisplayName or a trait, may hold for any test.</remarks>
abstract class TestFilter
{
   /// <summary>Whether a test of this fully qualified name matches the filter, may match it, or can't.</summary>
   public abstract Match MatchOf(string fullyQualifiedName);

   /// <summary>Reads the filter as dotnet test passes it on: as an MSBuild property, whose value MSBuild unescapes, so that
   /// %2c is a comma and %2B a +.</summary>
   public static TestFilter Parse(string filter) => new TestFilterParser(Uri.UnescapeDataString(filter)).Filter();

   /// <summary>Conditions joined by |: a test matches when it matches any of them.</summary>
   internal sealed class AnyOf : TestFilter
   {
      readonly IReadOnlyList<TestFilter> _filters;
      public AnyOf(IReadOnlyList<TestFilter> filters) => _filters = filters;

      public override Match MatchOf(string fullyQualifiedName) => _filters.Select(filter => filter.MatchOf(fullyQualifiedName)).Max();
   }

   /// <summary>Conditions joined by &amp;: a test matches when it matches all of them.</summary>
   internal sealed class AllOf : TestFilter
   {
      readonly IReadOnlyList<TestFilter> _filters;
      public AllOf(IReadOnlyList<TestFilter> filters) => _filters = filters;

      public override Match MatchOf(string fullyQualifiedName) => _filters.Select(filter => filter.MatchOf(fullyQualifiedName)).Min();
   }

   /// <summary>A condition on one property of a test: Property=Value, !=, ~ (contains) or !~, compared ignoring case as VSTest
   /// compares.</summary>
   internal sealed class Condition : TestFilter
   {
      readonly string _property;
      readonly string _operator;
      readonly string _value;

      public Condition(string property, string @operator, string value)
      {
         _property = property;
         _operator = @operator;
         _value = value;
      }

      public override Match MatchOf(string fullyQualifiedName)
      {
         if(!_property.Equals("FullyQualifiedName", StringComparison.OrdinalIgnoreCase)) return Match.Maybe;
         var holds = _operator switch
         {
            "=" => fullyQualifiedName.Equals(_value, StringComparison.OrdinalIgnoreCase),
            "!=" => !fullyQualifiedName.Equals(_value, StringComparison.OrdinalIgnoreCase),
            "~" => fullyQualifiedName.Contains(_value, StringComparison.OrdinalIgnoreCase),
            "!~" => !fullyQualifiedName.Contains(_value, StringComparison.OrdinalIgnoreCase),
            _ => throw new InvalidOperationException($"No operator {_operator}.")
         };
         return holds ? Match.Yes : Match.No;
      }
   }
}

/// <summary>Reads a dotnet test filter into a <see cref="TestFilter"/>, by the grammar VSTest reads it with:
/// filter = all-of ('|' all-of)*; all-of = term ('&amp;' term)*; term = '(' filter ')' | condition.</summary>
class TestFilterParser
{
   const string Operators = "=~!";
   const string Separators = "&|()";
   readonly string _text;
   int _position;

   public TestFilterParser(string text) => _text = text;

   public TestFilter Filter()
   {
      var filter = AnyOf();
      SkipWhiteSpace();
      if(_position < _text.Length) throw new UnreadableFilterException($"a '{_text[_position]}' it didn't expect at {_position}");
      return filter;
   }

   TestFilter AnyOf()
   {
      var filters = new List<TestFilter> { AllOf() };
      while(NextIs('|')) filters.Add(AllOf());
      return filters.Count == 1 ? filters[0] : new TestFilter.AnyOf(filters);
   }

   TestFilter AllOf()
   {
      var filters = new List<TestFilter> { Term() };
      while(NextIs('&')) filters.Add(Term());
      return filters.Count == 1 ? filters[0] : new TestFilter.AllOf(filters);
   }

   TestFilter Term()
   {
      if(!NextIs('(')) return Condition();
      var filter = AnyOf();
      if(!NextIs(')')) throw new UnreadableFilterException($"no ')' to close the group, at {_position}");
      return filter;
   }

   /// <summary>Property, operator and value, such as FullyQualifiedName~Compze.Tests; or a value alone, which VSTest reads as
   /// FullyQualifiedName~value.</summary>
   TestFilter Condition()
   {
      var property = PlainText(stopAt: Separators + Operators);
      if(_position >= _text.Length || Separators.Contains(_text[_position]))
         return property.Length > 0
                   ? new TestFilter.Condition("FullyQualifiedName", "~", property)
                   : throw new UnreadableFilterException($"an empty condition at {_position}");

      var @operator = Operator();
      var value = PlainText(stopAt: Separators + Operators);
      if(property.Length == 0 || value.Length == 0) throw new UnreadableFilterException($"a condition with no property or no value at {_position}");
      if(_position < _text.Length && Operators.Contains(_text[_position])) throw new UnreadableFilterException($"a second operator at {_position}");
      return new TestFilter.Condition(property, @operator, value);
   }

   string Operator()
   {
      foreach(var @operator in new[] { "!=", "!~", "=", "~" })
         if(string.CompareOrdinal(_text, _position, @operator, 0, @operator.Length) == 0)
         {
            _position += @operator.Length;
            return @operator;
         }
      throw new UnreadableFilterException($"a '{_text[_position]}' that begins no operator at {_position}");
   }

   /// <summary>The text up to the next of these characters that no \ makes plain, without the \s, and trimmed as VSTest trims.</summary>
   string PlainText(string stopAt)
   {
      var plainText = new StringBuilder();
      while(_position < _text.Length && !stopAt.Contains(_text[_position]))
      {
         if(_text[_position] == '\\')
         {
            if(++_position == _text.Length) throw new UnreadableFilterException("a \\ at its end");
         }
         plainText.Append(_text[_position++]);
      }
      return plainText.ToString().Trim();
   }

   bool NextIs(char character)
   {
      SkipWhiteSpace();
      if(_position < _text.Length && _text[_position] == character)
      {
         _position++;
         return true;
      }
      return false;
   }

   void SkipWhiteSpace()
   {
      while(_position < _text.Length && char.IsWhiteSpace(_text[_position])) _position++;
   }
}

/// <summary>The filter can't be read by the grammar <see cref="TestFilterParser"/> knows: dotnet test then reads it, and runs
/// every project, or says what is wrong with it.</summary>
class UnreadableFilterException(string message) : Exception(message);
