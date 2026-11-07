---
name: ewl-page-advanced
description: Advanced EWL page patterns including forms, PostBack, validation, client-side modification, and component state
---

## Creating a form with PostBack

Forms use `FormState.ExecuteWithActions` to connect form controls to a
`PostBack`. PostBack execution has three stages: form validation, modification
method, and post-modification action.

```csharp
protected override PageContent getContent() {
	var mod = ServiceOrderId.HasValue
		? serviceOrderRow.ToModification()
		: ServiceOrdersModification.CreateForInsert();

	return FormState.ExecuteWithActions(
		PostBack.CreateFull(
			modificationMethod: () => {
				if( !ServiceOrderId.HasValue )
					mod.ServiceOrderId = MainSequence.GetNextValue();
				mod.Execute();
			},
			actionGetter: () => new PostBackAction( ParentResource ) ),
		() => {
			var content = new UiPageContent( contentFootActions: new ButtonSetup( "Submit" ) );
			var formItemList = FormItemList.CreateStack()
				.AddItem( mod.GetCustomerNameFormItem( false ) )
				.AddItem( mod.GetCustomerEmailFormItem( false ) );
			content.Add( formItemList );
			return content;
		} );
}
```

## Form items from modifications

Modification objects generate form controls with built-in validation. The first
boolean parameter typically controls whether the field is optional.

```csharp
mod.GetCustomerNameFormItem( false )
mod.GetCustomerEmailFormItem( false )
mod.GetServiceTypeIdRadioListFormItem(
	RadioListSetup.Create( items.Select( i => SelectListItem.Create( (int?)i.Id, i.Name ) ) ) )
mod.GetNotesFormItem( true, controlSetup: TextControlSetup.Create( numberOfRows: 4 ) )
mod.GetBudgetFormItem( label: "Amount".ToComponents(), allowEmpty: false, minValue: 10, valueStep: 5 )
```

## Validation predicates

Use `FormState.ExecuteWithValidationPredicate` to conditionally skip validation
for hidden or irrelevant controls:

```csharp
FormState.ExecuteWithValidationPredicate(
	() => customerHasBudget.Value,
	() => mod.GetBudgetFormItem( false ).ToComponentCollection() );
```

## Temporary state with DataValue

`DataValue<T>` tracks a temporary value that is not directly persisted:

```csharp
var customerHasBudget = new DataValue<bool>( ServiceOrderId.HasValue, () => serviceOrderRow.Budget.HasValue );
```

Use with checkboxes via `ToFlowCheckbox`:

```csharp
customerHasBudget.ToFlowCheckbox(
	"Customer has budget".ToComponents(),
	setup: FlowCheckboxSetup.Create( nestedContentGetter: () => /* nested controls */ ),
	additionalValidationMethod: validator => {
		if( !customerHasBudget.Value )
			budgetClearer!();
	} )
```

## Client-side page modification

`PageModificationValue<T>` enables instant client-side changes based on form
control values:

```csharp
var serviceTypeIdPmv = new PageModificationValue<int?>();

// Connect to a radio list
mod.GetServiceTypeIdRadioListFormItem(
	RadioListSetup.Create( items, itemIdPageModificationValue: serviceTypeIdPmv ) );

// Toggle visibility based on value
var displaySetup = serviceTypeIdPmv
	.ToCondition( ( (int?)ServiceTypesRows.GeneralService ).ToCollection() )
	.ToDisplaySetup();

// Toggle CSS classes based on value
var classes = serviceTypeIdPmv
	.ToCondition( ( (int?)ServiceTypesRows.FlatTireRepair ).ToCollection() )
	.ToElementClassSet( ElementClasses.FlatTire );
```

## Intermediate post-backs and component state

Intermediate post-backs update parts of a page without fully processing the
form. They require declaring which regions change.

```csharp
var requestLineCount = ComponentStateItem.Create( "requestLineCount", initialValue, v => v > 0, false );
var updateRegion = new UpdateRegionSet();

// Button triggers intermediate post-back
new EwfButton(
	new StandardButtonStyle( "Add line" ),
	behavior: new PostBackBehavior(
		postBack: PostBack.CreateIntermediate(
			updateRegion,
			id: "addLine",
			modificationMethod: () => requestLineCount.Value += 1 ) ) );
```

`ComponentStateItem` stores data in a hidden field across intermediate
post-backs. Place it within the component tree so it is automatically
discarded when its containing region is rebuilt by another post-back.

Use `tailUpdateRegions` in `ComponentListSetup` to declare that new items
added to a list belong to a specific update region.

## Managing keyboard focus

Wrap components in `FlowAutofocusRegion` to control focus:

```csharp
// Focus first control on initial request
content.Add( new FlowAutofocusRegion( AutofocusCondition.InitialRequest(), formItemList.ToCollection() ) );

// Focus after a specific post-back using a focus key
PostBack.CreateIntermediate( region, id: "add", reloadBehaviorGetter: () => new PageReloadBehavior( focusKey: "add" ) );
// In ComponentListSetup:
lastItemAutofocusCondition: AutofocusCondition.PostBack( "add" )
```

## Auto-saving edit pages

For edit pages that save automatically (no explicit Submit button):

```csharp
var content = new UiPageContent(
	dataUpdateModificationMethod: () => { foreach( var m in modMethods ) m(); },
	isAutoDataUpdater: true );
```

## Combined add/edit pages

For a page that adds records with an explicit submit action and edits existing
records using automatic data updates, prefer separate branches with an early
return for edit mode. Share the controls through a private instance helper
accepting the generated modification object. Avoid repeating mode conditions
across action selection, footer buttons, and data-update settings.

The example assumes a nullable `ServiceOrderId` page parameter and a
`serviceOrderRow` field loaded in `init` when the ID is present:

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

`PageBase` already calls `getContent` within the page’s `DataUpdate` action
scope, so edit mode needs no additional `ExecuteWithActions`. The modification
callback supplies persistence; `isAutoDataUpdater` enables the framework’s
automatic-update navigation behavior and standard “Update Now” submit button.
It does not mean every keystroke is immediately saved.

Add mode replaces the action scope with its full postback, allocates the ID
inside the modification callback, and navigates to the parent after success.
Create the `UiPageContent`, footer `ButtonSetup`, and shared controls inside
that scope: controls associate their validations with the current actions,
and `ButtonSetup` captures the current default action. Do not prebuild the
shared form items outside the appropriate scope. Use a meaningful record name
in edit mode and an action-oriented resource name such as “Add service order”
in add mode so `ResourceName` also serves as the add-button label.
