using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.AtLeastOnce;

///<summary>Commits the short transitions before and after outside work. Each transition checks the generation and
/// original unhandled inbox row while holding both database locks. The delegate never inherits these locks.</summary>
sealed class TommandExecutionJournal(ITessagingSqlLayer.IInboxSqlLayer sql, TommandRunnerOwnership ownership, IScopeFactory scopes, ITessagingSerializer serializer)
{
   readonly ITessagingSqlLayer.IInboxSqlLayer _sql = sql;
   readonly TommandRunnerOwnership _ownership = ownership;
   readonly IScopeFactory _scopes = scopes;
   readonly ITessagingSerializer _serializer = serializer;
   internal sealed class Claim(AttemptState state, int? previousWithoutOutcome)
   {
      internal AttemptState State { get; } = state;
      internal int? PreviousWithoutOutcome { get; } = previousWithoutOutcome;
   }

   internal async Task<Claim?> ClaimAsync(TessageId id, DateTime now, CancellationToken stopping)
   {
      Claim? granted = null;
      try
      {
         return await _scopes.ExecuteUnitOfWorkAsync<Claim?>(async _ =>
         {
            if(!await LockUnhandledAsync(id, stopping).caf()) return null;
            var previous = await ReadAsync(id, stopping).caf();
            if(previous is { Stage: Phase.AwaitingPolicy } || previous is { Stage: Phase.Retry, DueUtc: {} due } && due > now)
               return new Claim(previous, null);

            State.Assert(previous is not { Stage: Phase.Began } || previous.Generation != _ownership.Generation,
                         () => $"This generation already granted try {previous!.Number} of tommand {id}. Another try cannot start while it might be running.");
            var begun = AttemptState.Begin(_ownership.Generation, previous);
            await _sql.WriteAttemptAsync(id, begun.Serialize(), creating: previous == null, stopping).caf();
            return granted = new Claim(begun, previous?.Stage == Phase.Began ? previous.Number : null);
         }).caf();
      }
      catch(Exception) when(granted != null)
      {
         if(await HasCommittedAsync(id, granted.State).caf()) return granted;
         throw;
      }
   }

   internal Task RecordFailureAsync(TessageId id, AttemptState begun, AttemptState failed) =>
      TransitionAsync(id, begun, failed, async _ =>
      {
         var count = await _sql.RecordFailedTryAsync(id, failed.StackTrace!, failed.Message!, failed.ExceptionType!, failed.FailingTime, CancellationToken.None).caf();
         State.Assert(count == 1);
      });

   internal Task RetryAsync(TessageId id, AttemptState failed, AttemptState retry) =>
      TransitionAsync(id, failed, retry, _ => Task.CompletedTask);

   internal Task CompleteAsync(TransportTessage.InComing input, AttemptState expected, TommandHandlerResult result, DateTime? markedFailedUtc)
   {
      var outputs = new TommandResultToCommit(result, _serializer);
      return TransitionAsync(input.TessageId, expected, null, async scope =>
      {
         await outputs.DeliverWithinAsync(scope).caf();
         var count = markedFailedUtc is {} utc
            ? await _sql.MarkAsFailedAsync(input.TessageId, input.TessageTypeId, null, utc, CancellationToken.None).caf()
            : await _sql.MarkAsSucceededAsync(input.TessageId, CancellationToken.None).caf();
         State.Assert(count == 1);
         if(markedFailedUtc == null) await _sql.ForgetSucceededAttemptAsync(input.TessageId, CancellationToken.None).caf();
      });
   }

   ///<summary>A locking read settles an uncertain commit. If the operation rolled back, its live caller still owns
   /// the failure, decision or result, so retries that same write once. A repeated rollback faults the endpoint with
   /// the original row recoverable. A repeated lost reply is settled too.</summary>
   async Task TransitionAsync(TessageId id, AttemptState expected, AttemptState? next, Func<IUnitOfWorkResolver, Task> work)
   {
      for(var attempt = 1; ; attempt++)
      {
         try
         {
            await _scopes.ExecuteUnitOfWorkAsync(async scope =>
            {
               State.Assert(await LockUnhandledAsync(id, CancellationToken.None).caf());
               var current = await ReadAsync(id, CancellationToken.None).caf();
               State.Assert(expected.IsSameTransitionAs(current), () => $"Tommand {id} no longer has try {expected.Number} in phase {expected.Stage}.");
               await work(scope).caf();
               if(next != null) await _sql.WriteAttemptAsync(id, next.Serialize(), creating: false, CancellationToken.None).caf();
            }).caf();
            return;
         }
         catch(Exception)
         {
            if(await HasCommittedAsync(id, next).caf()) return;
            if(attempt == 2) throw;
         }
      }
   }

   Task<bool> HasCommittedAsync(TessageId id, AttemptState? next) =>
      _scopes.ExecuteUnitOfWorkAsync(async _ =>
      {
         if(!await LockUnhandledAsync(id, CancellationToken.None).caf()) return next == null;
         return next != null && next.IsSameTransitionAs(await ReadAsync(id, CancellationToken.None).caf());
      });

   async Task<bool> LockUnhandledAsync(TessageId id, CancellationToken token)
   {
      await _ownership.AssertCurrentInTransactionAsync(token).caf();
      return await _sql.TryClaimForHandlingAsync(id, token).caf();
   }

   async Task<AttemptState?> ReadAsync(TessageId id, CancellationToken token) =>
      AttemptState.Read(await _sql.ReadAttemptAsync(id, token).caf());
}
