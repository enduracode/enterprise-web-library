# Table configuration

Read this reference when changing table inclusion, data-access declarations,
primary keys, or their collation/validation rules. Read
[revision history](Revision%20History.md) for versioning and
[table retrievals](Table%20Retrievals.md) for small-table and application-level caching.

## Table inclusion

`WhitelistedTables` in the database's `Development.xml` configuration restricts
the discovered tables used for generation. If omitted, all otherwise eligible
discovered tables are included. The migration table is excluded before this step.

The filtered table list controls table constants, command conditions, table
retrievals, standard modifications, and companion modification-table validation.
Row-constant declarations also resolve against this filtered list: configuring
an excluded table in `rowConstantTables` fails generation. A row-constant or
caching declaration does not implicitly whitelist a table.

The whitelist does not restrict tables referenced in custom retrieval or custom
modification SQL and does not control sequence or procedure generation.

DU validates `SmallTables`, `TablesUsingRowVersionedDataCaching`, and
`revisionHistoryTables` against the full discovered table list before applying
the whitelist. A nonexistent name therefore fails even if it would be excluded;
an existing but excluded table passes existence validation without acquiring
generated APIs. The conflict between companion modification-table caching and
row-versioned caching is also checked before filtering, including excluded tables.

## Declaration ordering

Keep declaration lists in `Development.xml` generally alphabetical by
normalized domain name: whitelisted tables, small tables, row-constant tables,
custom queries and their named variants, and custom modifications. Compare
entity words rather than sorting literal identifiers:

- Ignore recognized legacy Hungarian-style prefixes, such as `t` or `tbl`
  on tables and equivalent conventional prefixes on stored procedures or
  other entities. Strip only actual naming prefixes, not letters belonging
  to the domain word. EWL convention is to omit these prefixes on new
  entities, so interleave prefixed and unprefixed names: `UserRequests`
  precedes `tblUserRoles`, and `tblApplicationStatus` precedes `Blobs`.
- Treat established abbreviations as their full entity word. For example,
  `AppType` and `ApplicationStatus` share the base word `Application`;
  compare `Status` with `Type`, placing `ApplicationStatus` first.
- Ignore plural inflections when comparing entity words, placing the base
  entity before its compounds. Thus `Files`, `FileCollections`, and
  `FileCollectionFiles` belong in that order; `Blobs` precedes
  `BlobReferences`. Apply this to compound words as well as whole names.

These are ordering rules, not instructions to rename existing entities.
Allow minor exceptions for sensible domain groupings. Preserve semantically
significant ordering, especially the sequence of SQL commands within a
modification.

## Primary keys

Follow the system's existing key convention. Read
[sequences](Sequences%20and%20Procedures.md#sequences) for sequence-assigned IDs;
preserve externally assigned IDs and GUID/legacy identity conventions.
For PostgreSQL key types and collations, also read [PostgreSQL](PostgreSQL.md).

### String primary keys

String PK components must use these types and exact column collations,
regardless of whether the table uses application-level caching:

| DBMS | String column types | Required column collation |
|---|---|---|
| SQL Server 2019+ | `varchar`, `nvarchar` | `Latin1_General_100_BIN2_UTF8`, or a supported CI collation below |
| MySQL 8+ | `varchar` | `utf8mb4_0900_bin` |
| Oracle 19c+ | `VARCHAR2`, `NVARCHAR2` | Explicit `BINARY` |

Fixed-width character types are not supported. MySQL `NVARCHAR`/`NCHAR` select
`utf8mb3` and do not satisfy the MySQL requirement; use `VARCHAR` with the required
`utf8mb4` collation. Oracle explicit column collations require
`MAX_STRING_SIZE=EXTENDED` and `COMPATIBLE` of at least 12.2. Enabling EXTENDED is
DBA maintenance, not merely an application migration.

SQL Server also supports `SQL_Latin1_General_CP1_CI_AS`,
`Latin1_General_100_CI_AS`, and `Latin1_General_100_CI_AS_SC_UTF8` for keys
restricted to printable ASCII (U+0020 through U+007E). Collation detection selects
case-insensitive key comparison automatically; generated key caches use
`StringComparer.OrdinalIgnoreCase` for these components, including within
composite keys. Binary-collated components retain ordinal comparison.

Generated string-PK setters and direct complete-PK lookups reject values that
differ from their .NET `Trim()` result. Reject invalid keys rather than trimming
or normalizing external IDs. Internal whitespace is allowed. Empty string keys
are allowed on SQL Server and MySQL; Oracle treats empty strings as NULL and
cannot store them as PK values. General SQL-condition queries retain SQL
semantics.

For supported CI keys, the same generated setters and complete-PK lookups also
call TEWL's `EnsurePrintableAscii()` extension method. Validation
rejects invalid values without normalizing them. Existing rows are not validated;
handwritten SQL and external writers must honor the same restrictions. These rules
do not change arbitrary caller predicates or application-written caches.

## Framework source references

- `Core/Configuration/System Development.xsd` — database generation settings.
- `Development Utility/CodeGeneration/DataAccess/DataAccessOps.cs` —
  whitelist and generation pipeline.
- `Development Utility/CodeGeneration/DataAccess/Column.cs` — key and collation validation.
