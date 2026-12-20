using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Compze.Hosting.AcrossMachines._private;
using Compze.Internals.Logging;
using Compze.Tessaging._internal.Transport;
using Compze.Tessaging._internal.Transport.Tcp;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Threading;
using Compze.Threading.ResourceAccess;
using Compze.Threading.Tasks;

namespace Compze.Hosting.AcrossMachines;

///<summary>The across-machines <see cref="IEndpointRegistry"/> and <see cref="IEndpointAddressAnnouncer"/>: a registry hosted<br/>
/// by an <see cref="EndpointRegistryServer"/>, as one process sees it. The process's endpoints announce through it the<br/>
/// addresses they listen at, and it lists what every process that opened the registry of the same name on the same server<br/>
/// announced. Nothing but the server's address is configured.</summary>
///<remarks>It maintains one connection to the server, in the background, for as long as it lives. What the process announces<br/>
/// is in the registry while that connection lasts, so the process's end, or its machine vanishing, takes its addresses<br/>
/// out of the registry: see <see cref="EndpointRegistryServer"/>.</remarks>
///<remarks>It connects and converses with blocking calls only, on two threads of its own, one receiving and one sending, so that<br/>
/// it needs no thread-pool thread: it comes to list the server's endpoints while every thread of the pool is busy, such as<br/>
/// with synchronous callers that wait for what it lists.</remarks>
///<remarks>While it has no connection to the server it lists nothing, since nothing then indicates which endpoints are up, and<br/>
/// it keeps trying to connect. That is also how it starts: it can be opened, and announced to, before the server exists.<br/>
/// Once connected it announces everything that was announced to it, and lists what the server reports to it. A router waiting<br/>
/// in <see cref="AwaitPossibleMembershipChange"/> wakes when what it lists changes.</remarks>
public sealed class NetworkEndpointRegistry : IEndpointRegistryAndAnnouncer, IAsyncDisposable
{
   //review-naming: NetworkEndpointRegistry, as the name beside InterprocessEndpointRegistry of the registry that reaches across machines. Chosen without asking.
   static readonly TimeSpan PauseBetweenAttemptsToConnect = TimeSpan.FromSeconds(1);

   readonly string _registryName;
   readonly EndPoint _registryServerListensAt;
   readonly IAwaitableThreadShared<Participation> _participation = IAwaitableThreadShared.New(new Participation());
   readonly CancellationTokenSource _disposing = new();
   readonly Task _participating;
   ///<summary>Reports to the log the attempts to connect that find the server not there once per run of them, rather than at every<br/>
   /// attempt, every <see cref="PauseBetweenAttemptsToConnect"/>: the first, and each later one that fails another way.</summary>
   readonly IFailuresReportedOncePerRun _attemptsThatFindTheServerNotThere;

   ///<summary>Opens the registry named <paramref name="registryName"/> on the <see cref="EndpointRegistryServer"/> that<br/>
   /// listens at <paramref name="registryServerListensAt"/>: an <see cref="IPEndPoint"/>, or a <see cref="DnsEndPoint"/> for a<br/>
   /// server known by its host name. Returns at once, and connects in the background.</summary>
   public static NetworkEndpointRegistry OpenOnServerAt(string registryName, EndPoint registryServerListensAt) => new(registryName, registryServerListensAt);

   NetworkEndpointRegistry(string registryName, EndPoint registryServerListensAt)
   {
      _registryName = registryName;
      _registryServerListensAt = registryServerListensAt;
      _attemptsThatFindTheServerNotThere = IFailuresReportedOncePerRun.New(failure => this.Log().Warning($"The registry '{_registryName}' has no connection to its registry server at {_registryServerListensAt}: {WhyTheServerIsNotThere(failure)}. It lists no endpoints until it has one, and tries to connect every {PauseBetweenAttemptsToConnect.TotalSeconds} s; the log reports again only an attempt that fails another way."));
      _participating = Task.RunOnDedicatedThreadAsync(ParticipateUntilDisposed);
   }

   ///<summary>The addresses of every endpoint announced in the registry by a process the server is connected to. None while<br/>
   /// this registry has no connection to the server.</summary>
   public IEnumerable<EndpointAddress> ServerEndpointAddresses => _participation.Read(it => it.Membership.ToList());

