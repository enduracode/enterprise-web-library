# Transactions and retrieval caching

Read this reference for database-operation implementation or review, alongside
the applicable subsystem reference. For table-specific caching configuration and
filtering APIs, read [table retrievals](Table%20Retrievals.md).

Use automatic database connection management by default throughout application
code, including services and console apps. Existing service code using
`ExecuteWithConnectionOpen` and `ExecuteInTransaction` is legacy, not a pattern
to copy into new code. Manual connection/transaction management requires a
concrete task-specific reason.

EWL's normal data-access model uses a consistent database snapshot for the
unit of work. `AutomaticDatabaseConnectionManager` owns a `DataAccessState`
and lazily opens connections and begins automatic transactions. SQL Server
transactions explicitly use `IsolationLevel.Snapshot`, so the database must
support/enable snapshot isolation; Oracle uses Serializable. Do not confuse
SQL Server SNAPSHOT with statement-level read-committed snapshot isolation.

In web applications, each request has a connection manager and data-access
state. The framework generally manages cache and transaction boundaries:

- Reads during normal request processing share the database transaction's
  snapshot. Re-executing a SELECT, bypassing a retrieval cache, or resetting
  that cache does **not** obtain newer commits from other transactions.
- All modifications belong in the framework's modification phase. Reads,
  validation, and authorization checks do not universally need to be moved
  there for “freshness”; they operate against the same snapshot.
- The framework disables retrieval caching during modifications and resets
  it afterward. This prevents cached pre-modification values from hiding
  the transaction's **own writes**; it does not refresh the database snapshot.
- Entering/exiting the modification phase uses nested transaction/savepoint
  handling, not a new snapshot or an early outer commit.
- The state object's lifetime is coordinated with transactions, but is not
  strictly one object per transaction. It may survive framework-managed
  commit/rollback boundaries, at which the framework resets caches. Multiple
  databases have separate transactions, not one globally atomic snapshot.

Use the default cached phase for reads that do not need to happen during
modification. It already has caching enabled and does not need a manual cache
block or reset.

During the modification phase, use `DataAccessState.Current.ExecuteWithCache`
for operations that may query the database and do not write to it. Start the
region after any writes those operations need to see, and keep database writes
outside the region. For example, after inserting a row, retrieve it, render a
notification, and call `EmailStatics.SendEmailWithDefaultFromAddress` inside the
same cache region. The call can look up the default sender and queues delivery;
it does not write to the database. Delivery still happens after commit.

`ExecuteWithCache` enables caching within the current transaction. It does not
start a new transaction or refresh its snapshot. Nested cache blocks reuse the
existing cache. Do not reuse cached results across transaction boundaries.

Stored procedures, raw SQL, and external-process writes do not independently
invalidate arbitrary generated query caches. Use the normal modification
lifecycle rather than inventing a cache invalidation layer. A legacy HTTP
request or supplemental connection has its own transaction: it cannot see
the caller's uncommitted inserts, and its commits do not refresh the caller's
existing snapshot. Treat that as transaction/workflow design, not a reason
to use handwritten retrievals. Snapshot isolation and cached reads do not
by themselves enforce every concurrency invariant; use the appropriate
database constraints and transactional design rather than repeated “fresh”
checks within the same snapshot.

## Automatic transactions in services and console apps

For standalone operations, use
`AutomaticDatabaseConnectionManager.ExecuteWithAutomaticDatabaseConnections`.
Place this scope outside existing manually opened connection blocks; it owns
its own data-access state and lazily opens and cleans up its connections and
transactions. In framework-managed contexts such as web requests, use the
existing manager rather than creating a nested one.

Perform reads and message construction directly in the automatic scope, where
retrieval caching is enabled by default. Use narrow
`AutomaticDatabaseConnectionManager.Current.ExecuteWithModificationsEnabled`
calls for database modifications or calls that queue external effects. Avoid
wrapping an entire read-oriented operation in a modification scope and then
explicitly re-enabling caching merely for its reads.

```csharp
AutomaticDatabaseConnectionManager.ExecuteWithAutomaticDatabaseConnections( () => {
	var message = createReportMessage();

	AutomaticDatabaseConnectionManager.Current.ExecuteWithModificationsEnabled(
		() => EmailStatics.SendEmailWithDefaultFromAddress( message ) );
} );
```

Normal EWL email sending automatically queues delivery when an automatic
manager exists. The send call must run with modifications enabled even when
there are no database writes, because registering the non-transactional action
requires that phase. Actual delivery occurs after the **outer automatic scope**
commits its transactions, not when the inner modification scope exits; rollback
discards queued delivery. Developer-notification emails bypass this deferral.
Arbitrary HTTP calls and other external effects are not automatically deferred;
use `AddNonTransactionalModificationMethod` where appropriate.

