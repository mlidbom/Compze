#:property Nullable=enable
#:property NuGetAuditMode=direct
#:property PublishAot=false
#:package Compze.Threading.Interprocess@0.11.3-alpha

// Keeps, for C-Test, the record of the test assemblies that passed: for each, the hashes of its inputs, what it loaded,
// when it passed. C-Test skips a test assembly whose inputs hash the same now: a run of it would run the same code on the
// same inputs. The record is a JSON file in the checkout's obj folder, which git ignores. Run with dotnet run --file:
//
//   TestAssembliesThatPassed.cs unchanged <record> [--test-process-environment-variables <name>=<value>...]
//     Writes JSON: for each test assembly in the record, whether it is unchanged since it passed, and if not, why it runs.
//   TestAssembliesThatPassed.cs update <record> [--test-process-environment-variables <name>=<value>...] [--passed <test assembly>...] [--failed <test assembly>...]
//     Records the inputs of each test assembly that passed, as they are now, and forgets each that failed.
//
// A test assembly is given by the path of its DLL. The test process environment variables are those C-Test gives the test
// processes of the run, such as DOTNET_gcServer for C-Test -ServerGc, which are among the inputs.

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Compze.Threading.Interprocess.ResourceAccess;

var command = args[0];
using var record = new TestAssembliesThatPassedRecord(args[1]);
var testProcessEnvironmentVariables = ArgumentsAfter("--test-process-environment-variables").Select(it => it.Split('=', 2)).ToDictionary(it => it[0], it => it[1]);
switch(command)
{
   case "unchanged":
      Console.Out.Write(JsonSerializer.Serialize(record.Comparisons(testProcessEnvironmentVariables)));
      return 0;
   case "update":
      record.Update(passed: TestAssembliesAfter("--passed"), failed: TestAssembliesAfter("--failed"), testProcessEnvironmentVariables);
      return 0;
   default:
      Console.Error.WriteLine($"Unknown command {command}: give unchanged or update.");
      return 2;
}

IReadOnlyList<TestAssembly> TestAssembliesAfter(string option) => ArgumentsAfter(option).Select(path => new TestAssembly(path)).ToList();

IEnumerable<string> ArgumentsAfter(string option) =>
   args.SkipWhile(argument => argument != option)
       .Skip(1)
       .TakeWhile(argument => !argument.StartsWith("--", StringComparison.Ordinal));

/// <summary>The record of the test assemblies that passed: for each, by its path, the hashes of its inputs when it passed.</summary>
/// <remarks>The C-Test runs of one checkout may run at the same time, and so may their reads and writes of its record: a write
/// that replaced the file while another process read it failed with access denied, and of two updates at once, the second
/// would undo the first. So the file is read and written only under a mutex for its path.</remarks>
class TestAssembliesThatPassedRecord : IDisposable
{
   readonly IProcessShared<TestAssembliesThatPassedRecordFile> _file;

   public TestAssembliesThatPassedRecord(string path)
   {
      var fullPath = Path.GetFullPath(path);
      var mutexName = $"Compze.TestAssembliesThatPassed.{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fullPath.ToUpperInvariant())))}";
      _file = IProcessShared.Local(mutexName, new TestAssembliesThatPassedRecordFile(fullPath));
   }

   public void Dispose() => _file.Dispose();

   /// <summary>Compares each test assembly in the record, that is still built and whose project is still there, with what it
   /// was when it passed, for a run whose test processes are given <paramref name="testProcessEnvironmentVariables"/>.</summary>
   public IReadOnlyList<TestAssemblyComparison> Comparisons(IReadOnlyDictionary<string, string> testProcessEnvironmentVariables)
   {
      var inputsWhenTheyPassed = _file.Locked(file => file.Read());
      var recorded = inputsWhenTheyPassed.Keys.Select(path => new TestAssembly(path)).Where(testAssembly => testAssembly.IsBuiltAndItsProjectIsThere).ToList();
      var currentInputs = TestAssemblyInputs.Of(recorded.Where(testAssembly => !testAssembly.TestsReadOutsideTheOutputFolder()).ToList(), testProcessEnvironmentVariables);
      return recorded.Select(testAssembly => currentInputs.TryGetValue(testAssembly, out var inputs)
                                                ? Comparison(testAssembly, inputsWhenTheyPassed[testAssembly.Path], inputs)
                                                : new TestAssemblyComparison(testAssembly, "its project file says that its tests read outside its output folder"))
                     .ToList();
   }

