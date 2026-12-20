# Nontransactional at-least-once tommand handlers

Use an at-least-once tommand for a step that affects something outside the domain database. For example, an
operation can ask Git to delete a worktree and then report the deletion to the rest of the system.

Declare the request as an `IAtLeastOnceTommand`. Send it through `IUnitOfWorkTommandSender` in the transaction
that records the operation. An exactly-once endpoint binds the tommand to one receiver. A local send also waits
for the sender's commit before the inbox runs it.

Register a plain method and its execution policy on the endpoint that owns the work.

```csharp
endpoint.RegisterNonTransactionalAtLeastOnceTommandHandlers(Worktree.RegisterTommandHandlers);

static void RegisterTommandHandlers(INonTransactionalAtLeastOnceTommandHandlerRegistrar registrar) =>
   registrar.ForTommand<DeleteWorktree, IGitWorktrees>(Delete,
      new TommandExecutionPolicy<DeleteWorktree>
      {
         CancelHandlingAttemptAfter = TimeSpan.FromMinutes(2),
         MaximumConcurrentHandlingAttempts = 4,
         RetryPolicy = RetryPolicy.GiveUpAfter(TimeSpan.FromHours(1)),
         OnGivingUp = (tommand, givingUp) =>
            new TommandHandlerResult(new WorktreeDeletionFailed(tommand.Id, givingUp.Failure.Message))
      });

static TommandHandlerResult Delete(DeleteWorktree tommand, IGitWorktrees worktrees)
{
   worktrees.DeleteIfPresent(tommand.Path);
   return new TommandHandlerResult(new WorktreeDeleted(tommand.Id));
}
```

The registration types are in `Compze.Tessaging.TessageBus.AtLeastOnce`. The built-in `RetryPolicy` is in
`Compze.Tessaging.Endpoints.ExactlyOnce`. The endpoint declaration also provides the overridable
`RegisterNonTransactionalAtLeastOnceTommandHandlers` method.

The inbox commits a claim, then invokes the method in a fresh dependency scope. While the method runs, the
inbox holds no transaction, pooled connection, row lock or ordinary handler slot for it. A synchronous method
runs on a dedicated thread. An asynchronous method returns `Task<TommandHandlerResult>`. Ordinary tessages
continue through their original ordered streams while the step runs. An endpoint that partitions its handling order
runs the tommands its partitioner puts in a partition one at a time, in order: see
[Ordering partitions](ordering-partitions.md).

An outside action can happen before a crash that leaves no committed result. Make the action safe to repeat or
reconcile it against an external receipt using the original tommand identity. The enclosing operation can send
each next step from an exactly-once handler of the previous result. [Tommand handling attempts](tommand-handling-attempts.md)
and [tommand handler results](tommand-handler-results.md) describe the two sides of that boundary.
