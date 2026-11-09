# Revision history

For database-operation implementation or review, also read
[transactions and caching](Transactions%20and%20Caching.md) and the relevant
retrieval or modification reference. Read [table configuration](Table%20Configuration.md)
when editing declarations; revision-history configuration does not opt a table
into the whitelist.

Tables in `revisionHistoryTables` in `Development.xml` get automatic
versioning. Retrieval and modification classes are revision-history-aware:
retrievals return only the latest revision, and modifications automatically
create new revisions.

Custom retrieval queries are NOT revision-history-aware; you must join:

```sql
SELECT s.* FROM SomeTableRevisions s
JOIN Revisions r ON r.RevisionId = s.SomeTableRevisionId
	AND r.LatestRevisionId = r.RevisionId
```

Custom SQL modifications do not acquire the standard modification generator's
revision-history behavior. Preserve the system's revision semantics when choosing
between standard modifications and custom SQL; inspect the generated APIs.

## Framework source references

- `Development Utility/CodeGeneration/DataAccess/DataAccessOps.cs` — configuration
  passed to the retrieval and standard modification generators.
- `Development Utility/CodeGeneration/DataAccess/Subsystems/TableRetrievalStatics.cs`
  and `Development Utility/CodeGeneration/DataAccess/Subsystems/StandardModification/`
  — revision-aware generation.
