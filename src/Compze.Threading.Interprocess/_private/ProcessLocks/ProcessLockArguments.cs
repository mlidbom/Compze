using Compze.Contracts;

namespace Compze.Threading.Interprocess._private.ProcessLocks;

///<summary>The assertions on the arguments of what is made of a lock file, such as an <see cref="IProcessLock"/>: its file, and the purpose a take<br/>
/// of it gives. <c>kind</c> names what is made, such as "process lock", in what an assertion that fails says.</summary>
static class ProcessLockArguments
{
   internal static void AssertTheFolderExists(FileInfo file, string kind) =>
      Argument.Assert(Directory.Exists(file.DirectoryName), () => $"The folder of the {kind} {file.FullName} must exist.");

   internal static void AssertIsAPurpose(string purpose, string kind) =>
      Argument.Assert(!string.IsNullOrWhiteSpace(purpose), () => $"Taking a {kind} takes a purpose: what it is to be held for, to those who wait for it meanwhile.");
}
