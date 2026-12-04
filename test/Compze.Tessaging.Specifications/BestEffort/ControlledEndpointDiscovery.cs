using Compze.Tessaging.Endpoints.Discovery;
using Compze.Threading;

namespace Compze.Tessaging.Specifications.BestEffort;

///<summary>A registry for one endpoint. A change completes when that endpoint has read the new membership and
/// come back to wait for its next change.</summary>
sealed class ControlledEndpointDiscovery : IEndpointRegistry, IDisposable
{
   readonly IMonitor _monitor = IMonitor.New();
   readonly AutoResetEvent _changed = new(false);
   EndpointAddress[] _addresses = [];
   TaskCompletionSource? _nextRead;
   TaskCompletionSource? _membershipRead;

   internal Task DiscoverAsync(params EndpointAddress[] addresses) => _monitor.Locked(() =>
   {
      _addresses = addresses;
      _nextRead = new(TaskCreationOptions.RunContinuationsAsynchronously);
      _changed.Set();
      return _nextRead.Task.WaitAsync(TimeSpan.FromSeconds(30));
   });

   public IEnumerable<EndpointAddress> ServerEndpointAddresses => _monitor.Locked(() =>
   {
      _membershipRead = _nextRead;
      _nextRead = null;
      return _addresses;
   });

   public void AwaitPossibleMembershipChange(TimeSpan timeout, CancellationToken cancellationToken)
   {
      _monitor.Locked(() => _membershipRead?.TrySetResult());
      WaitHandle.WaitAny([_changed, cancellationToken.WaitHandle], timeout);
   }

   public void Dispose() => _changed.Dispose();
}
