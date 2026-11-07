# Intermediate postbacks and component state

Read [member ordering](member-ordering.md) when adding or reviewing page members, including code sketches. Read [forms](forms.md) for the save-action scope; load `ewl-data-access` for generated row controls and persistence. This workflow includes state attachment, region boundaries, validation, and focus together.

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

`ComponentStateItem` supplies hidden-field state available while building the page. `DataValue` supplies temporary values populated by control processing; it is not a substitute for component state. Pass the current persistent value as `durableValue` when state represents durable data and set `includeInChangeDetection: true` when changing it affects what the current action persists. Create it within the intended action scope, attach it to the component tree, validate incoming values, and explicitly persist its value in that action. The flag enables change detection; it does not save state automatically. For a transient append count, use a valid initial/default count and `false`, as above. Never treat client-held state as authorization.

## Verify the whole interaction

Use `ewl-web-testing` to enter values, append repeatedly, confirm old values survive and focus moves to the new row, try an append after a failed save, reach the row limit, and submit successfully. Check durable-state change detection when applicable. Read current contracts in `Core/EnterpriseWebFramework/Layout/Lists/Stack/ExpandableStackList.cs`, `Page Infrastructure/Page Structure/ComponentStateItem.cs`, `Page Infrastructure/Form Submission/PostBack.cs`, and `Page Infrastructure/PageBase.cs` under `Core/EnterpriseWebFramework`.
