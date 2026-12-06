using System.Text;
using Compze.Contracts;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Endpoints.Discovery._internal;
using Compze.Internals.SystemCE.DiagnosticsCE;
using Compze.Internals.SystemCE.IOCE;
using Compze.Threading.Interprocess.ResourceAccess;
using Compze.Threading;

namespace Compze.Hosting.SameMachine;

///<summary>The same-machine <see cref="IEndpointRegistry"/> and <see cref="IEndpointAddressAnnouncer"/>: endpoints announce the<br/>
/// address they listen on, and every process on the machine that opens the registry — same name, same directory — sees it. Backed by<br/>
/// an <see cref="IInterprocessObject{T}"/>, so announcements are immediately visible across processes with no server or configuration,<br/>
/// survive process restarts, and signal every waiting reader the moment they land: a router blocked in<br/>
/// <see cref="AwaitPossibleMembershipChange"/> — in any process sharing the registry — wakes and reconciles at signal latency<br/>
/// (tens of milliseconds at most) when an endpoint announces or retracts, instead of waiting out its periodic pass.</summary>
///<remarks>The backing file outlives crashed processes by design, and a crashed process's addresses must never be routed to — so every<br/>
/// entry records the <see cref="ProcessIdentity"/> of its announcing process, addresses whose announcing process is no longer running are<br/>
/// invisible to readers, and each announcement prunes them from the file.</remarks>
///<remarks>Each discovery format has its own registry. During a format-changing upgrade, endpoints using different formats cannot discover<br/>
/// one another. Once they share the format again, exactly-once delivery resumes from their durable outbox and inbox positions.</remarks>
public class InterprocessEndpointRegistry : IEndpointRegistryAndAnnouncer, ICancellableEndpointRegistry, IDisposable
{
   ///<summary>The version of the discovery format, part of the registry's file name. v2 is the first whose lock is named by its file: a process<br/>
   /// of an earlier version takes another lock over the same file, so it must not share it.</summary>
   ///<remarks>The file's name also holds the <see cref="IInterprocessObject.FileFormatVersion"/> of the Compze.Threading.Interprocess that the<br/>
   /// process runs on, which versions of other file formats refuse: each file format has a registry of its own.</remarks>
   const string FormatVersion = "v2";
   const int MaxRegistryBytes = 64 * 1024;
   readonly IInterprocessObject<RegistryState> _sharedState;

   ///<summary>Opens — creating it if it does not yet exist — the registry named <paramref name="registryName"/> in <paramref name="directory"/>,<br/>
   /// shared with every process on the machine that opens the same name and directory. The name and directory ARE the application-suite<br/>
   /// boundary: processes that should discover each other's endpoints open the same registry; unrelated applications use their own.<br/>
   /// The name is part of the name of the registry's file, so it must be a file name, with neither <c>/</c> nor <c>\</c> in it.</summary>
   public static InterprocessEndpointRegistry OpenOrCreate(string registryName, DirectoryInfo directory)
   {
      //review-naming: OpenOrCreate, which was OpenOrCreateSessionLocal: every process on the machine that opens the registry shares it now,
      //   whichever login session it is in.
      return new InterprocessEndpointRegistry(registryName, directory);
   }

   InterprocessEndpointRegistry(string registryName, DirectoryInfo directory)
   {
      Argument.Assert(IsAFileNameOnEverySystem(registryName), () => $@"A registry's name is part of its file's name, so it must be a file name, with neither '/' nor '\' in it: '{registryName}'.");
      _sharedState = IInterprocessObject.NewGlobal(directory.CreateSubdirectory(nameof(InterprocessEndpointRegistry)).File($"{registryName}_{FormatVersion}_f{IInterprocessObject.FileFormatVersion}.mmf"),
                                                   new RegistryState.Serializer(),
                                                   createDefault: () => new RegistryState(),
                                                   MaxRegistryBytes);

      static bool IsAFileNameOnEverySystem(string name) => !string.IsNullOrWhiteSpace(name) && name.IndexOfAny([..Path.GetInvalidFileNameChars(), '\\', '/']) < 0;
   }

   ///<summary>The addresses of every announced endpoint whose announcing process is still running.</summary>
   public IEnumerable<EndpointAddress> ServerEndpointAddresses => ReadServerEndpointAddresses(CancellationToken.None);

   IEnumerable<EndpointAddress> ICancellableEndpointRegistry.ReadServerEndpointAddresses(CancellationToken cancellationToken) => ReadServerEndpointAddresses(cancellationToken);

   IEnumerable<EndpointAddress> ReadServerEndpointAddresses(CancellationToken cancellationToken) =>
      _sharedState.Read(state => LiveAddresses(state).DistinctBy(address => address.Uri.AbsoluteUri).ToList(), cancellationToken);

