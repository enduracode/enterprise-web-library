# Tables

Load `ewl-data-access` when retrieving or modifying persisted rows and `ewl-authorization` for protected rows or bulk operations. Read [forms](forms.md) when composing custom postbacks and [member ordering](member-ordering.md) when adding/moving/reviewing page members.

## Basic table

Create a table with `EwfTable.Create`, add data rows with `AddData`:

```csharp
EwfTable.Create(
		caption: "Service orders",
		fields: new EwfTableField( size: 1.ToPercentage() )
			.Append( new EwfTableField( size: 3.ToPercentage() ) )
			.Append( new EwfTableField( size: 6.ToPercentage() ) )
			.Materialize(),
		headItems: EwfTableItem.Create(
				"ID".ToCell().Append( "Customer".ToCell() ).Append( "Bicycle".ToCell() ).Materialize() )
			.ToCollection(),
		defaultItemLimit: DataRowLimit.Fifty )
	.AddData(
		ServiceOrdersTableRetrieval.GetRows(),
		i => EwfTableItem.Create(
			i.ServiceOrderId.ToString().ToCell()
				.Append( i.CustomerName.ToCell() )
				.Append( i.BicycleDescription.ToCell() )
				.Materialize() ) )
```

## Field sizing

Field sizes use proportions (not required to sum to 100%). The `.ToPercentage()` call is just a helper:

```csharp
fields: new EwfTableField( size: 1.ToPercentage() )
	.Append( new EwfTableField( size: 3.ToPercentage() ) )
	.Append( new EwfTableField( size: 8.ToPercentage() ) )
	.Materialize()
```

## Row activation

Make rows clickable by adding an `activationBehavior` to the item setup:

```csharp
EwfTableItem.Create(
	cells,
	setup: EwfTableItemSetup.Create(
		activationBehavior: ElementActivationBehavior.CreateHyperlink( new EditPage( i.Id ) ) ) )
```

Check authorization before creating links:

```csharp
var page = new EditPage( i.Id );
setup: EwfTableItemSetup.Create(
	activationBehavior: page.UserCanAccess ? ElementActivationBehavior.CreateHyperlink( page ) : null )
```

## Item limiting

`defaultItemLimit` limits initially visible rows for performance. Users can show more via built-in buttons:

```csharp
EwfTable.Create( defaultItemLimit: DataRowLimit.Fifty )
```

Available limits: `DataRowLimit.Fifty`, `DataRowLimit.FiveHundred`, `DataRowLimit.Unlimited`.

## Table actions

Add buttons above the table:

```csharp
EwfTable.Create(
	tableActions: new HyperlinkSetup( new CreatePage(), "Add New" ).ToCollection() )
```

## Head items

Header rows use `EwfTableItem.Create` with cell collections:

```csharp
headItems: EwfTableItem.Create(
		"Name".ToCell().Append( "Email".ToCell() ).Append( "Role".ToCell() ).Materialize() )
	.ToCollection()
```

## Building cells

Use `.ToCell()` to convert strings or component collections to table cells:

```csharp
i.Name.ToCell()
"Active".ToComponents().ToCell()
new EwfHyperlink( target, new StandardHyperlinkStyle( "Edit" ) ).ToCell()
```

## Reorderable rows

For drag-and-drop reordering, pass `rankId` to the item setup:

```csharp
EwfTableItemSetup.Create( rankId: i.OrderRankId )
```

## ColumnPrimaryTable

For transposed tables where items render as columns instead of rows:

```csharp
ColumnPrimaryTable.Create( fields: /* ... */ )
	.AddData( items, i => EwfTableItem.Create( /* cells */ ) )
```

## AddData selector

The `AddData` method takes a data sequence and a selector function. Selectors only execute for rows that are actually drawn (respecting item limits):

```csharp
.AddData(
	dataRows,
	i => EwfTableItem.Create(
		i.Name.ToCell().Append( i.Email.ToCell() ).Materialize(),
		setup: EwfTableItemSetup.Create( /* ... */ ) ) )
```

## Selectable rows with group actions

For tables with checkboxes and bulk operations, use `selectedItemActions` and row identities supplied through `EwfTableItemSetup.Create`. The table supplies the checkbox column; do not add an `ItemIdCell`.

```csharp
EwfTable.Create(
	idBase: "records",
	selectedItemActions: SelectedItemAction.CreateWithFullPostBackBehavior<int>( "Delete selected", ids => { /* authorize, validate, then delete */ } )
		.ToCollection() )
.AddData(
	rows,
	i => EwfTableItem.Create(
		EwfTableItemSetup.Create( id: new SpecifiedValue<int>( i.Id ) ),
		i.Name.ToCell() ) )
```

Keep IDs unique and stable. EWL checks for a nonempty selection; the operation must still resolve all IDs server-side, recheck caller authority and current eligibility/ownership, and validate the entire batch before writes. Use the framework-managed modification transaction. Do not silently discard unauthorized or missing IDs. Explain whether selection applies only to the displayed page; this example does not retain selections across navigation.

## Sorting and numbered paging

`defaultItemLimit` provides show-more behavior, not database or numbered pagination. `AddData` enumerates its supplied data even when it defers constructing individual displayed items. Do not mistake limiting rendered items for a bounded database query, and do not accumulate totals inside the selector.

Sorting is application-owned: use validated sort/direction page parameters, header hyperlinks, and an ordered source sequence. Allowlist supported sort keys. Apply the chosen ordering plus a stable ID tie-breaker before paging. For numbered paging, retrieve one authorized page of data and its count, pass that page to the table with `DataRowLimit.Unlimited`, and compose previous/next links preserving filters and ordering. Sort links should reset the page. Do not invent sort-key or numbered-pagination parameters on `EwfTableField` or `EwfTable`.

Current source contracts: `Core/EnterpriseWebFramework/Layout/Tables/EwfTable.cs`, `EwfTableItemSetup.cs`, `SelectedItemAction.cs`, and `TableStatics.cs`. Verify the consuming package; older examples using public `SelectedItemAction<T>` or `EwfTableItemSetup` constructors are not current.
