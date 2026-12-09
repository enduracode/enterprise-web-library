# Intermediate postbacks and component state

Read [member ordering](member-ordering.md) when adding or reviewing page members, including code sketches. Read [forms](forms.md) for the save-action scope; load `ewl-data-access` for generated row controls and persistence. This workflow includes state attachment, region boundaries, validation, and focus together.

## Preview and save

When save should apply the last displayed preview, let the intermediate postback own the filter controls and update the URL parameters. On each request, use those parameters to rebuild the batch for the preview and for the save callback. A full save need not validate the current filter controls; edits that have not been previewed do not change its batch.

Once a full-page postback starts, EWL opens a modal processing dialog and suppresses another submission from that page while it is open. A separate client-side guard is unnecessary just to prevent overlapping submits from the same page. A submit before the next preview starts can still apply the currently displayed batch.

Use the generated form item when a filter control maps directly to a page parameter. When several controls together determine one parameter, bind the temporary inputs with [`DataValue<T>` control extensions](client-side.md#temporary-values-with-datavalue) and assign the combined parameter in the intermediate postback’s modification callback.

One way to compose this page is to build the form inside an outer full-save `ExecuteWithActions`, then construct the filter controls inside a nested intermediate scope. Pass only the intermediate action to that inner scope when the filter is preview-only. An inner scope replaces the active actions rather than inheriting them; include the outer actions explicitly only if the controls need to validate for both. See [forms](forms.md#explicit-full-postback-form) for the action ordering.

`CreateIntermediate`’s secondary `validationAction` is separate from the list of actions that validate the inner controls. If you omit it, the postback captures the first action in the scope where it is **created**, which is the outer scope if it is an argument to the inner `ExecuteWithActions`. If that secondary action is a postback, a control or button must register it on the page. Just creating it or entering its scope does not register it. A conditional footer can leave it unregistered, causing EWL to throw while rendering the intermediate action’s JavaScript. Intermediate actions supplied by the page shell can capture the same outer action.

If intermediate actions depend on the save postback, keep its button available across those page states. For a batch with no eligible items, guard the save callback with a user-correctable message before writing. If save is intentionally unavailable in some states, make sure the picker and shell are constructed in a scope with a registered secondary action, such as the page’s normal `DataUpdate` scope.

For example, a work-order preview could show the proposed priority assignments for work orders due on or after an optional `LocalDate? startDate`. In this sketch, `getPendingChanges` returns the batch in stable order, or an empty batch until a date is selected. `getPreview` renders it, and `applyChanges` persists it. Construct the preview state from the same batch, and keep the date control outside the results update region so its input survives the refresh.

```csharp
var changes = getPendingChanges( StartDate );
return FormState.ExecuteWithActions(
	PostBack.CreateFull(
		modificationMethod: () => {
			if( !changes.Any() )
				throw new DataModificationException( "No work orders need a priority update." );
			applyChanges( changes );
		} ),
	() => {
		var previewRegion = new UpdateRegionSet();
		var filter = FormState.ExecuteWithActions(
			PostBack.CreateIntermediate( previewRegion, id: "startDate" ),
			() => parametersModification.GetStartDateFormItem(
					label: "Due on or after".ToComponents(),
					controlSetup: DateControlSetup.Create( valueChangedAction: FormState.Current.DefaultAction ) )
				.ToComponentCollection() );

		var previewState = ComponentStateItem.Create(
			"preview",
			changes.Select( i => ( workOrderId: i.row.WorkOrderId, currentPriorityId: i.row.PriorityId, i.newPriorityId ) ).Materialize(),
			value => value is not null,
			includeInChangeDetection: true );

		return new UiPageContent( contentFootActions: new ButtonSetup( "Update work orders" ) )
			.Add( filter )
			.Add(
				new FlowIdContainer(
					new Section( "Affected work orders", getPreview( changes ), style: SectionStyle.Box, etherealContent: previewState.ToCollection() )
						.ToCollection(),
					updateRegionSets: previewRegion ) );
	} );
```

## Choose the list abstraction

For an append-only stack starting with one item, prefer `ExpandableStackList`: supply a stable `idBase`, an item getter, and an item limit, then use `GetListWithAddItemContent`. It wires component state, a tail region, and focus and omits the add action at the limit. For persisted initial rows or different state semantics, compose the same mechanisms explicitly as below.

## Append rows without losing typed values

Build the list and its controls inside the full save postback’s `FormState.ExecuteWithActions` callback (or the page’s existing data-update scope for automatic edits). The helper below takes a stable, ordered snapshot of persisted rows through `initialCount` and an `itemGetter` that constructs the appropriate generated control/modification for each index. Materialize persisted rows in deterministic order, retain the same row-to-index mapping on every rebuild, and collect modifications for the save callback. The helper only changes presentation state; the full save callback authorizes and persists the validated rows in the request’s modification transaction.

```csharp
private IReadOnlyCollection<FlowComponent> getRows( int initialCount, Func<int, ComponentListItem> itemGetter ) {
	const int limit = 100;
	var minimumCount = Math.Max( initialCount, 1 );
	if( minimumCount > limit )
		throw new UserCorrectableException( "There are too many existing rows to edit on this page." );
	var count = ComponentStateItem.Create( "rowCount", minimumCount, v => v >= minimumCount && v <= limit, false );
	var region = new UpdateRegionSet();
	var list = new StackList(
		Enumerable.Range( 0, count.Value ).Select( itemGetter ).Materialize(),
		setup: new ComponentListSetup(
			lastItemAutofocusCondition: AutofocusCondition.PostBack( "addRow" ),
			tailUpdateRegions: new TailUpdateRegion( region, 0 ),
			etherealContent: count.ToCollection() ) );
	var add = PostBack.CreateIntermediate(
		region,
		id: "addRow",
		modificationMethod: () => {
			if( count.Value < limit )
				count.Value += 1;
		},
		reloadBehaviorGetter: () => new PageReloadBehavior( focusKey: "addRow" ) );
	return list.Append<FlowComponent>(
		new EwfButton( new StandardButtonStyle( "Add another row" ), behavior: new PostBackBehavior( postBack: add ) ) ).Materialize();
}
```

Use unique state/postback IDs for each instance. `itemGetter` must build existing controls in stable order and append new controls after them; it must not execute writes. Construct controls in the save scope, not in an add-action scope, so required fields do not block ordinary append operations. The intermediate action defaults its `validationAction` to the first current action. The example deliberately keeps the button present at the limit and makes its callback a no-op; disabling/removing it needs the corresponding update-region design. Guarding the increment matters because the state validator checks incoming/default values, not assignments to `Value`.

`TailUpdateRegion( region, 0 )` replaces zero existing trailing items and admits appended items. Existing control values remain available for the later full save. Attaching `count` through `etherealContent` makes it part of the component tree; merely creating the state item is insufficient. The state’s ID, validator, and default must remain consistent. Do not replace the whole list to append one row, since form values inside a replaced region are forgotten. Do not change controls/state outside declared regions. For deletion, replacement, or reordering, design boundaries and stable identities for that operation rather than reusing this append-only recipe.

The matching `focusKey` and `lastItemAutofocusCondition` focus the first eligible control in the new last item. Scope focus to the intended action. The current implementation uses full-page intermediate postbacks; do not promise asynchronous network updates simply because update regions exist.

## Validation and persistence are separate

An intermediate postback skips the page data update and executes its own associated validations/modification. Do not persist rows in the append callback. The selected `validationAction` is for secondary validation, not for executing its save callback.

In the current implementation, ordinary secondary “validate changes only” processing returns immediately in `PageBase.processValidationActionAfterIntermediatePostBack`; it does not rerun all save validations. After a previously failing action, the framework can revalidate that action to maintain displayed errors. Consequently, neither “Add always validates the whole form” nor “intermediate postbacks never validate anything” is correct. Verify the consuming EWL version when depending on this behavior; the public `CreateIntermediate` summary alone is insufficient.

On full save, validate all relevant controls and domain rules, authorize the affected records, and execute the collected modifications atomically. Allocate new IDs only there. If optional blank rows are skipped, distinguish validated empty values from controls whose validation was deliberately skipped. Do not use an uninitialized temporary value. Avoid delete/reinsert persistence when stable child IDs or external references must survive.

## Durable state and change detection

`ComponentStateItem<T>` supplies hidden-field state available while building the page. `DataValue<T>` supplies temporary values populated by control validation. EWL JSON-serializes and deserializes component state; pass a supported typed value instead of formatting your own string. Attach the item to the component tree, such as through a preview section’s `etherealContent`, inside the region it belongs to.

- **Editable durable state:** Pass the current persisted value as `durableValue`, set `includeInChangeDetection: true`, and create the item in the scope of the actions that use its changes. Validate incoming values and explicitly persist the accepted value in the modification callback.
- **Read-only concurrency snapshot:** Pass a minimal server-rebuilt projection as `durableValue`, such as tuples of record IDs and the values relevant to the proposed update. Use `Materialize()` to take a read-only snapshot of the projection. EWL hashes the serialized durable value of every attached item opted into change detection before running a postback. This check is page-wide, independent of the item’s action scope. Use deterministic order: reuse the display order if a reorder should invalidate the preview, or sort by a stable key if order should not matter. Save from the server-rebuilt batch without reading or persisting the posted state item’s `Value`.
- **Transient UI state:** For an append count or similar temporary value, use a valid default and `includeInChangeDetection: false`.

Action-level change detection, such as `skipModificationIfNoChanges`, compares posted state with the durable value using the type’s equality comparer, not the serialized form hash. A deserialized collection can compare unequal even when its elements match. A read-only snapshot can participate in the page-wide check without belonging to an action whose skip decision depends on editable values. Change detection does not persist state or authorize an operation. Validate and authorize the server-side batch separately.

The page-wide check rejects changes visible to the postback request before it writes. It does not lock the query’s results against later writes. Re-reading in the modification callback does not refresh a request’s database snapshot. If the operation needs stronger guarantees for concurrent writes, use an appropriate transaction design; see [transactions and caching](../../ewl-data-access/Transactions%20and%20Caching.md).

## Verify the whole interaction

Use `ewl-web-testing` to enter values, append repeatedly, confirm old values survive and focus moves to the new row, try an append after a failed save, reach the row limit, and submit successfully. Check durable-state change detection when applicable. Read current contracts in `Core/EnterpriseWebFramework/Layout/Lists/Stack/ExpandableStackList.cs`, `Page Infrastructure/Page Structure/ComponentStateItem.cs`, `Page Infrastructure/Form Submission/PostBack.cs`, and `Page Infrastructure/PageBase.cs` under `Core/EnterpriseWebFramework`.

For a preview-and-save page, also follow the [stale preview test](../../ewl-web-testing/SKILL.md#testing-stale-previews), including the empty state.
