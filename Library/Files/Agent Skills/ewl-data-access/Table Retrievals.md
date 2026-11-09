# Table retrievals

For database-operation implementation or review, also read
[transactions and caching](Transactions%20and%20Caching.md). Read
[table configuration](Table%20Configuration.md) for inclusion and key restrictions,
and [revision history](Revision%20History.md) when retrieving versioned tables.

Generated `*TableRetrieval` classes provide typed read access:

```csharp
// Get all rows
var rows = ServiceOrdersTableRetrieval.GetRows();

// Get rows matching a condition
var rows = ServiceOrdersTableRetrieval.GetRows(
	new ServiceOrdersTableEqualityConditions.CustomerId( customerId ) );

// Get a single row by primary key (throws if not found)
var row = ServiceOrdersTableRetrieval.GetRowMatchingId( serviceOrderId );

// Try to get a single row (returns false if not found)
if( ServiceOrdersTableRetrieval.TryGetRowMatchingId( id, out var row ) )
	// use row

// For tables declared in SmallTables
var allRows = ServiceTypesTableRetrieval.GetAllRows();
```

Row objects expose typed properties for each column (e.g. `row.CustomerName`,
`row.ServiceTypeId`).

Single-column primary keys whose names end in `Id` generate
`GetRowMatchingId`/`TryGetRowMatchingId`; other keys generate
`GetRowMatchingPk`/`TryGetRowMatchingPk`. Inspect generated output for the
actual signatures.

When migrating, prefer these rows over custom records that copy columns and
add lookup names. Put derived properties and related-row accessors in
hand-written partial `Row` classes. Separate types remain appropriate for
distinct concepts, aggregations, and external contracts. Preserve access
checks, null/default semantics, trimming, and ordering during replacement.

For SQL conditions, read [command conditions](Command%20Conditions.md). For joins,
aggregates, or other query shapes beyond table retrievals, read
[custom retrievals](Custom%20Retrievals.md).

## Singleton-table retrievals

For a singleton table, expose a `GetRow()` helper in the hand-written
table-retrieval partial rather than making callers know its sentinel primary
key. A singleton configuration table is normally declared in `SmallTables`:

```csharp
partial class GlobalRowTableRetrieval {
	public static Row GetRow() => GetAllRows().Single();
}
```

Callers use `GlobalRowTableRetrieval.GetRow()` for reads and
`GlobalRowTableRetrieval.GetRow().ToModification()` for updates. `Single()`
detects both missing and multiple rows; do not substitute `First()` or silently
return a default. Retain the database’s singleton-enforcement constraint and
seed the required row through migration logic. The helper does not replace
those structural guarantees. Use the actual generated all-row API if the
table is not declared small. Do not add separate caching: generated retrievals
already participate in the normal data-access cache lifecycle.

## Lookup and dictionary naming

Name lookup and dictionary variables and fields for their values followed by
`By<Key>`, such as `submissionsByFormId`, `leadsByStorefrontId`, or
`countsByStatusId`. Make the indexing key explicit rather than naming the
variable as though it were an ungrouped collection. Apply this to both local
groupings and cached retrieval results, following normal local-variable and
member casing conventions. This matches patterns such as RLE Link's
`allPersonTasksByUserId` and Scheduling Engine's `AllRowsByOrganizationId`.

## Extending generated rows

Create hand-written partial classes alongside the `.ewlt.cs` files.
For retrievals, add related-row accessors and computed properties directly
to the partial `Row` class:

```csharp
partial class ServiceOrdersTableRetrieval {
	partial class Row {
		public string ServiceTypeName => ServiceTypesTableRetrieval.GetRowMatchingId( ServiceTypeId ).Name;
	}
}
```

## Small tables

Declare genuinely small tables (typically lookup/configuration tables) in
`Development.xml`:

```xml
<SmallTables>
	<Table>UserRoles</Table>
	<Table>ServiceTypes</Table>
</SmallTables>
```

- Use `GetAllRows()` and filter/order in C# for these tables.
- Single-row ID/PK lookups load the full table and use its key cache, so
  repeated related-row accessors reuse the loaded rows while the current
  data-access cache is enabled. This is useful for resolving lookup names
  from many parent rows without one query per lookup ID.
- SQL-condition retrieval is named `GetRowsMatchingConditions(...)` rather
  than `GetRows(...)`. Use it only when filtering in code is unsuitable.
  Declaring an existing table small therefore requires updating callers.
