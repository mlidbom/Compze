using System.Text;

namespace DevScripts.Specifications.Scenarios;

/// <summary>
/// What a <see cref="ScenarioRepository"/> holds at one moment: each of its own files with its text, line endings and all, and each<br/>
/// of its folders. Paths are from the repository's root, with forward slashes, such as <c>src/Compze.Library/Compze.Library.csproj</c>.<br/>
/// Taken before the scenario deletes the repository, for the facts to read after.
/// </summary>
public sealed class RepositorySnapshot
{
   /// <summary>The text of each file as its bytes hold it, byte order mark, line endings and all.</summary>
   readonly IReadOnlyDictionary<string, string> _textOfEachFile;

   const char ByteOrderMark = '\uFEFF';

   /// <summary>Reads every file under <paramref name="root"/> but those whose path, with a <c>/</c> before and after it, contains one of <paramref name="leftOut"/>.</summary>
   internal RepositorySnapshot(string root, IReadOnlyList<string> leftOut)
   {
      bool IsLeftOut(string path) => leftOut.Any(it => $"/{path}/".Contains(it, StringComparison.Ordinal));
      string PathOf(string fileOrFolder) => Path.GetRelativePath(root, fileOrFolder).Replace('\\', '/');

      _textOfEachFile = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                                 .Select(file => (Path: PathOf(file), File: file))
                                 .Where(it => !IsLeftOut(it.Path))
                                 .ToDictionary(it => it.Path, it => Encoding.UTF8.GetString(File.ReadAllBytes(it.File)), StringComparer.Ordinal);
      Folders = [..Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories).Select(PathOf).Where(path => !IsLeftOut(path)).Order(StringComparer.Ordinal)];
   }

   /// <summary>The paths of the repository's files.</summary>
   public IReadOnlyList<string> Files => [.._textOfEachFile.Keys.Order(StringComparer.Ordinal)];

   /// <summary>The paths of the repository's folders.</summary>
   public IReadOnlyList<string> Folders { get; }

   /// <summary>The text of the file at <paramref name="path"/>, with its lines ending in <c>\n</c>.</summary>
   public string TextOf(string path) => _textOfEachFile[path].TrimStart(ByteOrderMark).ReplaceLineEndings("\n");

   /// <summary>What ends the lines of the file at <paramref name="path"/>.</summary>
   public LineEndings LineEndingsOf(string path)
   {
      var text = _textOfEachFile[path];
      var crlf = text.Split("\r\n").Length - 1;
      var lf = text.Count(character => character == '\n') - crlf;
      return (Lf: lf, Crlf: crlf) switch
      {
         (0, 0) => LineEndings.None,
         (_, 0) => LineEndings.Lf,
         (0, _) => LineEndings.Crlf,
         _ => LineEndings.Mixed
      };
   }

   /// <summary>
   /// The paths of the files that DevScripts' project commands and FlexRef's sync write: the project files, the solutions and the<br/>
   /// <c>Directory.Build.props</c> files.
   /// </summary>
   public IReadOnlyList<string> ProjectFilesSolutionsAndDirectoryBuildProps =>
      [..Files.Where(path => path.EndsWith(".csproj", StringComparison.Ordinal) || path.EndsWith(".slnx", StringComparison.Ordinal) || Path.GetFileName(path) == "Directory.Build.props")];

   /// <summary>What ends the lines of each of <see cref="ProjectFilesSolutionsAndDirectoryBuildProps"/>.</summary>
   public IReadOnlyDictionary<string, LineEndings> LineEndingsOfTheProjectFilesSolutionsAndDirectoryBuildProps() =>
      ProjectFilesSolutionsAndDirectoryBuildProps.ToDictionary(path => path, LineEndingsOf);

   /// <summary>The files of <see cref="ProjectFilesSolutionsAndDirectoryBuildProps"/> that begin with a UTF-8 byte order mark, which Compze's <c>.editorconfig</c> says they don't.</summary>
   public IReadOnlyList<string> ProjectFilesSolutionsAndDirectoryBuildPropsThatBeginWithAByteOrderMark() =>
      [..ProjectFilesSolutionsAndDirectoryBuildProps.Where(path => _textOfEachFile[path].StartsWith(ByteOrderMark.ToString(), StringComparison.Ordinal))];

   /// <summary>The paths of the files that differ between this snapshot and <paramref name="other"/>: added, removed or changed, line endings and byte order marks included.</summary>
   public IReadOnlyList<string> FilesThatDifferFrom(RepositorySnapshot other) =>
      [.._textOfEachFile.Keys.Union(other._textOfEachFile.Keys)
                        .Where(path => !_textOfEachFile.TryGetValue(path, out var text) || !other._textOfEachFile.TryGetValue(path, out var otherText) || text != otherText)
                        .Order(StringComparer.Ordinal)];
}