   ///<summary>Blocks until the registry's live membership differs from what it is when the wait begins, <paramref name="timeout"/><br/>
   /// elapses, or <paramref name="cancellationToken"/> is cancelled. Every announcement and retraction — from any process sharing<br/>
   /// the registry — raises the backing <see cref="IInterprocessObject{T}"/>'s cross-process signal, and the membership condition is<br/>
   /// re-read on each signal; a write that leaves membership unchanged (an endpoint re-announcing its existing address) keeps waiting.<br/>
   /// A crashed process raises no signal — its addresses just stop being listed — which is one reason the caller's periodic pass exists.</summary>
   public void AwaitPossibleMembershipChange(TimeSpan timeout, CancellationToken cancellationToken)
   {
      try
      {
         var membershipAtStart = _sharedState.Read(LiveAddressUris, cancellationToken);
         _sharedState.TryAwait(state => !LiveAddressUris(state).SetEquals(membershipAtStart), cancellationToken, new WaitTimeout(timeout));
      }
      catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested) //Cancellation is the caller stopping its reconciliation — one of this method's three return conditions, not a failure.
      {
      }
   }

   ///<summary>The address uris of every announced endpoint whose announcing process is still running — the registry's membership as readers see it.</summary>
   static HashSet<string> LiveAddressUris(RegistryState state) =>
      [..LiveAddresses(state).Select(address => address.Uri.AbsoluteUri)];

   static IEnumerable<EndpointAddress> LiveAddresses(RegistryState state) =>
      state.Entries.Where(entry => entry.AnnouncingProcess.IsCurrentlyRunning).Select(entry => entry.Address);

   ///<summary>Announces <paramref name="address"/> as where the endpoint listens, on behalf of this process.</summary>
   public void AnnounceEndpointAddress(EndpointId endpointId, EndpointAddress address) => AnnounceEndpointAddress(endpointId, address, ProcessIdentity.OfCurrentProcess);

   ///<summary>Announces <paramref name="address"/> as where the endpoint listens, replacing any address the endpoint announced before.<br/>
   /// Also prunes every entry whose announcing process has exited — announcement is the registry's self-cleaning moment.</summary>
   public void AnnounceEndpointAddress(EndpointId endpointId, EndpointAddress address, ProcessIdentity announcingProcess) =>
      _sharedState.Update(state =>
      {
         state.Entries.RemoveAll(entry => entry.EndpointId == endpointId.Value || !entry.AnnouncingProcess.IsCurrentlyRunning);
         state.Entries.Add(new RegistryState.Entry(endpointId.Value, address, announcingProcess));
      });

   ///<summary>Retracts the endpoint's address that this process announced — what an endpoint does when it stops listening.</summary>
   ///<remarks>An address another process announced for the endpoint stays: see the overload taking the announcing process.</remarks>
   public void RetractEndpointAddress(EndpointId endpointId) => RetractEndpointAddress(endpointId, ProcessIdentity.OfCurrentProcess);

   ///<summary>Retracts the endpoint's address that <paramref name="announcingProcess"/> announced, leaving one that another process announced.</summary>
   ///<remarks>A process that hands its endpoint over to a successor starts the successor, which announces the endpoint under the same id,<br/>
   /// replacing the old process's address, and then stops, retracting the endpoint. That retraction must leave the successor's address, or<br/>
   /// nothing would list the endpoint until the successor announced again.</remarks>
   public void RetractEndpointAddress(EndpointId endpointId, ProcessIdentity announcingProcess)
   {
      //bug: In a process that runs two instances of one endpoint, as when it starts the new instance before it stops the
      //   old one, the old instance's retraction removes the new one's address, which the new one's announcement put in
      //   place of the old: both instances announced from this process. The endpoint is then listed nowhere. A retraction
      //   should remove only the address of the instance that retracts, which IEndpointAddressAnnouncer.RetractEndpointAddress
      //   doesn't carry: that is a change to Compze.Tessaging's public API, waiting for Magnus. See
      //   src/Compze.Tessaging/dev_docs/when-two-instances-of-an-endpoint-meet.md. (2026-12-06)
      _sharedState.Update(state => state.Entries.RemoveAll(entry => entry.EndpointId == endpointId.Value && entry.AnnouncingProcess == announcingProcess));
   }

   ///<summary>Deletes the backing file from disk, destroying the registry for every process sharing it.</summary>
   public void Delete() => _sharedState.Delete();

   public void Dispose() => _sharedState.Dispose();

   class RegistryState
   {
      internal List<Entry> Entries { get; } = [];

      internal class Entry(Guid endpointId, EndpointAddress address, ProcessIdentity announcingProcess)
      {
         internal Guid EndpointId { get; } = endpointId;
         internal EndpointAddress Address { get; } = address;
         internal ProcessIdentity AnnouncingProcess { get; } = announcingProcess;
      }

      internal class Serializer : IInterprocessObjectSerializer<RegistryState>
      {
         public byte[] Serialize(RegistryState instance)
         {
            using var buffer = new MemoryStream();
            using var writer = new BinaryWriter(buffer, Encoding.UTF8);
            writer.Write(instance.Entries.Count);
            foreach(var entry in instance.Entries)
            {
               writer.Write(entry.EndpointId.ToByteArray());
               writer.Write(entry.Address.Uri.AbsoluteUri);
               writer.Write(entry.AnnouncingProcess.ProcessId);
               writer.Write(entry.AnnouncingProcess.StartTime.Ticks);
            }

            writer.Flush();
            return buffer.ToArray();
         }

         public RegistryState Deserialize(byte[] data)
         {
            using var buffer = new MemoryStream(data);
            using var reader = new BinaryReader(buffer, Encoding.UTF8);
            var state = new RegistryState();
            var entryCount = reader.ReadInt32();
            if(entryCount < 0) throw new InvalidDataException($"The registry declares a negative number of entries ({entryCount}).");
            for(var index = 0; index < entryCount; index++)
            {
               state.Entries.Add(new Entry(endpointId: new Guid(reader.ReadBytes(16)),
                                           address: new EndpointAddress(new Uri(reader.ReadString(), UriKind.Absolute)),
                                           announcingProcess: new ProcessIdentity(reader.ReadInt32(), new DateTime(reader.ReadInt64(), DateTimeKind.Utc))));
            }

            if(buffer.Position != buffer.Length) throw new InvalidDataException("The registry has data after its last entry.");
            return state;
         }
      }
   }
}
