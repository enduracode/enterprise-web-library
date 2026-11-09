# Custom modifications

For database-operation implementation or review, also read
[transactions and caching](Transactions%20and%20Caching.md). When editing declarations,
read [table configuration](Table%20Configuration.md) for declaration ordering; the
table whitelist does not restrict tables referenced by custom SQL commands.
For versioned tables, read [revision history](Revision%20History.md).

For SQL writes not covered by table modifications, use configured
`customModifications` rather than a generic handwritten command factory:

```xml
<customModifications>
	<modification>
		<name>DeleteOrderNotes</name>
		<commands>
			<command>DELETE FROM OrderNotes WHERE OrderId = @orderId</command>
		</commands>
	</modification>
</customModifications>
```

This generates `DataAccess.CustomModifications.DeleteOrderNotes(...)`, binds
named parameters, and executes the configured commands in a transaction.
Nested transaction execution does not commit the outer request transaction.
Use this for custom SQL writes; stored procedures can be called directly as
described in [sequences and procedures](Sequences%20and%20Procedures.md), without
adding generation configuration.

Preserve command ordering within a modification. For validation placement and
logical-operation timestamps, read [standard modifications](Standard%20Modifications.md).
Custom SQL does not inherit generated table-modification hooks or companion-table
change tracking; check [table caching requirements](Table%20Retrievals.md#application-level-table-caching)
before using it to write cached tables.

## Framework source references

- `Development Utility/CodeGeneration/DataAccess/Subsystems/CustomModificationStatics.cs`
  — configured SQL modifications and transaction wrappers.