   static TestAssemblyComparison Comparison(TestAssembly testAssembly, SortedDictionary<string, string> whenItPassed, SortedDictionary<string, string> currentInputs)
   {
      var changed = whenItPassed.Keys.Union(currentInputs.Keys)
                                .Where(input => whenItPassed.GetValueOrDefault(input) != currentInputs.GetValueOrDefault(input))
                                .Order(StringComparer.Ordinal)
                                .ToList();
      return changed.Count == 0
                ? new TestAssemblyComparison(testAssembly, whyItRuns: null)
                : new TestAssemblyComparison(testAssembly, $"changed since it passed: {string.Join(", ", changed.Take(3))}{(changed.Count > 3 ? $" and {changed.Count - 3} more" : "")}");
   }

   /// <summary>Records the inputs of each test assembly in <paramref name="passed"/> as they are now, and forgets those in
   /// <paramref name="failed"/>: a failure with the same inputs disproves the pass. Leaves out the test assemblies whose tests
   /// read outside their output folders, since their inputs aren't all there, and those no longer built or whose projects are
   /// gone. <paramref name="testProcessEnvironmentVariables"/> are those the run gave its test processes.</summary>
   public void Update(IReadOnlyList<TestAssembly> passed, IReadOnlyList<TestAssembly> failed, IReadOnlyDictionary<string, string> testProcessEnvironmentVariables)
   {
      var recordable = passed.Where(testAssembly => testAssembly.IsBuiltAndItsProjectIsThere && !testAssembly.TestsReadOutsideTheOutputFolder()).ToList();
      var inputsOfThoseThatPassed = TestAssemblyInputs.Of(recordable, testProcessEnvironmentVariables);

      _file.Locked(file =>
      {
         var inputsByTestAssembly = file.Read();
         foreach(var testAssembly in failed) inputsByTestAssembly.Remove(testAssembly.Path);
         foreach(var (testAssembly, inputs) in inputsOfThoseThatPassed) inputsByTestAssembly[testAssembly.Path] = inputs;
         foreach(var path in inputsByTestAssembly.Keys.Where(path => !new TestAssembly(path).IsBuiltAndItsProjectIsThere).ToList()) inputsByTestAssembly.Remove(path);
         file.Write(inputsByTestAssembly);
      });
   }
}

/// <summary>The JSON file the record is kept in: for each test assembly, by its path, the hashes of its inputs when it passed.</summary>
class TestAssembliesThatPassedRecordFile(string path)
{
   public Dictionary<string, SortedDictionary<string, string>> Read()
   {
      var recorded = File.Exists(path)
                        ? JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(File.ReadAllText(path))!
                        : [];
      return recorded.ToDictionary(entry => entry.Key,
                                   entry => new SortedDictionary<string, string>(entry.Value, StringComparer.Ordinal),
                                   StringComparer.OrdinalIgnoreCase);
   }

   /// <summary>Writes the whole record to a file of its own, then moves that over the record: a process killed while it
   /// writes leaves the record as it was.</summary>
   public void Write(Dictionary<string, SortedDictionary<string, string>> inputsByTestAssembly)
   {
      Directory.CreateDirectory(Path.GetDirectoryName(path)!);
      var temporaryPath = $"{path}.{Environment.ProcessId}.tmp";
      File.WriteAllText(temporaryPath, JsonSerializer.Serialize(inputsByTestAssembly));
      File.Move(temporaryPath, path, overwrite: true);
   }
}

