---
name: ewl-data-access
description: EWL data access including generated table and custom retrievals, modifications, SprocExecution, small tables, row constants, sequences, and transaction-scoped caching
---

# EWL data access

Choose the topic below and read its reference before implementing or reviewing
that behavior. Read the dependencies named at the start of the reference. Follow
multiple rows when the task spans them; do not load every topic for a small edit.

## Essential boundaries and API selection

The Development Utility generates data-access classes from your database
schema. These live in `Generated Code\` folders and must never be edited
directly. You can extend them with hand-written `partial class` files.

Run `sync` after schema or generation-configuration changes to regenerate.
If the system uses `WhitelistedTables`, include each table before using its
generated APIs. EWL rejects nullable string columns; check compatibility
before promising a table-row replacement in a legacy migration.

Start with generated table retrievals and standard modifications. Use configured
custom retrievals/modifications for SQL that those APIs do not express, rather
than handwritten command factories or reader-to-DTO mapping. Use row constants
for generation-time lookup values, table constants for schema metadata, and
`SprocExecution` for direct procedure calls. Read the relevant reference for the
actual contract and provider limitations.

## Generated subsystems

These references follow the subsystem order in `DataAccessOps.cs`:

| Topic | Reading |
|---|---|
| Table constants, then row constants and `rowConstantTables` | [Constants](Constants.md) |
| Generated SQL command conditions | [Command conditions](Command%20Conditions.md) |
| Table and singleton retrievals, row extensions, small tables, companion-table and row-versioned caching | [Table retrievals](Table%20Retrievals.md) |
| Standard inserts/updates/deletes, validation, timestamps, hooks, and generated form items | [Standard modifications](Standard%20Modifications.md) |
| Custom-query declarations, naming, parameters, shared row types, and nullability | [Custom retrievals](Custom%20Retrievals.md) |
| Configured SQL writes and parameter binding | [Custom modifications](Custom%20Modifications.md) |
| ID allocation, sequences, generated Oracle procedures, and direct procedure calls | [Sequences and procedures](Sequences%20and%20Procedures.md) |

## Shared execution and configuration

- For any database-operation implementation or review, also read
  [transactions and caching](Transactions%20and%20Caching.md): automatic connections,
  snapshot boundaries, transaction-scoped retrieval caching, modification recovery,
  and deferred effects. Table-specific caching configuration stays in table retrievals.
- When editing data-access declarations, configuring table inclusion, or working
  with primary keys/string-key comparisons, read
  [table configuration](Table%20Configuration.md): whitelist scope, validation/filtering,
  declaration ordering, and key restrictions.
- When querying or modifying versioned business records, or configuring
  `revisionHistoryTables`, read [revision history](Revision%20History.md). This is
  distinct from row-versioned caching and affects both retrievals and modifications.

## Provider and related guidance

- For PostgreSQL client systems, also read [PostgreSQL data access](PostgreSQL.md).
- For MySQL client systems, also read [MySQL data access](MySQL.md).
- Load `ewl-database-migration` for schema changes and migration validation placement.
- Load `ewl-web-framework` when composing or reviewing generated form controls in web UI.
- Preserve access checks; load `ewl-authorization` when implementing or reviewing them.

When a detail or API differs from these examples, inspect generated output and
the EWL source references in the selected topic. Source paths are relative to
the EWL checkout, not necessarily the client system.
