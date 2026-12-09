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

For a single-save form, construct the page content, controls, and footer button inside the full postback’s action scope, as above. Controls register validation with the active actions, and `ButtonSetup` captures the default action. Put a postback where it is used, such as directly in `ExecuteWithActions` or `PostBackBehavior`. Keep it in a local when the same postback instance is deliberately needed in more than one place; don’t share actions between controls just because they are on the same page.

`getContent` starts in the page’s `DataUpdate` scope. A nested `ExecuteWithActions` replaces the active action list for its callback and restores the outer list afterward. Its first action supplies the default unless overridden. To share a control’s validation, explicitly include the outer actions in the inner list. If the intermediate action should be the control’s default, pass `PostBack.CreateIntermediate( ... ).Add( FormState.Current.DataModificationActions )` as the inner action list. The outer list is read before the inner scope starts. See [partial updates](partial-updates.md#preview-and-save) for when to keep actions independent and how secondary validation affects registration.

Allocate new IDs only in the successful modification callback, not while rendering. Reuse the web request’s automatic database connection/modification lifecycle.

For counted success messages, Humanizer’s `ToQuantity` produces the count and the correct noun form. For example, `"work order".ToQuantity( count ) + " updated."` produces “1 work order updated.” or “2 work orders updated.”

## Modification delegates from form helpers

When reusable controls need to supply work for the save, build them inside the caller’s form-action scope and expose a delegate through an `out` parameter. The delegate can close over the modification object or values populated by the controls’ validators. Invoke it during the caller’s modification method after successful validation, in the order required by the save. Keep work that doesn’t depend on the controls in the caller.

- Use `out Action` when the delegate needs no arguments and returns no value. `BlobFileManager` supplies a modification method that persists the validated upload and supplies the file ID through a setter.
- Use `out Action<T>` or a delegate with more parameters for values the caller supplies during the save. `AuthenticationStatics.GetPasswordModificationFormItems` supplies an `Action<int>` so the caller can pass a user ID after inserting or updating the user.
- Use `out Func<TResult>` or a `Func` with parameters when the caller needs a result. For example, an address editor can expose a `Func<bool, int?>` that takes a flag indicating whether an address row must exist and returns the address ID for the parent modification.

Set up the caller’s delegate variable before registering the modification method, and assign it while building the controls. If the controls may be omitted or their validation may be skipped, make it explicit when the delegate can run and what it should do in that case.

Use a deferred delegate when the helper contributes work to the save. Don’t add one just to reorder independent page sections. A preview-only picker can build its section in its own action scope, followed by the batch query and save logic.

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

A helper can also return an `out Action` to clear a pending value during validation. Invoke it from the controlling field’s validator after that field has validated. It should only update form state or a modification object; save the data during the modification phase. See the [budget-clearer example](client-side.md#temporary-values-with-datavalue).

Intermediate postbacks have different processing semantics. Use the [partial-update workflow](partial-updates.md); do not infer its validation behavior from this full-submit example.