/// <summary>Whether a test assembly is unchanged since it passed, and if not, why it runs.</summary>
class TestAssemblyComparison(TestAssembly testAssembly, string? whyItRuns)
{
   public string Path { get; } = testAssembly.Path;
   public string Name { get; } = testAssembly.Name;
   public bool Unchanged => WhyItRuns is null;
   public string? WhyItRuns { get; } = whyItRuns;
}

/// <summary>A test assembly, by the path of its DLL in its project's output folder.</summary>
class TestAssembly
{
   readonly Lazy<FileInfo?> _projectFile;

   public TestAssembly(string path)
   {
      Path = System.IO.Path.GetFullPath(path);
      _projectFile = new Lazy<FileInfo?>(FindProjectFile);
   }

   public string Path { get; }
   public string OutputFolder => System.IO.Path.GetDirectoryName(Path)!;

   /// <summary>Whether its DLL is built, and its project is still there. A project removed from the repository, or moved out of
   /// it, leaves its output folder behind, untracked, in a checkout that built it: the DLL there is no longer a test assembly
   /// of the checkout's.</summary>
   public bool IsBuiltAndItsProjectIsThere => File.Exists(Path) && _projectFile.Value is not null;

   /// <summary>The DLL's name without its extension, as the file system has it: a test run's results give the path in lower case.</summary>
   public string Name => System.IO.Path.GetFileNameWithoutExtension(Directory.GetFiles(OutputFolder, System.IO.Path.GetFileName(Path)).Single());

   /// <summary>Whether its project file sets CompzeTestsReadOutsideTheOutputFolder to true: its tests read files outside its
   /// output folder that aren't another project's output, such as the repository's source files, so its inputs can't be known.</summary>
   public bool TestsReadOutsideTheOutputFolder() =>
      ProjectProperty("CompzeTestsReadOutsideTheOutputFolder").Any(value => value.Equals("true", StringComparison.OrdinalIgnoreCase));

