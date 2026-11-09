# Standard modifications

For database-operation implementation or review, also read
[transactions and caching](Transactions%20and%20Caching.md). Read
[table configuration](Table%20Configuration.md) for key conventions and table inclusion,
[sequences](Sequences%20and%20Procedures.md) for ID allocation, and
[revision history](Revision%20History.md) when modifying versioned tables.

Generated `*Modification` classes provide insert, update, and delete:

```csharp
// Insert
var mod = ServiceOrdersModification.CreateForInsert();
mod.ServiceOrderId = MainSequence.GetNextValue();
mod.CustomerName = "Jane Doe";
mod.CustomerEmail = "jane@example.com";
mod.Execute();

// Update from a condition
var mod = UsersModification.CreateForUpdate(
	new UsersTableEqualityConditions.UserId( userId ) );
mod.EmailAddress = newEmail;
mod.Execute();

// Update from a row (common pattern)
var mod = serviceOrderRow.ToModification();
mod.CustomerName = "Updated Name";
mod.Execute();

// Delete
ServiceOrdersModification.DeleteRows(
	new ServiceOrdersTableEqualityConditions.ServiceOrderId( id ) );

// Insert with all columns in one call
UsersModification.InsertRow( userId, email, roleId, 0, null, null, null, null, null, "" );
```

For SQL writes beyond these APIs, read [custom modifications](Custom%20Modifications.md).
Read [command conditions](Command%20Conditions.md) when composing update/delete conditions.

## Validation placement

For ordinary user input, prefer UI validation that uses the form’s available data
and places errors on the relevant fields.

Use validation in hand-written EWL modification partial classes only when **both**
conditions hold:

1. The placement does not worsen the UI error experience.
2. Non-UI callers need the validation **or** placing it there simplifies implementation.

Do not introduce queries in `preUpdate` merely to reconstruct unchanged values for
input validation. When the criteria above are met and validation needs resulting
database state, consider registering `AddCommitTimeValidationMethod` callbacks
from the relevant modification hooks. Retrieve resulting state inside the callback;
capture stable identifiers rather than mutable modification objects or stale rows.

In EWL’s web and automatic modification flows, commit-time callbacks execute after
the data-access cache is reset and re-enabled. This allows related writes to finish
and validations to share cached retrievals; it does not eliminate the first query.
Callbacks may run at the end of a modification phase before the outer transaction
commits. Return an empty string for success or a user-correctable error message for
failure; EWL aggregates these messages into `DataModificationException`. These are
general modification errors, not field-specific UI errors, so commit-time validation
must still satisfy both placement criteria. For immediate user-correctable failures
in modification logic, use `DataModificationException`.

For database-versus-application validation, structural constraints, and migration
transitions, see [the database-migration skill](../ewl-database-migration/SKILL.md#validation-placement).

## Modification timestamps

Use the timestamp for the logical operation so related modifications in the same
transaction receive the same value:

| Code context | Default timestamp |
|---|---|
| Web-specific code | `EwfRequest.Current.RequestTime` |
| Background-service code | `BackgroundServiceStatics.TickTime` |
| Shared Library code callable from multiple application types | `Clock.TransactionTime` |

Prefer these over repeated reads of `SystemClock.Instance.GetCurrentInstant()`,
`DateTime.UtcNow`, or other current-time APIs. There must be a strong,
task-specific reason to use current wall-clock time instead, such as an explicit
requirement to record the actual completion instant of an external operation.
Explain that exception; a potentially long request or tick alone does not
override the default. When changing a status and recording its timestamp, assign
both in the same database modification.

## Form items from modifications

Modification objects generate form controls directly. This is the primary
way forms are built in EWL:

```csharp
mod.GetCustomerNameFormItem( false )
mod.GetCustomerEmailFormItem( false )
mod.GetServiceTypeIdDropDownFormItem( DropDownSetup.Create( items ), "" )
mod.GetNotesFormItem( true, controlSetup: TextControlSetup.Create( numberOfRows: 4 ) )
```

The first boolean parameter controls whether the field is optional. Control
types are inferred from column names (e.g. "Email" columns get email controls).
Load `ewl-web-framework` when composing or reviewing the containing form and its
validation/action scope.

## Extending generated classes

Create partial classes alongside the `.ewlt.cs` files to add custom logic:

```csharp
partial class UsersModification {
	static partial void populateConstraintNamesToViolationErrorMessages(
			Dictionary<string, string> constraintNamesToViolationErrorMessages ) {
		constraintNamesToViolationErrorMessages.Add(
			"UsersEmailAddressUnique", "A user with this email address already exists." );
	}
}
```

Available partial methods for modifications: `preInsert`, `postInsert`,
`preUpdate`, `postUpdate`, `preDelete`,
`populateConstraintNamesToViolationErrorMessages`.

## Framework source references

- `Development Utility/CodeGeneration/DataAccess/Subsystems/StandardModification/`
  — generated modifications, hooks, and form items.
- `Core/EnterpriseWebFramework/Page Infrastructure/Data Modification/BasicDataModificationAction.cs`
  — web modification/cache lifecycle.
