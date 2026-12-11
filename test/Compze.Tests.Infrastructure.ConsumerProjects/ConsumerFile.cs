using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace Compze.Tests.Infrastructure.ConsumerProjects;

/// <summary>
/// A file of a <see cref="ConsumerProject"/>: where it is in the project, such as <c>Tevents/IUserTevent.cs</c> for the file<br/>
/// <c>IUserTevent.cs</c> in the project's folder <c>Tevents</c>, and its code.
/// </summary>
public sealed class ConsumerFile
{
   readonly string _pathInTheProject;
   readonly string _code;

   /// <summary>The file at <paramref name="pathInTheProject"/>, its folders separated by <c>/</c>, of the code <paramref name="code"/>.</summary>
   public ConsumerFile(string pathInTheProject, string code)
   {
      _pathInTheProject = pathInTheProject;
      _code = code;
   }

   /// <summary>
   /// <paramref name="project"/> with this file added, in its folders, at its path below the project's folder, as an IDE adds a file:<br/>
   /// <c>/Consumer/Tevents/IUserTevent.cs</c>.
   /// </summary>
   internal Project AddedTo(Project project)
   {
      var foldersAndName = _pathInTheProject.Split('/');
      return project.AddDocument(foldersAndName[^1], SourceText.From(_code), foldersAndName[..^1], $"/{project.Name}/{_pathInTheProject}").Project;
   }
}
