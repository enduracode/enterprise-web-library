# Command conditions

For database-operation implementation or review, also read
[transactions and caching](Transactions%20and%20Caching.md) and the relevant
[table retrieval](Table%20Retrievals.md) or
[standard modification](Standard%20Modifications.md) reference.

EWL generates table-specific condition classes in `DataAccess.CommandConditions`
(with secondary-database and schema namespace variations). Use these to narrow
generated retrieval and modification commands rather than constructing raw SQL
for ordinary column conditions:

```csharp
var rows = ServiceOrdersTableRetrieval.GetRows(
	new ServiceOrdersTableEqualityConditions.CustomerId( customerId ) );

var mod = UsersModification.CreateForUpdate(
	new UsersTableEqualityConditions.UserId( userId ) );
```

For each included table, the generator creates a table-condition interface and
column condition classes under these families:

- `<Table>TableEqualityConditions`: a typed column value.
- `<Table>TableInequalityConditions`: an `InequalityCondition.Operator` and typed
  value; the comparison is `databaseColumn op suppliedValue`.
- `<Table>TableInConditions`: a SQL subquery string, not a collection-of-values
  overload. Do not interpolate user input into that string.
- `<Table>TableLikeConditions`: a `LikeCondition.Behavior` and string value.

Inspect generated signatures and provider semantics before composing conditions.
Use [custom retrievals](Custom%20Retrievals.md) when the query needs joins or other
relational logic beyond these APIs. Conditions run in SQL; they do not inherit
the .NET equality rules of in-memory key caches. For small or application-cached
tables, follow the retrieval reference's in-memory filtering guidance rather
than bypassing the cache with conditions.

## Framework source references

- `Development Utility/CodeGeneration/DataAccess/Subsystems/CommandConditionStatics.cs`
  — generated interfaces, condition families, and signatures.
- `Core/DataAccess/CommandWriting/InlineConditionAbstraction/Conditions/`
  — SQL condition implementations.
