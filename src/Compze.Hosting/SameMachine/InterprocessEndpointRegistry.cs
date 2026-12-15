using System.Text;
using Compze.Contracts;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Endpoints.Discovery._internal;
using Compze.Internals.SystemBX.DiagnosticsBX;
using Compze.Internals.SystemBX.IOBX;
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
public class InterprocessEndpointRegistry : IEndpointRegistryAndAnnouncer, ICancellableEndpointRegistry, IEndpointAddressAnnouncerTellingOfASuccessor, IDisposable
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
      Argument.Assert(IsAFileNameOnEverySystem(registryName), $@"A registry's name is part of its file's name, so it must be a file name, with neither '/' nor '\' in it: '{registryName}'.");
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

   ///<summary>Retracts <paramref name="address"/>, which this process announced for the endpoint — what an endpoint does when it stops<br/>
   /// listening. An address announced for the endpoint since stays, in this process or another.</summary>
   public void RetractEndpointAddress(EndpointId endpointId, EndpointAddress address) => RetractEndpointAddress(endpointId, address, ProcessIdentity.OfCurrentProcess);

   ///<summary>Retracts <paramref name="address"/>, which <paramref name="announcingProcess"/> announced for the endpoint. An address<br/>
   /// announced for the endpoint since stays, in this process or another.</summary>
   ///<remarks>A handover of an endpoint starts its new instance before it stops the old one, in a new process or in the same one. The<br/>
   /// new instance announces the endpoint under the same id, replacing the old instance's address, and the old one then stops,<br/>
   /// retracting its own address. Its retraction must leave the new instance's address, or nothing would list the endpoint until the<br/>
   /// new instance announced again.</remarks>
   public void RetractEndpointAddress(EndpointId endpointId, EndpointAddress address, ProcessIdentity announcingProcess) =>
      _sharedState.Update(state => state.Entries.RemoveAll(entry => entry.EndpointId == endpointId.Value && entry.Address == address && entry.AnnouncingProcess == announcingProcess));

   ///<summary>Retracts <paramref name="address"/>, which this process announced for the endpoint, as<br/>
   /// <see cref="RetractEndpointAddress(EndpointId,EndpointAddress)"/> does, and marks the endpoint as handed over to a successor that<br/>
   /// announces it within <paramref name="successorAnnouncesWithin"/>: until then, <see cref="AddressOfAsync"/> waits for the successor.<br/>
   /// The successor's announcement ends the mark. An address announced for the endpoint since stays, and no mark is made: the successor<br/>
   /// is already listed.</summary>
   ///<remarks>The mark outlives the process that made it, which usually exits once it has handed over: it ends when the successor<br/>
   /// announces, or at its time, whichever comes first.</remarks>
   void IEndpointAddressAnnouncerTellingOfASuccessor.RetractEndpointAddressForASuccessor(EndpointId endpointId, EndpointAddress address, TimeSpan successorAnnouncesWithin)
   {
      //wip: the design of the hand-over to a successor, posted for review on topic a784795d1bae4497b6a425c75bfd774a: built on Magnus's go.
      throw new NotImplementedException();
   }

   ///<summary>The address <paramref name="endpoint"/> is announced at, for a client that connects to one endpoint by its<br/>
   /// <see cref="EndpointId"/>, such as one that navigates it with a <see cref="Compze.Tessaging.Typermedia.Client.TypermediaClient"/>.<br/>
   /// While the endpoint is handed over to a successor (<see cref="IEndpoint.HandOverToASuccessorAsync"/>), it waits for the successor<br/>
   /// to announce it, and returns the successor's address. Null when the endpoint isn't announced and isn't handed over, at once, or<br/>
   /// when the successor hasn't announced it by the time the hand-over was to end by.</summary>
   ///<remarks>An endpoint that stops refuses calls only once it has retracted its address. So a client whose call it refused, such as<br/>
   /// with an <see cref="Compze.Tessaging.Typermedia.EndpointStoppingBeforeExecutionException"/>, looks it up again, and that waits for the<br/>
   /// successor, if the endpoint stopped for one.</remarks>
   ///<param name="endpoint">The endpoint to look up.</param>
   ///<param name="cancellationToken">Ends the wait for a successor.</param>
   ///<exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled while it waited for a successor.</exception>
   public Task<EndpointAddress?> AddressOfAsync(EndpointId endpoint, CancellationToken cancellationToken = default)
   {
      //review-naming: AddressOfAsync, which waits through a hand-over to a successor.
      //wip: the design of the hand-over to a successor, posted for review on topic a784795d1bae4497b6a425c75bfd774a: built on Magnus's go.
      throw new NotImplementedException();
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
