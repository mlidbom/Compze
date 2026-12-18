using Compze.Contracts;
using static Compze.Contracts.Contract;

namespace Compze.Serialization.SystemTextJson.Testing._private;

///<summary>Finds the folder of the samples, beside the specification's source file in the checkout, where new samples are committed from.</summary>
static class TheSamplesFolder
{
   ///<summary>NCrunch's name for the environment variable that holds the path of the project file in the checkout it copied the project from.</summary>
   const string NCrunchsOriginalProjectPath = "NCrunch.OriginalProjectPath";

   ///<summary>The folder <paramref name="folder"/>, relative to the folder of <paramref name="specificationFile"/>, in the checkout.</summary>
   ///<remarks>NCrunch compiles a copy of the project, so the compiler gives the path of the copy's source file, where a sample written<br/>
   /// would be lost: the samples are then in the same folder of the project NCrunch copied.</remarks>
   internal static DirectoryInfo Of(string folder, string specificationFile)
   {
      Argument.Assert(Path.IsPathFullyQualified(specificationFile), $"The path of the specification's source file, {specificationFile}, isn't a full path: leave the parameter out, for the compiler to give it.");
      var specificationFolder = Path.GetDirectoryName(specificationFile)!;
      if(Environment.GetEnvironmentVariable(NCrunchsOriginalProjectPath) is {Length: > 0} originalProject)
         specificationFolder = TheSameFolderIn(originalProject, specificationFolder);

      return new DirectoryInfo(Path.GetFullPath(Path.Combine(specificationFolder, folder)));
   }

   ///<summary>The folder of the project <paramref name="originalProject"/> that <paramref name="folderOfTheCopy"/>, in NCrunch's copy of it, is.</summary>
   static string TheSameFolderIn(string originalProject, string folderOfTheCopy)
   {
      var projectFile = Path.GetFileName(originalProject);
      var projectFolderOfTheCopy = new DirectoryInfo(folderOfTheCopy);
      while(projectFolderOfTheCopy is not null && !File.Exists(Path.Combine(projectFolderOfTheCopy.FullName, projectFile)))
         projectFolderOfTheCopy = projectFolderOfTheCopy.Parent;

      State.Assert(projectFolderOfTheCopy is not null, $"NCrunch copied the project {originalProject}, but no folder holding {folderOfTheCopy} holds its project file {projectFile}.");
      return Path.Combine(Path.GetDirectoryName(originalProject)!, Path.GetRelativePath(projectFolderOfTheCopy!.FullName, folderOfTheCopy));
   }
}
