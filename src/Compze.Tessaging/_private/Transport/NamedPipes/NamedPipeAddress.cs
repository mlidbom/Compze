using System.Globalization;
using Compze.Contracts;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._private.Transport.FramedConnections;

namespace Compze.Tessaging._private.Transport.NamedPipes;

///<summary>The named-pipe transport's <see cref="EndpointAddress"/> scheme: <c>compze.pipe://localhost/&lt;pipe-name&gt;</c>.<br/>
/// A pipe name is generated fresh per server start — the same-machine analog of the HTTP transport's dynamically allocated ports.</summary>
static class NamedPipeAddress
{
   ///<summary>The URI scheme identifying an address served by the named-pipe transport.</summary>
   const string Scheme = "compze.pipe";

   ///<summary>What the name of every pipe begins with, whatever the version of the protocol its server speaks.</summary>
   const string WhatEveryPipeNameBeginsWith = "Compze.";

   ///<summary>What the name of every pipe of this version of the protocol begins with. A client connects only to pipes of<br/>
   /// its own version, and tells from the name of any other pipe which version its server speaks<br/>
   /// (<see cref="VersionSpokenByTheServerOf"/>).</summary>
   static readonly string PipeNamePrefix = $"{WhatEveryPipeNameBeginsWith}v{ExchangeFraming.Version}.";

   ///<summary>A pipe name no other server is using: the named-pipe analog of asking the OS for a free port.</summary>
   public static string NewUniquePipeName() => $"{PipeNamePrefix}{Guid.NewGuid():N}";

   ///<summary>The <see cref="EndpointAddress"/> a server listening on <paramref name="pipeName"/> publishes for clients to connect to.</summary>
   public static EndpointAddress CreateLocalAddressForPipe(string pipeName) => new(new Uri($"{Scheme}://localhost/{pipeName}"));

   ///<summary>The pipe name to connect to for <paramref name="address"/>. Asserts that the address belongs to this transport.</summary>
   public static string PipeNameFrom(EndpointAddress address)
   {
      Argument.Assert(address.Uri.Scheme == Scheme);
      return address.Uri.AbsolutePath.Trim('/');
   }

   ///<summary>The version of the protocol that the server of the pipe named <paramref name="pipeName"/> speaks, which the<br/>
   /// name says. Null when the name is not one that a server of any version gives its pipe.</summary>
   ///<remarks>What every version has to keep, so that a client of another version can tell: a pipe is named<br/>
   /// <c>Compze.v&lt;version&gt;.</c> and then what makes its name unique. The first version alone named its pipes<br/>
   /// <c>Compze.</c> and 32 hexadecimal digits, with no version.</remarks>
   internal static int? VersionSpokenByTheServerOf(string pipeName)
   {
      if(!pipeName.StartsWith(WhatEveryPipeNameBeginsWith, StringComparison.Ordinal)) return null;
      var afterTheBeginning = pipeName[WhatEveryPipeNameBeginsWith.Length..];
      if(Guid.TryParseExact(afterTheBeginning, "N", out _)) return 1;

      return afterTheBeginning.Split('.', count: 2) is [['v', .. var version], { Length: > 0 }] &&
             int.TryParse(version, NumberStyles.None, CultureInfo.InvariantCulture, out var versionNumber)
                ? versionNumber
                : null;
   }

   internal static bool Exists(string pipeName)
   {
      if(!pipeName.StartsWith(PipeNamePrefix, StringComparison.Ordinal) || !Guid.TryParseExact(pipeName[PipeNamePrefix.Length..], "N", out _))
         return false;
      if(OperatingSystem.IsWindows())
         return Directory.EnumerateFiles(@"\\.\pipe\", pipeName).Any();

      //NamedPipeServerStream binds a relative name as CoreFxPipe_<name> in the runtime's temporary directory.
      try { _ = File.GetAttributes(Path.Combine(Path.GetTempPath(), "CoreFxPipe_" + pipeName)); }
      catch(FileNotFoundException) { return false; }
      catch(DirectoryNotFoundException) { return false; }
      return true;
   }
}