   /// <summary>The output folders of the other projects whose output its tests read, such as a program they start, which its
   /// project file names in CompzeTestsReadTheOutputFolderOf, separated by semicolons. Each project builds into a folder of its
   /// own, so another project's output folder is this one's with that project's folder in place of this one's: beside this
   /// project's folder, or in another of the repository's top-level folders, as a project in src/ is for one in test/.</summary>
   public IReadOnlyList<string> OtherOutputFoldersItsTestsRead() =>
      ProjectProperty("CompzeTestsReadTheOutputFolderOf")
         .SelectMany(value => value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
         .Select(OutputFolderOf)
         .ToList();

   string OutputFolderOf(string project)
   {
      var thisProjectsFolder = ProjectFile.Directory!;
      var projectsFolders = thisProjectsFolder.Parent!.Parent!.EnumerateDirectories()
                                              .Select(topLevelFolder => new DirectoryInfo(System.IO.Path.Combine(topLevelFolder.FullName, project)))
                                              .Where(folder => folder.Exists)
                                              .ToList();
      if(projectsFolders.Count != 1)
         throw new InvalidOperationException($"{ProjectFile.Name} says its tests read the output folder of {project}, but the repository's top-level folders hold {projectsFolders.Count} folders named so: {string.Join(", ", projectsFolders.Select(it => it.FullName))}.");
      var outputFolder = System.IO.Path.Combine(projectsFolders[0].FullName, System.IO.Path.GetRelativePath(thisProjectsFolder.FullName, OutputFolder));
      return Directory.Exists(outputFolder)
                ? outputFolder
                : throw new InvalidOperationException($"{ProjectFile.Name} says its tests read the output folder of {project}, but {outputFolder} isn't there.");
   }

   IEnumerable<string> ProjectProperty(string name) => XDocument.Load(ProjectFile.FullName).Descendants(name).Select(property => property.Value.Trim());

   /// <summary>Its project file. Only for a test assembly that <see cref="IsBuiltAndItsProjectIsThere"/>.</summary>
   FileInfo ProjectFile => _projectFile.Value ?? throw new InvalidOperationException($"Found no project file in {OutputFolder} or a folder above it.");

   ///<summary>The project file named after the assembly, in the output folder or a folder above it, or null when there is none.
   /// By its name, since a project folder may hold other project files too, such as the nCrunchTemp_*.csproj files NCrunch
   /// leaves beside it.</summary>
   FileInfo? FindProjectFile()
   {
      var projectFileName = $"{Name}.csproj";
      for(var folder = new DirectoryInfo(OutputFolder); folder is not null; folder = folder.Parent)
      {
         var projectFile = folder.GetFiles(projectFileName).SingleOrDefault();
         if(projectFile is not null) return projectFile;
      }
      return null;
   }
}

/// <summary>What a test assembly loads when it runs, hashed: each file in its output folder, and in the other projects'
/// output folders that its tests read, by its path relative to its output folder, and the environment its tests read, which
/// is the same for every test assembly.</summary>
/// <remarks>Every file in those folders and their subfolders counts, the copy of TestUsingPluggableComponentCombinations
/// among them, except what nothing loads when the tests run: the PDBs, and the XML documentation file beside an assembly.
/// The environment is the environment variables whose names start with COMPOSABLE_, which choose the test database servers
/// and how the performance tests judge time, those C-Test gives the test processes alone, such as DOTNET_gcServer, which
/// chooses the garbage collector, and the .NET runtimes installed, the newest patch of which the tests run on.
/// <br/><br/>
/// An assembly is hashed without what its PDB puts in it: the debug directory, which holds the PDB's ID and path, and the
/// module version ID and time stamp, which a deterministic build derives from the rest of the assembly, the PDB's ID
/// included. A changed comment changes the PDB of the assembly it is in, and the PDB of every assembly compiled against that
/// one, since a PDB records the module version ID of each assembly its compilation referenced: hashed whole, every assembly
/// compiled after a comment changed would differ.</remarks>
static class TestAssemblyInputs
{
   public static IReadOnlyDictionary<TestAssembly, SortedDictionary<string, string>> Of(IReadOnlyCollection<TestAssembly> testAssemblies, IReadOnlyDictionary<string, string> testProcessEnvironmentVariables)
   {
      var files = testAssemblies.SelectMany(testAssembly => FilesTheTestsLoad(testAssembly).Select(file => (TestAssembly: testAssembly, File: file))).ToArray();
      var hashes = new string[files.Length];
      Parallel.For(0, files.Length, index => hashes[index] = HashOfFile(files[index].File));

      var environment = Environment(testProcessEnvironmentVariables);
      var inputs = testAssemblies.ToDictionary(testAssembly => testAssembly, _ => new SortedDictionary<string, string>(environment, StringComparer.Ordinal));
      for(var index = 0; index < files.Length; index++)
         inputs[files[index].TestAssembly][Path.GetRelativePath(files[index].TestAssembly.OutputFolder, files[index].File)] = hashes[index];
      return inputs;
   }

   /// <summary>The environment the tests read: <paramref name="testProcessEnvironmentVariables"/> over the COMPOSABLE_ variables
   /// the test processes inherit, as VSTest sets them over the inherited ones.</summary>
   static SortedDictionary<string, string> Environment(IReadOnlyDictionary<string, string> testProcessEnvironmentVariables)
   {
      var environment = new SortedDictionary<string, string>(StringComparer.Ordinal);
      var inheritedVariables = System.Environment.GetEnvironmentVariables().Keys.Cast<string>()
                                     .Where(name => name.StartsWith("COMPOSABLE_", StringComparison.OrdinalIgnoreCase))
                                     .Select(name => KeyValuePair.Create(name, System.Environment.GetEnvironmentVariable(name)!));
      foreach(var (name, value) in inheritedVariables.Concat(testProcessEnvironmentVariables))
         environment[$"environment variable:{name.ToUpperInvariant()}"] = HashOfText(value);

      var sharedFrameworks = new DirectoryInfo(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory()).Parent!.Parent!;
      var runtimes = sharedFrameworks.GetDirectories().SelectMany(framework => framework.GetDirectories().Select(version => $"{framework.Name} {version.Name}"));
      environment["installed:.NET runtimes"] = HashOfText(string.Join("\n", runtimes.Order(StringComparer.Ordinal)));
      return environment;
   }

