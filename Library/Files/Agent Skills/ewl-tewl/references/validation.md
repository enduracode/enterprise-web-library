# Input validation

Use `Tewl.InputValidation.Validator` and its typed `Get…` methods for supported
input types. This guidance applies to forms, imports, bulk operations, and shared
Library code. Use the caller's validator when errors belong to its existing
validation operation; a temporary validator is useful when a result needs local
handling or its message needs translation or added context.

## Validation messages

Let the surrounding context identify the input when it already does so. For an
error shown beside a labeled control, match the built-in wording and use the
message to explain a condition that helps the user correct the input. For
example, “A value is required for this billing category.” explains why the
labeled field needs a value without repeating its name.

When errors are read on their own or together with errors for other inputs,
include the field or row context needed to identify the problem. Prefer the
built-in message when it already provides enough information.

## Inspect an individual result

Prefer `ValidationResult<T>.Error( out var value )` when branching on the outcome
of one validation. It returns null on success and a `ValidationError` on failure,
and assigns the returned value in either case. It does not remove the error from
the validator.

```csharp
if( validator.GetInt( new ValidationErrorHandler( "quantity" ), input ).Error( out var quantity ) is null ) {
	// Perform checks that require a successfully parsed quantity.
}
```

Capture a non-null error inline with `is {} error` when its details are needed.
For example, validate a list of URLs and prefix each standard error message with
the corresponding input:

```csharp
inputs.Select( input => {
		if( new Validator().GetUrl( null, input, false ).Error( out var url ) is {} error )
			validator.NoteErrorAndAddMessage( $"{input}: {error.GetMessage( "value" )}" );
		return url;
	} )
	.Materialize();
```

For input `not-a-url`, the message is `not-a-url: Please enter a valid value.`
The outer validator controls whether the operation may proceed. The returned
collection can contain unusable values after validation fails; do not persist
or process it unless the outer validation succeeds. Materializing the sequence
ensures its validations actually run before the caller checks for errors.

Do not iterate a temporary validator's `ErrorMessages` merely to handle the
single result of one `Get…` call. Use `error.GetMessage( valueName )` for its
standard message instead of recreating validation wording. A fresh temporary
validator is not required when the caller's validator already provides the
desired error collection and field context.

`NoteErrorAndAddMessage` records an error but does not preserve the source
error's `UnusableValueReturned` metadata. A caller receiving forwarded messages
must gate success on `ErrorsOccurred`, not only `UnusableValuesReturned`.

## Aggregate fields and rows

For a record with several fields, use a shared validator and meaningful
`ValidationErrorHandler` names. Reading `.Value` to populate a provisional
record is appropriate when all persistence and value-dependent processing are
gated on successful validation afterward. Use `.Error( out … )` to gate
dependent checks, so a parsing failure does not cause misleading secondary
errors or processing of a fallback value.

Inspect `ErrorsOccurred` after all relevant validations. Iterating `Errors` or
`ErrorMessages` is appropriate for reporting a multi-field operation. Do not
infer success from an empty error collection: `NoteError()` can flag failure
without adding a message.

For imports, normally start with a fresh validator per row, accumulate field
errors, and report them with file/row context. Keep field names in validation
handlers and add file/row context at the reporting boundary. Do not replace
useful row-level aggregation with a separate validator for every field.

## Examples

### Gate dependent validation on successful parsing

Only check whether a quantity fits the available stock if parsing succeeded:

```csharp
var validator = new Validator();
if( validator.GetInt( new ValidationErrorHandler( "quantity" ), quantityInput ).Error( out var quantity ) is null ) {
	if( quantity > availableQuantity )
		validator.NoteErrorAndAddMessage( "The quantity exceeds the available stock." );
}
```

This avoids reporting a stock error based on the fallback value returned after
a parsing failure. The caller must still check `ErrorsOccurred` before using
the quantity to perform the operation.

### Aggregate import-row errors

Given input rows with `Name`, `Email`, and `LineNumber` properties, validate all
fields with one validator per row. Here `fileName` identifies the input file:

```csharp
foreach( var row in rows ) {
	var validator = new Validator();
	var name = validator.GetString( new ValidationErrorHandler( "name" ), row.Name, allowEmpty: false ).Value;
	var email = validator.GetEmailAddress( new ValidationErrorHandler( "email address" ), row.Email, false ).Value;
	if( validator.ErrorsOccurred ) {
		foreach( var error in validator.Errors )
			Console.WriteLine( $"{fileName}, line {row.LineNumber}: {error.Message}" );
		continue;
	}

	// Pass name and email to the import operation only after validation succeeds.
}
```

Skipping the row depends on `ErrorsOccurred`, even when no messages were added.
Keep persistence inside the appropriate transaction scope; this example shows
validation and reporting only.

For a framework example, see EWL's
`Core/EnterpriseWebFramework/Form Controls/URL Control/UrlControl.cs`, which
uses `.Error( out var validatedValue )` to distinguish successful URL validation.

For EWL forms, follow the framework's validation lifecycle rather than adding a
parallel validation flow. For database constraints, modification exceptions,
and transaction consistency, use `ewl-data-access`.
