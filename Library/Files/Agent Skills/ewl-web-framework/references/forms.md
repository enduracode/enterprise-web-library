# Forms and validation

For TEWL input validation, handling individual validation results, aggregating errors, or adding context to messages, load `ewl-tewl` and read its [validation reference](../../ewl-tewl/references/validation.md). These patterns also apply outside web forms.

Load `ewl-data-access` for generated form controls, modification objects, and IDs. Read [member ordering](member-ordering.md) when adding, moving, or reviewing page members, including helpers. Read [pages](pages.md) when changing declarations, parameters, initialization, or routing. For automatic edits combined with explicit insertion, use the complete [add/edit workflow](add-edit.md).

## Explicit full-postback form

`FormState.ExecuteWithActions` associates controls and their validations with a `PostBack`. The postback runs validation, its modification method, and then its post-modification action. The example below uses an explicit submit for both new and existing records; it is not the automatic-edit pattern.

```csharp
protected override PageContent getContent() {
	var mod = ServiceOrderId.HasValue
		? serviceOrderRow!.ToModification()
		: ServiceOrdersModification.CreateForInsert();

	return FormState.ExecuteWithActions(
		PostBack.CreateFull(
			modificationMethod: () => {
				if( !ServiceOrderId.HasValue )
					mod.ServiceOrderId = MainSequence.GetNextValue();
				mod.Execute();
			},
			actionGetter: () => new PostBackAction( ParentResource ) ),
		() => new UiPageContent( contentFootActions: new ButtonSetup( "Submit" ) )
			.Add( FormItemList.CreateStack()
				.AddItem( mod.GetCustomerNameFormItem( false ) )
				.AddItem( mod.GetCustomerEmailFormItem( false ) ) ) );
}
```

Construct the content, footer button, and controls inside that callback. Controls associate validation with the current actions; `ButtonSetup` captures the current default action. Do not prebuild them outside the intended scope. Allocate new IDs only in the successful modification callback, not while rendering. Reuse the web request’s automatic database connection/modification lifecycle.

## Generated form items

Generated modification objects supply controls and validation. The first boolean parameter commonly controls whether the field is optional; verify the generated overload instead of extrapolating it to every control.

```csharp
mod.GetCustomerNameFormItem( false )
mod.GetCustomerEmailFormItem( false )
mod.GetServiceTypeIdRadioListFormItem(
	RadioListSetup.Create( items.Select( i => SelectListItem.Create( (int?)i.Id, i.Name ) ) ) )
mod.GetNotesFormItem( true, controlSetup: TextControlSetup.Create( numberOfRows: 4 ) )
mod.GetBudgetFormItem( label: "Amount".ToComponents(), allowEmpty: false, minValue: 10, valueStep: 5 )
```

## Field-specific instructions

Put brief instructions for a specific control in its form-item label. Start with the label text, then append a `LineBreak` and a `SideComments` component containing the instructions.

```csharp
mod.GetNotesFormItem(
	true,
	label: "Notes".ToComponents()
		.Append( new LineBreak() )
		.Append( new SideComments( "Include the check number and invoices paid.".ToComponents() ) )
		.Materialize() )
```

## Conditional validation

Visibility alone does not disable validation. Use `FormState.ExecuteWithValidationPredicate` around construction of controls whose values become irrelevant:

```csharp
FormState.ExecuteWithValidationPredicate(
	() => customerHasBudget.Value,
	() => mod.GetBudgetFormItem( false ).ToComponentCollection() );
```

Ensure controlling values have validated before reading them. Handle invalid controlling selections explicitly; do not access an uninitialized `DataValue`. When a field becomes irrelevant, deliberately clear or preserve its persisted value according to the domain rule. See [temporary state and client-side changes](client-side.md) for controlling values and conditional display.

Intermediate postbacks have different processing semantics. Use the [partial-update workflow](partial-updates.md); do not infer its validation behavior from this full-submit example.