   static IEnumerable<string> FilesTheTestsLoad(TestAssembly testAssembly) =>
      testAssembly.OtherOutputFoldersItsTestsRead()
                  .Prepend(testAssembly.OutputFolder)
                  .SelectMany(folder => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
                  .Where(file => !HasExtension(file, ".pdb") && !IsTheDocumentationOfTheAssemblyBesideIt(file));

   static bool IsTheDocumentationOfTheAssemblyBesideIt(string file) =>
      HasExtension(file, ".xml") && File.Exists(Path.ChangeExtension(file, ".dll"));

   static bool HasExtension(string file, string extension) => Path.GetExtension(file).Equals(extension, StringComparison.OrdinalIgnoreCase);

   static string HashOfText(string text) => HashOf(Encoding.UTF8.GetBytes(text));

   static string HashOfFile(string file)
   {
      var content = File.ReadAllBytes(file);
      if(IsAnAssembly(content)) ZeroWhatItsPdbPutsIn(content);
      return HashOf(content);
   }

   static string HashOf(byte[] content) => Convert.ToHexString(SHA256.HashData(content));

   static bool IsAnAssembly(byte[] content)
   {
      if(content.Length < 2 || content[0] != 'M' || content[1] != 'Z') return false;
      using var reader = new PEReader(new MemoryStream(content, writable: false));
      return reader.HasMetadata;
   }

   /// <summary>Zeroes the time stamp and checksum in the PE headers, the time stamps and data of the debug directory's entries,
   /// and the module version ID: what a deterministic build derives from the PDB, or from a hash of the rest.</summary>
   static void ZeroWhatItsPdbPutsIn(byte[] assembly)
   {
      const int coffTimeStampOffset = 4;
      const int peChecksumOffset = 64;
      const int debugDirectoryEntrySize = 28;
      const int debugDirectoryEntryTimeStampOffset = 4;
      const int guidSize = 16;

      var regions = new List<(int Start, int Length)>();
      using(var reader = new PEReader(new MemoryStream(assembly, writable: false)))
      {
         var headers = reader.PEHeaders;
         regions.Add((headers.CoffHeaderStartOffset + coffTimeStampOffset, 4));
         regions.Add((headers.PEHeaderStartOffset + peChecksumOffset, 4));

         var debugDirectory = headers.PEHeader!.DebugTableDirectory;
         if(headers.TryGetDirectoryOffset(debugDirectory, out var debugDirectoryStart))
            for(var entryStart = debugDirectoryStart; entryStart < debugDirectoryStart + debugDirectory.Size; entryStart += debugDirectoryEntrySize)
               regions.Add((entryStart + debugDirectoryEntryTimeStampOffset, 4));
         foreach(var entry in reader.ReadDebugDirectory())
            regions.Add((entry.DataPointer, entry.DataSize));

         var metadata = reader.GetMetadataReader();
         var moduleVersionId = metadata.GetModuleDefinition().Mvid;
         var moduleVersionIdStart = headers.MetadataStartOffset
                                  + metadata.GetHeapMetadataOffset(HeapIndex.Guid)
                                  + (MetadataTokens.GetHeapOffset(moduleVersionId) - 1) * guidSize;
         if(new Guid(assembly.AsSpan(moduleVersionIdStart, guidSize)) != metadata.GetGuid(moduleVersionId))
            throw new InvalidOperationException($"Found no module version ID where the metadata says it is, at offset {moduleVersionIdStart}.");
         regions.Add((moduleVersionIdStart, guidSize));
      }

      foreach(var (start, length) in regions) Array.Clear(assembly, start, length);
   }
}