   ///<summary>Blocks until the registry's membership differs from what it is when the wait begins, <paramref name="timeout"/><br/>
   /// elapses, or <paramref name="cancellationToken"/> is cancelled. The server reports every change as it happens, the<br/>
   /// end of another process among them, so a waiting router reconciles at network latency.</summary>
   public void AwaitPossibleMembershipChange(TimeSpan timeout, CancellationToken cancellationToken)
   {
      var membershipAtStart = _participation.Read(it => it.Membership.ToHashSet());
      try
      {
         _participation.TryAwait(it => !it.Membership.SetEquals(membershipAtStart), cancellationToken, new WaitTimeout(timeout));
      }
      catch(OperationCanceledException) //Cancellation is the caller stopping its reconciliation — one of this method's three return conditions, not a failure.
      {
      }
   }

   ///<summary>Announces that the endpoint listens at <paramref name="address"/>, replacing any address it announced before.<br/>
   /// Returns at once: the server is notified in the background, now or once it is reached.</summary>
   public void AnnounceEndpointAddress(EndpointId endpointId, EndpointAddress address) => _participation.Update(it => it.Announce(endpointId, address));

   ///<summary>Retracts <paramref name="address"/>, which this process announced for the endpoint — what an endpoint does when it<br/>
   /// stops listening. An address the process announced for the endpoint since stays, such as that of a newer instance of the<br/>
   /// endpoint, started before this one stopped. Returns at once: the server is notified in the background.</summary>
   public void RetractEndpointAddress(EndpointId endpointId, EndpointAddress address) => _participation.Update(it => it.Retract(endpointId, address));

   ///<summary>Ends the connection to the server, which takes what this process announced out of the registry.</summary>
   public async ValueTask DisposeAsync()
   {
      if(_disposing.IsCancellationRequested) return; //Disposed before.
      await _disposing.CancelAsync().caf(); //Closes the connection, or the socket being connected: the registry's threads may be blocked in either.
      await _participating.caf();
      _disposing.Dispose();
   }

   ///<summary>Converses with the server, on the registry's thread, until the registry is disposed: connects, converses over the<br/>
   /// connection until it ends, and connects again after a pause, for as long as it lives.</summary>
   void ParticipateUntilDisposed()
   {
      while(!_disposing.IsCancellationRequested)
      {
         try
         {
            ParticipateOverOneConnection();
         }
         catch(OperationCanceledException) when(_disposing.IsCancellationRequested) //This registry is being disposed.
         {
            return;
         }
         catch(ObjectDisposedException) when(_disposing.IsCancellationRequested) //Disposing this registry closed the connection under a send or a receive.
         {
            return;
         }
         catch(SocketException noConnection) //Nothing listens at the address, or the network has no way to it.
         {
            NoteThatTheServerIsNotThere(noConnection);
         }
         catch(IOException connectionEnded) //The server stopped or its process ended, or its machine vanished and the operating system gave the connection up.
         {
            NoteThatTheServerIsNotThere(connectionEnded);
         }
         catch(TimeoutException nothingAnswered) //Nothing answered the connect: the server's machine is not there, or a firewall drops the connect.
         {
            NoteThatTheServerIsNotThere(nothingAnswered);
         }

         _disposing.Token.WaitHandle.WaitOne(PauseBetweenAttemptsToConnect);
      }
   }

   ///<summary>Connects to the server and converses with it until the connection ends, or this registry is disposed.<br/>
   /// The membership is what the server reports for as long as the conversation lasts, and nothing after it.</summary>
   void ParticipateOverOneConnection()
   {
      using var connection = new RegistryConnection(StreamConnectedToTheServer());
      using var closeOnDisposal = _disposing.Token.Register(connection.Dispose); //Ends a blocking read or write under way.
      try
      {
         connection.SendRegistryName(_registryName);
         NoteThatTheServerIsThere();
         connection.RunBothDirectionsUntilEitherEnds(sending: connectionEnds => SendAnnouncementsWheneverTheyChange(connection, connectionEnds),
                                                     receiving: connectionEnds => ReceiveMembership(connection, connectionEnds),
                                                     _disposing.Token);
      }
      finally
      {
         _participation.Update(it => it.MembershipIsNoLongerKnown());
      }
   }

   Stream StreamConnectedToTheServer() =>
      TcpConnection.StreamOver(TcpConnection.Connect(_registryServerListensAt, VanishedMachineDetection.PatienceForTheConnect, _disposing.Token));

