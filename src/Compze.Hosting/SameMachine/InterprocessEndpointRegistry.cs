using System.Text;
using Compze.Contracts;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Endpoints.Discovery._internal;
using Compze.Internals.SystemBX.DiagnosticsBX;
using Compze.Internals.SystemBX.IOBX;
using Compze.Threading.Interprocess.ResourceAccess;
using Compze.Threading;
using Compze.Threading.Tasks;

namespace Compze.Hosting.SameMachine;

///<summary>The same-machine <see cref="IEndpointRegistry"/> and <see cref="IEndpointAddressAnnouncer"/>: endpoints announce the<br/>
/// address they listen on, and every process on the machine that opens the registry — same name, same directory — sees it. Backed by<br/>
/// an <see cref="IInterprocessObject{T}"/>, so announcements are immediately visible across processes with no server or configuration,<br/>
/// survive process restarts, and signal every waiting reader the moment they land: a router blocked in<br/>
/// <see cref="AwaitPossibleMembershipChange"/> — in any process sharing the registry — wakes and reconciles at signal latency<br/>
/// (tens of milliseconds at most) when an endpoint announces or retracts, instead of waiting out its periodic pass.</summary>
///<remarks>The backing file outlives crashed processes by design, and a crashed process's addresses must never be routed to — so every<br/>
/// announcement records the <see cref="ProcessIdentity"/> of its announcing process, addresses whose announcing process is no longer running<br/>
/// are invisible to readers, and each announcement prunes them from the file.</remarks>
///<remarks>An endpoint that stops for a successor (<see cref="IEndpoint.HandOverToSuccessorAsync"/>) leaves a mark of its handover in<br/>
/// place of its address, until the successor announces the endpoint or the time it has for it has passed. A client that looks the endpoint<br/>
/// up meanwhile, with <see cref="GetAddressAsync"/>, waits for the successor.</remarks>
///<remarks>Each discovery format has its own registry. During a format-changing upgrade, endpoints using different formats cannot discover<br/>
/// one another. Once they share the format again, exactly-once delivery resumes from their durable outbox and inbox positions.</remarks>
public class InterprocessEndpointRegistry : IEndpointRegistryAndAnnouncer, ICancellableEndpointRegistry, IHandoverAwareEndpointAddressAnnouncer, IDisposable
{
   ///<summary>The version of the discovery format, part of the registry's file name. v2 is the first whose lock is named by its file: a process<br/>
   /// of an earlier version takes another lock over the same file, so it must not share it. v3 holds the handovers to a successor.</summary>
   ///<remarks>The file's name also holds the <see cref="IInterprocessObject.FileFormatVersion"/> of the Compze.Threading.Interprocess that the<br/>
   /// process runs on, which versions of other file formats reject: each file format has a registry of its own.</remarks>
   const string FormatVersion = "v3";
   const int MaxRegistryBytes = 64 * 1024;
   const string RegistryFilesFolderName = "InterprocessEndpointRegistry"; //Not nameof so that code refactoring does not break storage
   readonly IInterprocessObject<RegistryState> _sharedState;
   readonly TimeProvider _clock;
   DateTime UtcNow => _clock.GetUtcNow().UtcDateTime;

   ///<summary>Opens — creating it if it does not yet exist — the registry named <paramref name="registryName"/> in <paramref name="directory"/>,<br/>
   /// shared with every process on the machine that opens the same name and directory. The name and directory ARE the application-suite<br/>
   /// boundary: processes that should discover each other's endpoints open the same registry; unrelated applications use their own.<br/>
   /// The name is part of the name of the registry's file, so it must be a file name, with neither <c>/</c> nor <c>\</c> in it.</summary>
   public static InterprocessEndpointRegistry OpenOrCreate(string registryName, DirectoryInfo directory)
   {
      //review-naming: OpenOrCreate, which was OpenOrCreateSessionLocal: every process on the machine that opens the registry shares it now,
      //   whichever login session it is in.
      return OpenOrCreate(registryName, directory, TimeProvider.System);
   }

   ///<summary>Opens the registry as <see cref="OpenOrCreate(string, DirectoryInfo)"/> does. The <paramref name="clock"/> times<br/>
   /// membership waits and the handover to a successor. Every participant opening this registry must agree on UTC and<br/>
   /// advance time together, because a handover stores the instant at which the successor is due.</summary>
   ///<remarks>Use a separate directory or registry for each simulation. A stopped clock still lets another participant's<br/>
   /// announcement wake a waiting client.</remarks>
   public static InterprocessEndpointRegistry OpenOrCreate(string registryName, DirectoryInfo directory, TimeProvider clock) =>
      new(registryName, directory, clock);

