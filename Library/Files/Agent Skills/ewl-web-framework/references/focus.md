# Keyboard focus

Read [member ordering](member-ordering.md) when adding or reviewing page members. For dynamic rows, the [partial-update workflow](partial-updates.md) includes the full state/region/focus combination.

Wrap components in `FlowAutofocusRegion` to focus the first eligible control within a region:

```csharp
content.Add( new FlowAutofocusRegion( AutofocusCondition.InitialRequest(), formItemList.ToCollection() ) );
```

For focus after a particular postback, use a matching focus key and autofocus condition:

```csharp
PostBack.CreateIntermediate( region, id: "add", reloadBehaviorGetter: () => new PageReloadBehavior( focusKey: "add" ) );
// In ComponentListSetup:
lastItemAutofocusCondition: AutofocusCondition.PostBack( "add" )
```

The key distinguishes the intended postback from other updates. Scope the autofocus region to the new/activated content; do not redirect focus on unrelated actions. Use `ewl-web-testing` to check the focused element, keyboard traversal, visible focus, and validation-error behavior.
