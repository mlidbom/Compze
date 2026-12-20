namespace ScriptScenarios;

/// <summary>A git repository a scenario builds, in a folder of the scenario's, which the scenario deletes with everything else of its own.</summary>
public abstract class ScenarioGitRepository
{
   static readonly TimeSpan GitTimeout = TimeSpan.FromMinutes(1);

   /// <summary>Makes a git repository of <paramref name="root"/>, committing nothing, with git's <c>info/exclude</c> leaving out <paramref name="excluded"/>.</summary>
   protected ScenarioGitRepository(string root, params string[] excluded)
   {
      Root = root;
      Directory.CreateDirectory(root);
      Git("init", "--quiet", "--initial-branch=main");
      foreach(var (name, value) in new[]
                                   {
                                      ("user.name", "A scripts scenario"), ("user.email", "scenario@example.invalid"),
                                      ("commit.gpgsign", "false"), ("tag.gpgsign", "false"),
                                      ("core.hooksPath", ".git/no-hooks")
                                   })
         Git("config", name, value);
      File.WriteAllLines(Path.Combine(root, ".git", "info", "exclude"), excluded);
   }

   /// <summary>The repository's root folder.</summary>
   public string Root { get; }

   /// <summary>Commits every change in the repository.</summary>
   public void Commit(string message)
   {
      Git("add", "--all");
      Git("commit", "--quiet", "--message", message);
   }

   /// <summary>The full id of the commit checked out.</summary>
   public string HeadCommit() => Git("rev-parse", "HEAD").Output.Single();

   /// <summary>The files that differ from the commit checked out, as <c>git status --porcelain</c> lists them.</summary>
   public IReadOnlyList<string> ChangedFiles() => Git("status", "--porcelain").Output;

   /// <summary>What <see cref="WriteFile"/> ends each line with: the platform's newline, unless the repository says otherwise.</summary>
   protected virtual string NewLine => Environment.NewLine;

   /// <summary>Writes <paramref name="lines"/> to the file at <paramref name="path"/>, a path from the repository's root, each ending in <see cref="NewLine"/>.</summary>
   public void WriteFile(string path, params string[] lines)
   {
      var file = Path.Combine(Root, path);
      Directory.CreateDirectory(Path.GetDirectoryName(file)!);
      File.WriteAllText(file, string.Join(NewLine, lines) + NewLine);
   }

   /// <summary>The text of the file at <paramref name="path"/>, a path from the repository's root, with its lines ending in <c>\n</c>.</summary>
   public string ReadFile(string path) => File.ReadAllText(Path.Combine(Root, path)).ReplaceLineEndings("\n");

   protected ProgramRun Git(params string[] arguments) => ProgramRun.Run("git", arguments, Root, GitTimeout).Succeeded($"git {string.Join(' ', arguments)}");

   /// <summary>Copies every file under <paramref name="folder"/> into the repository, under <paramref name="repositoryRelativePath"/>, a path from its root.</summary>
   protected void CopyIn(string folder, string repositoryRelativePath)
   {
      foreach(var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
      {
         var copy = Path.Combine(Root, repositoryRelativePath, Path.GetRelativePath(folder, file));
         Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
         File.Copy(file, copy);
      }
   }
}
