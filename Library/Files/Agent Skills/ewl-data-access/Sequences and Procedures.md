# Sequences and procedures

For database-operation implementation or review, also read
[transactions and caching](Transactions%20and%20Caching.md). Read
[table configuration](Table%20Configuration.md) before choosing or changing a
primary-key convention.

## Sequences

Follow the system’s primary-key convention. For EWL-owned integer IDs this
is normally the main sequence, rather than auto-increment:

```csharp
mod.ServiceOrderId = MainSequence.GetNextValue();
```

Preserve externally assigned IDs and established GUID/legacy identity
conventions; do not substitute a sequence for those keys.

For PostgreSQL and SQL Server, DU generates `MainSequence.GetNextValue()`
(prefixed with the secondary database name when applicable), reading
`main_sequence` or `MainSequence`, respectively. Oracle uses its separate
sequence generator. Inspect generated output for the actual sequence APIs;
do not assume the same generated API exists for every provider.

## Stored procedures

Use `SprocExecution` from
`EnterpriseWebLibrary.DataAccess.CommandWriting.Commands` directly. Its
`ExecuteNonQuery`, `ExecuteScalar`, and `ExecuteReader` methods use an EWL
`DatabaseConnection` and therefore its current transaction.

```csharp
var command = new SprocExecution( "AddApplication" );
command.AddParameter( new DbCommandParameter( "ApplicationID", new DbParameterValue( applicationId, "UniqueIdentifier" ) ) );
command.AddParameter( new DbCommandParameter( "UserID", new DbParameterValue( userId, "Int" ) ) );
command.ExecuteNonQuery( DataAccessState.Current.PrimaryDatabaseConnection );
```

`DbCommandParameter` and `DbParameterValue` are in
`EnterpriseWebLibrary.DataAccess.CommandWriting`. The example uses SQL Server
type names; select actual procedure parameter types for the database provider.
Avoid generic string-name/object-tuple wrappers with runtime CLR-to-SQL type
switches: explicit operation-specific calls already use the framework's
first-class procedure API. Inspect the actual procedure contract for return
values, output parameters, nulls, and side effects.

Do not promise generated `Procedures` methods for SQL Server. The current DU
invokes `ProcedureStatics.Generate` only for Oracle. Direct `SprocExecution`
does not require code generation and is appropriate for SQL Server procedures.

## Framework source references

- `Development Utility/CodeGeneration/DataAccess/DataAccessOps.cs` — provider-specific
  sequence and procedure generation.
- `Development Utility/CodeGeneration/DataAccess/Subsystems/SequenceStatics.cs`
  and `Development Utility/CodeGeneration/DataAccess/Subsystems/ProcedureStatics.cs`
  — Oracle generation.
- `Core/DataAccess/CommandWriting/Commands/SprocExecution.cs` — direct procedure calls.