Choose each outer scope to match the intended commit boundary. In particular,
do not replace separately committed per-item work with one large scope around
an entire service tick: modification scopes inside it do not independently
commit the outer transaction.

### Process bulk work in independently committed transactions

Background-service ticks and server-side console entry points do not automatically
receive a transaction scope. Normally process bulk work one item at a time, using
a separate automatic transaction scope for each item.

Inside each scope, retrieve the next eligible item using the operation's selection
criteria, including ownership or group membership and pending status. If none
exists, finish. Otherwise, perform the computation or external work using the
retrieved inputs, enable modifications narrowly to persist the result, and commit
before selecting the next item.

Keep selection, processing, and persistence in the same transaction. Do not carry
authoritative rows or processing inputs across transaction boundaries, or split
the operation merely to shorten transaction duration. Rereading a row before
saving does not establish that it still matches the inputs used to produce the
result.

Verify that the database provider's isolation and conflict behavior protects the
inputs and eligibility conditions on which the write depends; a transaction alone
does not prevent every concurrency anomaly. If retrying a conflict, restart the
entire item operation with fresh selection and inputs. External effects are not
undone by database rollback.

Per-item commits preserve completed work and limit rollback and repeated
processing to the current item. Use a whole-batch transaction only when the
operation requires all-or-nothing batch semantics.

Normal EWL web requests already have a framework-managed scope; do not add another
wrapper.

## Recovering from failed modifications

To recover from failed modifications and continue working in the same database
transactions, use `ExecuteWithModificationsEnabled` with its optional
`successfulRollbackHandler`. This is the required recovery pattern for new code.
Do not implement alternative recovery with manual savepoints, transaction-state
queries, or exception suppression inside the modification callback. Do not catch
exceptions outside the call to classify them as safe for continuation: command
errors may be wrapped or translated, including into `DataModificationException`,
without establishing that rollback succeeded.

The handler receives the original exception only after the failed modifications
are successfully rolled back, their non-transactional registrations are discarded,
modification bookkeeping is reset, and the retrieval cache is reset. If rollback
reports transaction loss or throws, the handler is not called. Failures while
enabling or completing modifications also bypass it. A successful rollback
permits the handler to evaluate the exception;
it does not automatically make programming, concurrency, or timeout failures
appropriate to suppress. Accept only explicitly intended failure categories.

The handler returns true to suppress the exception and false to rethrow it. It
may also wrap and throw the exception itself. Handler failures propagate.
The method returns true when modifications succeed and false when a recovered
failure is suppressed. With no handler, failures continue to throw; existing
callers can ignore the success return. Earlier successful modifications remain
pending. Successful calls do not commit the database transactions; the automatic
connection manager commits them afterward.

```csharp
AutomaticDatabaseConnectionManager.ExecuteWithAutomaticDatabaseConnections( () => {
	var preparedRows = prepareRows();
	foreach( var row in preparedRows ) {
		if( !AutomaticDatabaseConnectionManager.Current.ExecuteWithModificationsEnabled(
			    row.ModifyData,
			    successfulRollbackHandler: exception => {
				    if( exception is not DbCommandExecutionException and not DataModificationException )
					    return false;
				    reportRowFailure( row, exception );
				    return true;
			    } ) )
			continue;

		row.UpdateInMemoryState();
	}
} );
```

Make a separate `ExecuteWithModificationsEnabled` call for each item, in sequence;
these calls cannot nest. Keep in-memory success updates outside the modification
callback and recovery handler, since
rollback cannot undo application-state changes. Do not retry the callback from
the handler: rollback does not refresh the database transaction snapshots. Queue
external effects through `AddNonTransactionalModificationMethod`; registrations
from successful modifications execute only after the automatic connection manager
commits the database transactions. A fatal failure of the overall operation
discards pending effects. Direct external calls cannot be undone by rollback.

Separately committed per-item database transactions and whole-transaction retries
have different commit/retry semantics; they are not substitutes for savepoint recovery
within the same database transactions.

## Framework source references

- `Core/DataAccess/DataAccessState.cs` — cache scope and read-only cache use.
- `Core/DataAccess/AutomaticDatabaseConnectionManager.cs` and
  `Core/DataAccess/DatabaseConnection.cs` — state/transaction lifetimes,
  snapshot isolation, and savepoints.
- `Core/EnterpriseWebFramework/Page Infrastructure/Data Modification/BasicDataModificationAction.cs`
  — web modification/cache lifecycle.