   void SendAnnouncementsWheneverTheyChange(RegistryConnection connection, CancellationToken connectionEnds)
   {
      long? versionSent = null;
      while(!connectionEnds.IsCancellationRequested)
         versionSent = SendAnnouncementsOnceTheyAreOfAnotherVersionThan(versionSent, connection, connectionEnds);
   }

   ///<summary>Waits until what this process announces is of another version than <paramref name="versionSent"/>, sends it,<br/>
   /// and returns the version it sent. Sends at once when nothing was sent before.</summary>
   long SendAnnouncementsOnceTheyAreOfAnotherVersionThan(long? versionSent, RegistryConnection connection, CancellationToken connectionEnds)
   {
      var (announcements, version) = _participation.ReadWhen(it => it.AnnouncementsVersion != versionSent,
                                                             it => (it.Announcements, it.AnnouncementsVersion),
                                                             connectionEnds);
      connection.SendAnnouncements(announcements);
      return version;
   }

   void ReceiveMembership(RegistryConnection connection, CancellationToken connectionEnds)
   {
      while(!connectionEnds.IsCancellationRequested)
      {
         var membership = connection.ReceiveAnnouncements();
         _participation.Update(it => it.MembershipIs(membership));
      }
   }

   ///<summary>Reports that an attempt found the server not there, failing with <paramref name="failure"/>, once per run of such attempts<br/>
   /// (<see cref="_attemptsThatFindTheServerNotThere"/>). Reports nothing while this registry is being disposed: what ends its<br/>
   /// connection then is the disposal, which says nothing of the server.</summary>
   void NoteThatTheServerIsNotThere(Exception failure)
   {
      if(_disposing.IsCancellationRequested) return;
      _attemptsThatFindTheServerNotThere.Report(failure);
   }

   ///<summary>Why an attempt that failed with <paramref name="failure"/> found the server not there, for the log.</summary>
   static string WhyTheServerIsNotThere(Exception failure) => failure switch
   {
      SocketException => $"no connection could be made: {failure.Message}",
      IOException => $"the connection ended: {failure.Message}",
      TimeoutException => $"nothing responded to a connect within {VanishedMachineDetection.PatienceForTheConnect.TotalSeconds:0} seconds",
      _ => throw new UnreachableException($"An attempt to connect that failed with {failure.GetType()} isn't one that finds the server not there.")
   };

   void NoteThatTheServerIsThere()
   {
      _attemptsThatFindTheServerNotThere.ARoundSucceeded();
      this.Log().Info($"The registry '{_registryName}' is connected to its registry server at {_registryServerListensAt}.");
   }

   ///<summary>This process's participation in the registry: what it announces there, and the registry's membership as the<br/>
   /// server last reported it.</summary>
   sealed class Participation
   {
      readonly Dictionary<EndpointId, EndpointAddress> _announcedAddressByEndpoint = new();

      ///<summary>Changes whenever what is announced does: what the sending of announcements compares with the version it sent last.</summary>
      internal long AnnouncementsVersion { get; private set; }

      internal IReadOnlyList<EndpointAnnouncement> Announcements => [.._announcedAddressByEndpoint.Select(it => new EndpointAnnouncement(it.Key, it.Value))];

      ///<summary>The addresses announced in the registry by every process the server is connected to. Empty while it is not known.</summary>
      internal HashSet<EndpointAddress> Membership { get; private set; } = [];

      internal void Announce(EndpointId endpointId, EndpointAddress address)
      {
         _announcedAddressByEndpoint[endpointId] = address;
         AnnouncementsVersion++;
      }

      internal void Retract(EndpointId endpointId, EndpointAddress address)
      {
         if(!IsAnnouncedAt(endpointId, address)) return;
         _announcedAddressByEndpoint.Remove(endpointId);
         AnnouncementsVersion++;
      }

      bool IsAnnouncedAt(EndpointId endpointId, EndpointAddress address) =>
         _announcedAddressByEndpoint.TryGetValue(endpointId, out var announcedAddress) && announcedAddress == address;

      internal void MembershipIs(IReadOnlyList<EndpointAnnouncement> everythingAnnouncedInTheRegistry) => Membership = [..everythingAnnouncedInTheRegistry.Select(it => it.Address)];

      internal void MembershipIsNoLongerKnown() => Membership = [];
   }
}