   InterprocessEndpointRegistry(string registryName, DirectoryInfo directory, TimeProvider clock)
   {
      Argument.NotNull(clock);
      _clock = clock;
      Argument.Assert(IsPortableFileName(registryName), $@"A registry's name is part of its file's name, so it must be a file name, with neither '/' nor '\' in it: '{registryName}'.");
      _sharedState = IInterprocessObject.NewGlobal(directory.CreateSubdirectory(RegistryFilesFolderName).File($"{registryName}_{FormatVersion}_f{IInterprocessObject.FileFormatVersion}.mmf"),
                                                   new RegistryState.Serializer(),
                                                   createDefault: () => new RegistryState(),
                                                   MaxRegistryBytes,
                                                   clock);

      static bool IsPortableFileName(string name) => !string.IsNullOrWhiteSpace(name) && name.IndexOfAny([..Path.GetInvalidFileNameChars(), '\\', '/']) < 0;
   }

   ///<summary>The addresses of every announced endpoint whose announcing process is still running.</summary>
   public IEnumerable<EndpointAddress> ServerEndpointAddresses => ReadServerEndpointAddresses(CancellationToken.None);

   IEnumerable<EndpointAddress> ICancellableEndpointRegistry.ReadServerEndpointAddresses(CancellationToken cancellationToken) => ReadServerEndpointAddresses(cancellationToken);

   IEnumerable<EndpointAddress> ReadServerEndpointAddresses(CancellationToken cancellationToken) =>
      _sharedState.Read(state => state.LiveAddresses.DistinctBy(address => address.Uri.AbsoluteUri).ToList(), cancellationToken);