- `SmallTables` alone does **not** create an application-wide cache. Its
  retrieval cache belongs to `DataAccessState.Current` and is reused only
  while caching is enabled. Do not introduce static row caches or modify
  data inside `ExecuteWithCache`; follow the framework’s cache lifecycle.
- Do not mark large user/application/transaction tables small merely to
  obtain convenient APIs. Consider row count and payload size, including
  large text columns.

Small tables and row constants are independent options: a mutable template
table may be small without being a row-constant table; a stable lookup can
use both. Application-level modification-table caching is a separate
mechanism described below.

## Application-level table caching

The following companion-table mechanism is distinct from row-versioned caching,
described in its own section below. Do not configure both for the same table.

First inspect the generated retrieval API and the database schema to determine
whether the particular table uses application-level memory caching. Do not infer
it from another table in the same system, from `SmallTables`, or from ordinary
retrieval-result caching. A generated `GetRows( Func<BasicRow, bool>? predicate )`
and its cached-table XML documentation identify this API.

To enable it, create a companion `YourDataTableEwlModifications` table containing
only the main table's primary key column(s), with matching names and database
types, then run DU sync. MySQL and Oracle use the corresponding
`_table_ewl_modifications` and `_TABLE_EWL_MODIFICATIONS` suffixes. EWL uses this
table to track changes and refresh its application-level row cache under the
database snapshot. Follow existing companion-table migrations in the system;
this is change tracking, not a second copy of the entity table. Companion keys
must allow repeated entries; do not add a primary key or unique constraint to them.

Requirements:
- All modifications go through EWL-generated Modification classes
- Database transactions use snapshot isolation
- Each key component resolves to `System.Int32` or `System.String`, or to
  `System.Decimal` on Oracle. Composite keys can combine supported types; native
  GUID keys are not supported by this caching mechanism.

### String-key database prerequisites

Follow the [string primary-key rules](Table%20Configuration.md#string-primary-keys). Apply the same
supported string types and exact collations to the companion-table columns so
change tracking preserves key equality.

For each modification-table cache with at least one string key component,
generated `__Init` also asserts these database-level settings before loading the
cache:

- SQL Server: the current database's default collation must use UTF-8 (code page
  65001), including when the string keys are all `nvarchar`. This does not require
  a binary database-default collation; key equality is determined separately by the
  column collations.
- Oracle: `NLS_CHARACTERSET` must be `AL32UTF8` and `NLS_NCHAR_CHARACTERSET` must be
  `AL16UTF16`, regardless of which supported string types the table uses.

Invalid settings fail application initialization. These are startup assertions,
not per-request or periodic-refresh checks. They apply to the database containing
the affected table, not every configured primary or secondary database. Establish
the schema and database prerequisites before deploying code that enables the
cache, using a DU release that supports string keys; do not edit generated code.

### Filter cached tables through the predicate API

For a table with application-level caching, prefer `GetRows( predicate: ... )`
and filter in memory. Combine the applicable status, date, ownership, and other
conditions in the retrieval predicate, before grouping, projecting, or counting
the results. A request to filter at retrieval time does **not** imply pushing
the filter into SQL when the retrieval is backed by a table cache.

Use `GetRowsMatchingConditions(...)` only when filtering in code is unsuitable,
as the generated cached-table documentation directs. Do not bypass the cache
with SQL conditions or a custom SQL retrieval merely to filter earlier. For a
non-cached table, use its generated SQL-condition API when appropriate; the
presence of a per-operation query-result cache does not make it a memory-cached
table. Cached rows are not inherently in a stable order, so order explicitly
when the caller needs ordering.

TEWL helpers can be used directly in these in-memory predicates. For example,
`LocalDateTimeTools.IsBetween` has an inclusive beginning and exclusive end,
and `LocalDateTimeTools.RangesOverlap` handles interval overlap. Choose the
helper for the actual predicate rather than using overlap logic for a single
timestamp. For an `Instant` tested against a local calendar-day range, convert
it to `LocalDateTime` in the intended time zone and test between the local day
boundaries. Handle nullable timestamps explicitly and do not substitute the
server's local time zone for the business time zone.

### Cache reusable predicate results in the retrieval's partial Cache

