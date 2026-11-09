# Custom retrievals

For database-operation implementation or review, also read
[transactions and caching](Transactions%20and%20Caching.md). Read
[table configuration](Table%20Configuration.md) when editing declarations and
[revision history](Revision%20History.md) when querying versioned tables.

When table retrievals do not express a join, projection, aggregate, or legacy
schema query, prefer a configured custom retrieval over handwritten command
factories, parameter binding, reader loops, and ordinal-to-model mappings.
These are first-class EWL data access, not an exception requiring raw ADO.NET.

Strongly prefer simple retrievals. Start with generated table retrievals;
when custom SQL is needed, keep it focused on the entity being retrieved.
Do not join small lookup tables merely to obtain names or other related-row
values. Resolve those through cached small-table retrievals in hand-written
partial-row properties, or use row constants when generation-time values are
appropriate. Joins and subqueries remain appropriate for genuine relational
filtering, authorization, revision selection, and aggregation. Preserve their
semantics when simplifying, including any exclusion of missing lookup rows.

For a single-table custom retrieval with no joins, strongly prefer `SELECT *`.
Use explicit projections only for a concrete reason, such as aggregation,
avoiding a materially large payload (e.g. blob content), or a distinct result
contract. Prefer variants of one entity retrieval over separate ID-only and
column-only retrievals when the same row type will serve the callers. Do not
add lookup joins or duplicate DTOs merely to reproduce an old display model.

Declare queries under the database's `queries` in `Development.xml`:

```xml
<queries>
	<query name="Orders">
		<selectFromClause>SELECT * FROM Orders</selectFromClause>
		<postSelectFromClauses>
			<postSelectFromClause name="LinkedToCustomerOrderedById">WHERE CustomerId = @customerId ORDER BY OrderId</postSelectFromClause>
			<postSelectFromClause name="MatchingId">WHERE OrderId = @orderId</postSelectFromClause>
		</postSelectFromClauses>
	</query>
</queries>
```

After generation, this produces `DataAccess.Retrieval.OrdersRetrieval`
with a typed nested `Row`, `GetRowsLinkedToCustomerOrderedById(...)`, and
`GetRowsMatchingId(...)`. Named parameters are
bound by generated code; inspect their generated order and signatures. The
generator uses inferred parameter types when the database supplies metadata
(including PostgreSQL), and `object?` when metadata is unavailable. Use explicit
aliases for expressions and duplicate
column names. Preserve authorization and relational semantics, null/default behavior,
trimming, ordering, and duplicate/single-row expectations.

The table whitelist controls table APIs; it does not prevent a custom query
from referencing other tables. A nullable-string blocker for whole-table
generation does not justify bypassing custom retrievals. Query generation
examines the selected result columns and does not apply the table generator's
nullable-string rejection. Generated query rows map SQL NULL strings to empty
strings; nullable value types remain nullable according to result metadata.
Check whether that represents the intended semantics, especially for outer
joins. Do not expand a migration into schema changes merely to retrieve a
custom retrieval, including `SELECT *` where its null semantics are suitable.

Custom-query result nullability is inferred from provider metadata for
`selectFromClause` alone. PostgreSQL currently reports unknown nullability on
this path, so value-type properties are generated as nullable. Across providers,
a `postSelectFromClause` that introduces nulls (for example, through outer joins,
grouping sets, or `UNION`) can invalidate the inferred nullability; variant
validation does not detect this mismatch. Keep nullability-changing SQL in
`selectFromClause`.

Prefer generated query rows directly where they represent the needed data.
Partial row extensions can add derived properties and lookup names. An existing
record that merely copies columns and lookup labels is not a distinct contract:
replace it with the generated `Row`, and use its column names directly rather
than adding aliases to mimic the record. A genuinely distinct external contract
may justify a projection; it does not require manual SQL execution or ordinal
readers.

Generated methods materialize results and cache them by query variant and
parameter values while the current data-access cache is enabled. Apply the
[transaction and cache rules](Transactions%20and%20Caching.md), rather than bypassing
generated retrievals to attempt a newer read within the same transaction.
For related-row accessors, small lookup tables, or grouped lookup naming, also
read [table retrievals](Table%20Retrievals.md).

## Custom retrieval naming

Use these preferred conventions, drawn from Scheduling Engine, RLE Link,
System Manager, and Todd (TBG Enterprise System). Historical names vary; do
not treat every existing spelling as a rule.

- Name the query for the plural domain entities it returns: `EventExports`,
  `Builds`, `PersonValidationErrors`, `Articles`, `ClientGroups`. The generator
  adds `Retrieval`; omit that suffix and UI-oriented suffixes such as `List`
  from the query name. For example, `Applications` generates
  `ApplicationsRetrieval.Row`.
- Qualify genuinely distinct result shapes or relationships:
  `EventCountsByOrganizationId`, `CountriesWithPersonCount`, `TimeEntryTotals`,
  `ClientsToCarriers`. An `Ids` suffix is appropriate when a deliberately
  ID-only projection is justified, not a reason to create one unnecessarily.
- Put filtering and ordering in `postSelectFromClause` names, which become
  `GetRows<Variant>` methods. Prefer `MatchingId` or `MatchingEmailAddress` for
  value matches and `LinkedToOrganization` or `LinkedToClientGroup` for related
  entities. Describe the selection, rather than just its screen or caller.
- Compose conditions as needed: `MatchingEmailAddressAndActive` or
  `LinkedToPersonNotDeletedOrderedById`. Make important ordering explicit
  with `OrderedBy...` and `Desc` where appropriate, as in System Manager’s
  `LinkedToSystemAndReleasedOrderedByReleaseDateDesc`. Use `Unordered` when
  order is unspecified, especially for multirow variants. A unique-ID match
  does not need an ordering suffix.
- Keep variants returning the same entity shape together under one query.
  Add hand-written helpers and related-row properties in
  `DataAccess/Retrieval/<QueryName>Retrieval.cs` as partial classes; keep
  workflow coordination in domain classes such as `ApplicationStatics`.

Reference declarations are in each system’s `Library/Configuration/Development.xml`:
Scheduling Engine (`EventExports`, `EventCountsByOrganizationId`), RLE Link
(`PersonValidationErrors`, `CountriesWithPersonCount`), System Manager
(`Builds`, `ChangeLocations`), and Todd (`Articles`, `ClientGroups`,
`ClientsToCarriers`). These are naming examples, not blanket endorsements of
the complexity of their SQL.

## Framework source references

- `Development Utility/CodeGeneration/DataAccess/Subsystems/QueryRetrievalStatics.cs`
  and `Development Utility/CodeGeneration/DataAccess/Column.cs` — custom query
  generation, result types, and null handling.