   ///<summary>Blocks until the registry's live membership differs from what it is when the wait begins, <paramref name="timeout"/><br/>
   /// elapses, or <paramref name="cancellationToken"/> is cancelled. Every announcement and retraction — from any process sharing<br/>
   /// the registry — raises the backing <see cref="IInterprocessObject{T}"/>'s cross-process signal, and the membership condition is<br/>
   /// re-read on each signal; a write that leaves membership unchanged (an endpoint re-announcing its existing address) keeps waiting.<br/>
   /// A crashed process raises no signal — its addresses just stop being listed — which is one reason the caller's periodic pass exists.</summary>
   public void AwaitPossibleMembershipChange(TimeSpan timeout, CancellationToken cancellationToken)
   {
      try
      {
         var membershipAtStart = _sharedState.Read(GetLiveAddressUris, cancellationToken);
         _sharedState.TryAwait(state => !GetLiveAddressUris(state).SetEquals(membershipAtStart), cancellationToken, new WaitTimeout(timeout));
      }
      catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested) //Cancellation is the caller stopping its reconciliation — one of this method's three return conditions, not a failure.
      {
      }
   }

   ///<summary>The address uris of every announced endpoint whose announcing process is still running — the registry's membership as readers see it.</summary>
   static HashSet<string> GetLiveAddressUris(RegistryState state) =>
      [..state.LiveAddresses.Select(address => address.Uri.AbsoluteUri)];

   ///<summary>Announces <paramref name="address"/> as where the endpoint listens, on behalf of this process.</summary>
   public void AnnounceEndpointAddress(EndpointId endpointId, EndpointAddress address) => AnnounceEndpointAddress(endpointId, address, ProcessIdentity.OfCurrentProcess);

   ///<summary>Announces <paramref name="address"/> as where the endpoint listens, replacing any address the endpoint announced before,<br/>
   /// and ending a handover of the endpoint to this, its successor. Also prunes every announcement whose announcing process has exited,<br/>
   /// and every handover whose time has passed — announcement is the registry's self-cleaning moment.</summary>
   public void AnnounceEndpointAddress(EndpointId endpointId, EndpointAddress address, ProcessIdentity announcingProcess) =>
      _sharedState.Update(state => state.Announce(endpointId.Value, address, announcingProcess, UtcNow));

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
      _sharedState.Update(state => state.Retract(endpointId.Value, address, announcingProcess));

   ///<summary>Retracts <paramref name="address"/>, which this process announced for the endpoint, as<br/>
   /// <see cref="RetractEndpointAddress(EndpointId,EndpointAddress)"/> does, and marks the endpoint as handed over to a successor that<br/>
   /// announces it within <paramref name="successorAnnouncementTimeout"/>: until then, <see cref="GetAddressAsync"/> waits for the successor.<br/>
   /// The successor's announcement ends the mark. An address announced for the endpoint since stays, and no mark is made: the successor<br/>
   /// is already listed.</summary>
   ///<remarks>The mark outlives the process that made it, which usually exits once it has handed over: it ends when the successor<br/>
   /// announces, or at its time, whichever comes first.</remarks>
   void IHandoverAwareEndpointAddressAnnouncer.RetractEndpointAddressForSuccessor(EndpointId endpointId, EndpointAddress address, TimeSpan successorAnnouncementTimeout)
   {
      var now = UtcNow;
      var successorAnnouncementDeadline = DateTime.MaxValue - now > successorAnnouncementTimeout ? now + successorAnnouncementTimeout : DateTime.MaxValue;
      _sharedState.Update(state => state.RetractForSuccessor(endpointId.Value, address, ProcessIdentity.OfCurrentProcess, successorAnnouncementDeadline, now));
   }

   ///<summary>The address <paramref name="endpoint"/> is announced at, for a client that connects to one endpoint by its<br/>
   /// <see cref="EndpointId"/>, such as one that navigates it with a <see cref="Compze.Tessaging.Typermedia.Client.TypermediaClient"/>.<br/>
   /// While the endpoint is handed over to a successor (<see cref="IEndpoint.HandOverToSuccessorAsync"/>), it waits for the successor<br/>
   /// to announce it, and returns the successor's address. Null when the endpoint isn't announced and isn't handed over, at once, or<br/>
   /// when the successor hasn't announced it by the time the handover was to end by.</summary>
   ///<remarks>An endpoint that stops rejects calls only once it has retracted its address. So a client whose call it rejected, such as<br/>
   /// with an <see cref="Compze.Tessaging.Typermedia.EndpointStoppingBeforeExecutionException"/>, looks it up again, and that waits for the<br/>
   /// successor, if the endpoint stopped for one.</remarks>
   ///<param name="endpoint">The endpoint to look up.</param>
   ///<param name="cancellationToken">Ends the wait for a successor.</param>
   ///<exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled while it waited for a successor.</exception>
   public async Task<EndpointAddress?> GetAddressAsync(EndpointId endpoint, CancellationToken cancellationToken = default)
   {
      while(true)
      {
         var (address, handoverDeadline) = _sharedState.Read(state => (state.FindLiveAddress(endpoint.Value), state.FindHandoverDeadline(endpoint.Value)), cancellationToken);
         if(address != null) return address;
         if(handoverDeadline - UtcNow is not {} remainingHandoverTime || remainingHandoverTime <= TimeSpan.Zero) return null;
         await _sharedState.TryAwaitAsync(CanResumeLookup, cancellationToken, new WaitTimeout(remainingHandoverTime)).caf();

         bool CanResumeLookup(RegistryState state) =>
            state.FindLiveAddress(endpoint.Value) != null || state.FindHandoverDeadline(endpoint.Value) != handoverDeadline || UtcNow >= handoverDeadline;
      }
   }

   ///<summary>Deletes the backing file from disk, destroying the registry for every process sharing it.</summary>
   public void Delete() => _sharedState.Delete();

   public void Dispose() => _sharedState.Dispose();

   ///<summary>What the registry's file holds: each endpoint's announced address, and each handover of an endpoint to a successor.</summary>
   class RegistryState
   {
      readonly List<Announcement> _announcements = [];
      readonly List<Handover> _handovers = [];

      ///<summary>The addresses announced by processes that still run.</summary>
      internal IEnumerable<EndpointAddress> LiveAddresses => _announcements.Where(it => it.AnnouncingProcess.IsCurrentlyRunning).Select(it => it.Address);

      ///<summary>The address the endpoint whose id is <paramref name="endpointId"/> is announced at by a process that still runs, if any.</summary>
      internal EndpointAddress? FindLiveAddress(Guid endpointId) =>
         _announcements.FirstOrDefault(it => it.EndpointId == endpointId && it.AnnouncingProcess.IsCurrentlyRunning)?.Address;

      ///<summary>When the handover of the endpoint whose id is <paramref name="endpointId"/> to a successor ends at the latest, if one is<br/>
      /// marked, whether or not that time has passed.</summary>
      internal DateTime? FindHandoverDeadline(Guid endpointId) => _handovers.FirstOrDefault(it => it.EndpointId == endpointId)?.SuccessorAnnouncesBy;

      ///<summary>Announces the endpoint at <paramref name="address"/>, replacing its announcement and ending its handover, if any, and<br/>
      /// prunes the announcements of processes that have exited and the handovers that ended by <paramref name="now"/>.</summary>
      internal void Announce(Guid endpointId, EndpointAddress address, ProcessIdentity announcingProcess, DateTime now)
      {
         _announcements.RemoveAll(it => it.EndpointId == endpointId || !it.AnnouncingProcess.IsCurrentlyRunning);
         _handovers.RemoveAll(it => it.EndpointId == endpointId || it.HasEndedBy(now));
         _announcements.Add(new Announcement(endpointId, address, announcingProcess));
      }

      ///<summary>Retracts the endpoint's announcement at <paramref name="address"/> by <paramref name="announcingProcess"/>, if it is still the<br/>
      /// endpoint's announcement, and returns whether it was.</summary>
      internal bool Retract(Guid endpointId, EndpointAddress address, ProcessIdentity announcingProcess) =>
         _announcements.RemoveAll(it => it.EndpointId == endpointId && it.Address == address && it.AnnouncingProcess == announcingProcess) > 0;

      ///<summary>Retracts as <see cref="Retract"/> does, and, if it retracted the announcement, marks the endpoint as handed over to a successor<br/>
      /// that announces it by <paramref name="successorAnnouncementDeadline"/>, pruning the handovers that ended by <paramref name="now"/>.</summary>
      internal void RetractForSuccessor(Guid endpointId, EndpointAddress address, ProcessIdentity announcingProcess, DateTime successorAnnouncementDeadline, DateTime now)
      {
         if(!Retract(endpointId, address, announcingProcess)) return;
         _handovers.RemoveAll(it => it.EndpointId == endpointId || it.HasEndedBy(now));
         _handovers.Add(new Handover(endpointId, successorAnnouncementDeadline));
      }

      class Announcement(Guid endpointId, EndpointAddress address, ProcessIdentity announcingProcess)
      {
         internal Guid EndpointId { get; } = endpointId;
         internal EndpointAddress Address { get; } = address;
         internal ProcessIdentity AnnouncingProcess { get; } = announcingProcess;
      }

      ///<summary>The handover of an endpoint to a successor, which announces the endpoint by <see cref="SuccessorAnnouncesBy"/> at the latest.</summary>
      class Handover(Guid endpointId, DateTime successorAnnouncesBy)
      {
         internal Guid EndpointId { get; } = endpointId;
         internal DateTime SuccessorAnnouncesBy { get; } = successorAnnouncesBy;
         internal bool HasEndedBy(DateTime now) => SuccessorAnnouncesBy <= now;
      }

      internal class Serializer : IInterprocessObjectSerializer<RegistryState>
      {
         public byte[] Serialize(RegistryState instance)
         {
            using var buffer = new MemoryStream();
            using var writer = new BinaryWriter(buffer, Encoding.UTF8);
            writer.Write(instance._announcements.Count);
            foreach(var announcement in instance._announcements)
            {
               writer.Write(announcement.EndpointId.ToByteArray());
               writer.Write(announcement.Address.Uri.AbsoluteUri);
               writer.Write(announcement.AnnouncingProcess.ProcessId);
               writer.Write(announcement.AnnouncingProcess.StartTime.Ticks);
            }

            writer.Write(instance._handovers.Count);
            foreach(var handover in instance._handovers)
            {
               writer.Write(handover.EndpointId.ToByteArray());
               writer.Write(handover.SuccessorAnnouncesBy.Ticks);
            }

            writer.Flush();
            return buffer.ToArray();
         }

         public RegistryState Deserialize(byte[] data)
         {
            using var buffer = new MemoryStream(data);
            using var reader = new BinaryReader(buffer, Encoding.UTF8);
            var state = new RegistryState();
            var announcementCount = ReadCount(reader, "announcements");
            for(var index = 0; index < announcementCount; index++)
            {
               state._announcements.Add(new Announcement(endpointId: new Guid(reader.ReadBytes(16)),
                                                          address: new EndpointAddress(new Uri(reader.ReadString(), UriKind.Absolute)),
                                                          announcingProcess: new ProcessIdentity(reader.ReadInt32(), new DateTime(reader.ReadInt64(), DateTimeKind.Utc))));
            }

            var handoverCount = ReadCount(reader, "handovers");
            for(var index = 0; index < handoverCount; index++)
               state._handovers.Add(new Handover(endpointId: new Guid(reader.ReadBytes(16)), successorAnnouncesBy: new DateTime(reader.ReadInt64(), DateTimeKind.Utc)));

            if(buffer.Position != buffer.Length) throw new InvalidDataException("The registry has data after its last handover.");
            return state;
         }

         static int ReadCount(BinaryReader reader, string itemDescription)
         {
            var count = reader.ReadInt32();
            if(count < 0) throw new InvalidDataException($"The registry declares a negative number of {itemDescription} ({count}).");
            return count;
         }
      }
   }
}
