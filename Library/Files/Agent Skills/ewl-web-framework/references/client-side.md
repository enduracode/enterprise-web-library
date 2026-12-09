# Temporary state and client-side changes

Read [forms](forms.md) for action scopes and conditional validation. Load `ewl-data-access` for generated controls/modifications; read [member ordering](member-ordering.md) when adding or reviewing page members. These are instant browser-side changes and temporary control values; for state across intermediate postbacks, use [partial updates](partial-updates.md).

## Temporary values with DataValue

`DataValue<T>` tracks a value not directly persisted. It is not hidden-field state that automatically survives requests; control processing supplies posted values when its validation runs.

For temporary form inputs, use the matching `DataValue<T>` extension, such as `ToDropDown` or `ToNumberControl`, in the intended action scope. The extension writes the validated value to the `DataValue`; a manual validation callback that only copies the value is unnecessary. Read `.Value` after validation in the action that uses it. Prefer generated form items for controls backed directly by a modification object or page parameter.

For an optional nullable drop-down, pass only the actual choices and let EWL add the placeholder. An empty default-value item label (`""`) and `placeholderIsValid: true` give a valid, clearable placeholder. An explicit null-ID item takes the placeholder’s place. Use `DropDownSetup.Create( ..., placeholderText: ... )` to customize its text. The nullable numeric `ToDropDown` overloads default `placeholderIsValid` to true; check the overload you use.

```csharp
var customerHasBudget = new DataValue<bool>( ServiceOrderId.HasValue, () => serviceOrderRow!.Budget.HasValue );
```

Bind it to a checkbox using `ToFlowCheckbox`. Build dependent controls inside `nestedContentGetter`; apply `FormState.ExecuteWithValidationPredicate` there so an unchecked box skips irrelevant budget validation. The following fragment illustrates clearing the persisted value through a callback defined while building the nested control:

```csharp
customerHasBudget.ToFlowCheckbox(
	"Customer has budget".ToComponents(),
	setup: FlowCheckboxSetup.Create( nestedContentGetter: () => /* nested controls */ ),
	additionalValidationMethod: validator => {
		if( !customerHasBudget.Value )
			budgetClearer!();
	} )
```

Initialize `budgetClearer` in the nested-content construction to assign the modification’s nullable budget field to null. Do not assume hiding the control clears data or skips validation.

When another control also needs to clear the budget, the helper that builds the budget controls can expose the clearer as an `out Action`. The other control invokes it from its validation method when its validated value makes the budget irrelevant. The clearer changes the pending value on the modification object; the post-back’s modification method still performs the database write.

## Client-side page modification

`PageModificationValue<T>` drives instant client-side display or class changes from control values:

```csharp
var serviceTypeIdPmv = new PageModificationValue<int?>();

mod.GetServiceTypeIdRadioListFormItem(
	RadioListSetup.Create( items, itemIdPageModificationValue: serviceTypeIdPmv ) );

var displaySetup = serviceTypeIdPmv
	.ToCondition( ( (int?)ServiceTypesRows.GeneralService ).ToCollection() )
	.ToDisplaySetup();

var classes = serviceTypeIdPmv
	.ToCondition( ( (int?)ServiceTypesRows.FlatTireRepair ).ToCollection() )
	.ToElementClassSet( ElementClasses.FlatTire );
```

Connect the resulting setup to the affected component. Reconstruct the same visibility/classes on the server; browser-side presentation does not replace server validation. If a controlling selection can be invalid, use its validation-error notification to guard dependent predicates. Keep validation predicates and data-clearing behavior consistent with the chosen business rule.

For application stylesheet registration or palette/font changes, read [branding and styling](styling.md).
