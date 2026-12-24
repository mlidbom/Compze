using Compze.Internals.Contracts;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Serialization.Testing._private;

///<summary>Finds the folder of the samples, beside the specification's source file in the checkout, where new samples are committed from.</summary>
static class SampleFolder
{
   //review: NCrunch runs a specification at each compile, so a member half typed can leave a sample of its shape, which the
   //   finished code fails to read and which is then deleted by hand. Not seen yet. If it bites, NCrunch could read the samples and write none.
   ///<summary>NCrunch's name for the environment variable that holds the path of the project file in the checkout it copied the project from.</summary>
   const string NCrunchsOriginalProjectPath = "NCrunch.OriginalProjectPath";

   ///<summary>The folder <paramref name="folder"/>, relative to the folder of <paramref name="specificationFile"/>, in the checkout.</summary>
   ///<remarks>NCrunch compiles a copy of the project, so the compiler gives the path of the copy's source file, where a sample written<br/>
   /// would be lost: the samples are then in the same folder of the project NCrunch copied.</remarks>
   internal static DirectoryInfo GetFolder(string folder, string specificationFile)
   {
      Argument.Assert(Path.IsPathFullyQualified(specificationFile), $"The path of the specification's source file, {specificationFile}, isn't a full path: leave the parameter out, for the compiler to give it.");
      var specificationFolder = Path.GetDirectoryName(specificationFile)!;
      if(Environment.GetEnvironmentVariable(NCrunchsOriginalProjectPath) is {Length: > 0} originalProject)
         specificationFolder = GetOriginalFolder(originalProject, specificationFolder);

      return new DirectoryInfo(Path.GetFullPath(Path.Combine(specificationFolder, folder)));
   }

   ///<summary>The folder of the project <paramref name="originalProject"/> that <paramref name="copiedFolder"/>, in NCrunch's copy of it, is.</summary>
   static string GetOriginalFolder(string originalProject, string copiedFolder)
   {
      var projectFile = Path.GetFileName(originalProject);
      var copiedProjectFolder = new DirectoryInfo(copiedFolder);
      while(copiedProjectFolder is not null && !File.Exists(Path.Combine(copiedProjectFolder.FullName, projectFile)))
         copiedProjectFolder = copiedProjectFolder.Parent;

      State.Assert(copiedProjectFolder is not null, $"NCrunch copied the project {originalProject}, but no folder holding {copiedFolder} holds its project file {projectFile}.");
      return Path.Combine(Path.GetDirectoryName(originalProject)!, Path.GetRelativePath(copiedProjectFolder.FullName, copiedFolder));
   }
}
