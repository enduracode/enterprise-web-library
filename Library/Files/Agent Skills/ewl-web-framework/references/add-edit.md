# Combined add/edit and automatic-update pages

Before adding or reviewing this page, read [member ordering](member-ordering.md) and load [ewl-data-access](../../ewl-data-access/SKILL.md): this workflow adds page members and uses generated modifications, controls, and ID allocation. These dependencies apply to code sketches too. Read [pages](pages.md) when changing parameters, initialization, or routing. The action-scope rules needed for this pattern are included below; [forms](forms.md) covers other full-submit and conditional-validation patterns.

## Preferred combined pattern

For a page that adds records with an explicit submit action and edits existing records using automatic data updates, use separate branches with an early return for edit mode. Share controls through a private instance helper accepting the generated modification object. Avoid repeating mode conditions across actions, footer buttons, and data-update settings.

This example assumes a nullable `ServiceOrderId` page parameter and a nullable `serviceOrderRow` field populated in `init` when the ID is present. Reject a supplied ID that does not exist; do not silently turn it into insertion mode. Generated row/member names are system-specific.

```csharp
protected override string getResourceName() => serviceOrderRow is not null ? "Service order" : "Add service order";

protected override PageContent getContent() {
	if( serviceOrderRow is not null ) {
		var update = serviceOrderRow.ToModification();
		return new UiPageContent( dataUpdateModificationMethod: () => update.Execute(), isAutoDataUpdater: true )
			.Add( getFormItemList( update ) );
	}

	var insert = ServiceOrdersModification.CreateForInsert();
	// Set application-specific defaults here.

	return FormState.ExecuteWithActions(
		PostBack.CreateFull(
			modificationMethod: () => {
				insert.ServiceOrderId = MainSequence.GetNextValue();
				insert.Execute();
			},
			actionGetter: () => new PostBackAction( ParentResource ) ),
		() => new UiPageContent( contentFootActions: new ButtonSetup( ResourceName ) ).Add( getFormItemList( insert ) ) );
}

private FlowComponent getFormItemList( ServiceOrdersModification mod ) =>
	FormItemList.CreateStack()
		.AddItem( mod.GetCustomerNameFormItem( false ) )
		.AddItem( mod.GetCustomerEmailFormItem( false ) );
```

## Action scopes and persistence

`PageBase` already calls `getContent` within the page’s `DataUpdate` action scope. Edit mode needs no additional `ExecuteWithActions`. Constructing its controls there associates validation with data updates. The modification callback supplies persistence; `isAutoDataUpdater` enables the framework’s automatic-update navigation behavior and standard “Update Now” submit button.

Automatic updating does not mean saving each keystroke, blur, or browser-tab closure. It also does not run on every postback: intermediate postbacks skip the page’s data update. Saving occurs when the applicable data-update action runs successfully, after validation.

Add mode replaces the action scope with its full postback. Construct the `UiPageContent`, footer `ButtonSetup`, and shared controls inside that scope: controls associate validation with the current actions and `ButtonSetup` captures the current default action. Share the helper, not preconstructed form items. Allocate the ID inside the modification callback, after validation; navigate to the parent after successful insertion.

Deferred allocation avoids consuming IDs while rendering; it does not make sequential IDs secret or unguessable. Resource and operation authorization must work even when a caller knows or guesses an ID.

Use a meaningful record name in edit mode and an action-oriented resource name such as “Add service order” in add mode, so `ResourceName` can serve as the add-button label.

## Automatic edit-only pages

An edit-only page can use the same data-update settings without the insertion branch. For several generated modifications, collect their callbacks while constructing controls, then execute them in the data-update modification method:

```csharp
var content = new UiPageContent(
	dataUpdateModificationMethod: () => { foreach( var m in modMethods ) m(); },
	isAutoDataUpdater: true );
```

Do not execute persistence while building controls. Protect resource and operation access through `ewl-authorization` when the task includes restricted records. Use `ewl-web-testing` to verify required-field errors, successful add navigation, navigation-triggered edit updates, and “Update Now”.
