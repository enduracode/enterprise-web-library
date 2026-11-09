# Constants

Read [table configuration](Table%20Configuration.md) when configuring table inclusion
or ordering declarations. For live lookup values, read [table retrievals](Table%20Retrievals.md)
instead of treating generation-time constants as current data.

## Table constants

For every included table, EWL automatically generates schema constants in
`DataAccess.TableConstants`; no separate `tableConstantTables` setting is
needed:

```csharp
ServiceOrdersTable.Name
ServiceOrdersTable.CustomerNameColumn.Name
ServiceOrdersTable.CustomerNameColumn.Size
```

`<Table>Table.Name` is the database-qualified table name. Each non-rowversion
column has a nested `<Column>Column` class with `Name` and `Size` constants.
For character columns, `Size` is the storage length used for string limits;
it is not a row count or a business-rule limit. Prefer these over repeated
schema-name strings and hard-coded maximum lengths when schema metadata is
needed. Generated form items already use schema metadata.

These describe **schema**, whereas row constants describe selected **data**.
They do not replace generated retrieval/modification APIs or parameterized
SQL values. Secondary databases and nondefault schemas affect namespaces;
inspect the actual generated output rather than assuming a namespace.

## Row constants

Stable lookup tables declared in `Development.xml` as `rowConstantTables`
produce classes in `DataAccess.RowConstants`, normally named `<Table>Rows`.
They contain values copied from the development database **at generation
time**, not live row retrievals:

```csharp
UserRolesRows.Administrator
ServiceTypesRows.GeneralService
EmailTemplatesRows.Reminder
```

Configure in `Development.xml`:

```xml
<database>
	<rowConstantTables>
		<table tableName="UserRoles" nameColumn="RoleName" valueColumn="UserRoleId" orderByColumn="UserRoleId" />
	</rowConstantTables>
	<SmallTables>
		<Table>UserRoles</Table>
	</SmallTables>
</database>
```

- `nameColumn` supplies C# member names and display names; `valueColumn`
  supplies their typed values. Prefer these constants over magic IDs or
  hand-maintained enums that simply duplicate lookup rows.
- Values are `const` where C# permits (and can be used in switches and
  constant patterns); values requiring construction are `static readonly`.
- `GetNameFromValue(value)` and `GetValueFromName(name)` use the generated
  mapping, not current database contents. Names are copied as stored;
  fixed-width SQL strings can include padding, so trim for display when
  appropriate.
- Specifying `orderByColumn` also generates `GetValuesToNames()` and
  `GetListItems()`, in that order. Without it those list APIs are not
  generated. Inspect output for exact identifiers and value types.
- Keep lookup IDs/names consistent across installations through migrations
  and regenerate after changing them. Runtime-editable names should usually
  be read through retrieval rows instead of treated as generated constants.
- Add the table to `WhitelistedTables` if a whitelist exists. Declaring it
  in `rowConstantTables` does not implicitly whitelist it or make it small.

## Framework source references

- `Development Utility/CodeGeneration/DataAccess/Subsystems/TableConstantStatics.cs`
  — schema constants.
- `Development Utility/CodeGeneration/DataAccess/Subsystems/RowConstantStatics.cs`
  — row-constant identifiers, mappings, and ordered list APIs.
