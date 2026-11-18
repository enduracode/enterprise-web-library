---
name: ewl-tewl
description: Use TEWL utilities in EWL systems and other .NET code. Routes to guidance for input validation, individual validation results, error aggregation, and contextual messages in forms, imports, bulk workers, and shared Library code.
---

# TEWL

TEWL is supplied to EWL systems by the transitive `Ewl.Tools` package. Its
assembly is `Tewl`; validation APIs use `Tewl.InputValidation`, and general
utility extensions commonly use `Tewl.Tools`.

Choose the task family below and read its reference before implementing or
reviewing that behavior. The same guidance applies across application types.

| Task family | Reading |
|---|---|
| Parsing and validating input, inspecting a validation result, aggregating field or row errors, or adding input context to messages | [Validation](references/validation.md) |

For other utility areas, consult the EWL/TEWL abstraction inventory in
`ewl-abstraction-review` and inspect the installed API or TEWL source rather
than inventing a helper or assuming an overload. Add focused references here
as guidance is developed.

## Related EWL guidance

- `ewl-web-framework`: form controls, validation lifecycle, and display of errors.
- `ewl-server-side-console-app`: worker entry points and bulk processing.
- `ewl-data-access`: transaction boundaries, modifications, and persistence-time validation.

TEWL source: https://github.com/enduracode/tewl (integration branch). Check the
consuming system's package version when relying on a newer API.
