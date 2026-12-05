using Compze.Threading.Interprocess.ResourceAccess;

namespace Compze.Threading.Specifications.IInterprocessObject_.TestInfrastructure;

static class InterprocessObjectIn
{
   ///<summary>The <see cref="IInterprocessObject{T}"/> whose file is <c>{name}.mmf</c> in <paramref name="directory"/>.</summary>
   internal static IInterprocessObject<T> Open<T>(string name, IInterprocessObjectSerializer<T> serializer, Func<T> createDefault, int maxBytes, DirectoryInfo directory) where T : class =>
      IInterprocessObject.NewGlobal(new FileInfo(Path.Combine(directory.FullName, $"{name}.mmf")), serializer, createDefault, maxBytes);
}