The application-level table cache and the generated retrieval's `Cache.Current`
have different purposes. The former stores table rows across operations; the
latter belongs to the current data-access caching lifecycle. Use a hand-written
partial `Cache` for reusable filtered collections or grouped lookups, rather
than introducing an independent static cache.

```csharp
partial class EventsTableRetrieval {
	private partial class Cache {
		public readonly EnterpriseWebLibrary.Collections.Cache<( int, LocalDateTime, LocalDateTime ), IReadOnlyCollection<Row>>
			RowsByOrganizationAndRange = new( false );
	}

	public static IReadOnlyCollection<Row> GetRowsLinkedToOrganizationAndWithinRange(
		int organizationId, LocalDateTime begin, LocalDateTime end ) =>
		Cache.Current.RowsByOrganizationAndRange.GetOrAdd(
			( organizationId, begin, end ),
			() => GetRows( predicate: i => i.OrganizationId == organizationId && i.StartDateAndTime.IsBetween( begin, end ) ).Materialize() );
}
```

Include every variable predicate input in the cache key, including date bounds,
status, and time zone when those are parameters. Materialize reusable result
collections inside `GetOrAdd`. Simple one-off predicates need not gain a cache
wrapper solely for uniformity. These caches follow the normal data-access
lifecycle; do not add manual cache resets or enable caching around writes.

String keys in custom caches require explicit equality decisions. Dictionaries,
`ILookup`, sets, and composite keys containing strings normally use .NET equality,
which can differ from database collation and padding rules. Consider case,
accents, and leading/trailing whitespace for both stored values and lookup
inputs, including keys based on non-PK columns. A lookup built from rows can
miss a value that SQL would match; a cache keyed by query inputs can instead
create separate entries for database-equivalent inputs. Choose validation,
normalization, a comparer, or database fallback according to the intended
semantics. Do not assume a case-insensitive comparer reproduces database equality
or silently normalize externally assigned identifiers.

The framework cannot enforce these decisions for arbitrary custom caches.
Generated retrieval validation does not cover direct custom-cache lookups, and
validation inside a `GetOrAdd` value factory is bypassed on cache hits. When a
custom method requires canonical inputs, validate them at its entry point before
accessing the cache. TEWL's `EnsureTrimmed()` rejects leading/trailing whitespace
without changing the value; it does not address case or accent equivalence.

Reference patterns in other EWL systems:

- Scheduling Engine, `EventRevisionsTableRetrieval`: organization/status filters
  and a date-range retrieval using `LocalDateTimeTools.RangesOverlap`, cached by
  organization and both date boundaries.
- Scheduling Engine, `ExcludedDateRevisionsTableRetrieval`: a predicate using a
  related event-ID set, plus a cached `ILookup` built from the filtered rows.
- Scheduling Engine, `UsersTableRetrieval`: simple direct predicates for active
  users and email lookup without an extra hand-written result cache.
- RLE Link, `AffiliationEventsTableRetrieval`: cached predicates for one ID or a
  set of IDs, with `HashSet<T>.CreateSetComparer()` for the set-valued key. Do not
  mutate a set after using it as a cache key.

## Row-versioned application-level caching

Declare tables in `TablesUsingRowVersionedDataCaching` in `Development.xml`.
This mechanism caches row data by primary key and row version across operations;
retrievals still query the database for matching keys and versions, then obtain
missing row data. It is not the companion-table whole-table predicate API above.
Inspect generated signatures rather than inferring a `GetRows(predicate: ...)`
overload from the presence of a row-versioned cache.

SQL Server tables require a primary key and a `rowversion` column. Oracle tables
require a primary key and use `ORA_ROWSCN`. PostgreSQL and MySQL are not currently
supported. Do not combine this setting with a companion modification table;
DU rejects the combination. `SmallTables` is a separate setting and can determine
the retrieval API independently of row-versioned caching.

Row versions used for caching are distinct from business revision history. Read
[revision history](Revision%20History.md) for versioned business records and
[transactions and caching](Transactions%20and%20Caching.md) for snapshot semantics;
a cache lookup does not refresh the transaction snapshot.

## Framework source references

- `Development Utility/CodeGeneration/DataAccess/Subsystems/TableRetrievalStatics.cs`
  — small-table APIs and retrieval caching.
- `Development Utility/CodeGeneration/DataAccess/DataAccessOps.cs` — caching configuration
  validation and companion-table prerequisites.
