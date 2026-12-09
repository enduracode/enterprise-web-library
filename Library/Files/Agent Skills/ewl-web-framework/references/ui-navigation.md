# UI and navigation

For page declarations or hierarchy changes, read [pages](pages.md); for added/moved/reviewed page members, read [member ordering](member-ordering.md). For access restrictions, load `ewl-authorization`. For form actions, read [forms](forms.md).

## UI text casing

Use sentence case for new UI copy: buttons, action links, field labels, headings, table captions and column headers, and messages. Capitalize the first word and retain the spelling and casing of proper names and acronyms. For example, use “Update work orders”, “Current priority”, and “Assigned to”.

Preserve established page titles and navigation names. A tab, breadcrumb, or link that repeats a destination’s title should match that title. A link that describes an action can use sentence case even when its destination has a title-cased name.

## UI shell and page content

Current EWL pages return `UiPageContent` to use the standard EWF UI. Older documentation may call this an `EwfUiPage`; there is no such class in the current source. Use `BasicPageContent` when building a page without the standard shell. See [pages](pages.md) for page declarations, routing, and parent hierarchy, and [forms](forms.md) for forms, postbacks, and validation.

```csharp
protected override PageContent getContent() =>
	new UiPageContent().Add( new Paragraph( "Welcome!".ToComponents() ) );
```

The shell supplies application branding, global navigation, user information, general-error display, entity navigation/tabs, page actions, content, and footers. `UiPageContent` supports:

- `pageActions`: page-level hyperlink/button setups.
- `omitContentBox`: use the content grid instead of the single box-style wrapper, useful when content already contains multiple boxed sections.
- `contentFootActions`: buttons beneath the content; the first postback action produces a submit button.
- `contentFootComponents`: custom content beneath the page; do not combine it with nonempty `contentFootActions`.
- `bodyClasses`: page-specific styling hooks.
- `dataUpdateModificationMethod`, `isAutoDataUpdater`, and `pageLoadPostBack`: interactive page behavior; consult [add/edit](add-edit.md), [partial updates](partial-updates.md), and the constructor contract as applicable.

## Application-level provider

Use the web project’s `Providers/EwfUi.cs`, deriving `EwfUi` from `AppEwfUiProvider`. The framework resolves the provider named `EwfUi`; do not copy the obsolete `EwfUiProvider` class name or `.Ui` namespace from old setup examples. Follow the system template and existing generated provider setup.

```csharp
using EnterpriseWebLibrary.EnterpriseWebFramework;

namespace MySystem.Website.Providers;

internal class EwfUi: AppEwfUiProvider {
	public override ActionComponentSetupsParameter? GetGlobalNavActions( string postBackIdBase ) =>
		new HyperlinkSetup( new Users(), "Users" );
}
```

`Users` is an illustrative system page whose authorization is defined on the resource. The provider offers these application-wide extension points:

| Method | Purpose |
|---|---|
| `GetGlobalNavActions(string postBackIdBase)` | Global navigation links and action buttons. |
| `GetGlobalNavFormControls()` | Quick-search/lookup navigation controls. |
| `GetLogoComponent()` | Custom logo components; null uses the application/system display name. |
| `GetStyleSheets()` | Additional stylesheets on standard EWF UI pages. |
| `GetGlobalFootComponents()` | Application-wide footer content. |
| `PoweredByEwlFooterDisabled()` | Suppress the framework’s “Powered by” footer. |

Keep provider getters free of side effects. Global navigation is built separately for desktop and mobile. For action postbacks, derive IDs from the supplied base, for example `PostBack.GetCompositeId( postBackIdBase, "refresh" )`, rather than hardcoding one ID for both instances. Entity action getters have the same pattern.

## Navigation and accessibility filtering

Resource-backed `HyperlinkSetup` automatically returns no component when its destination is inaccessible. The shell omits that component from global, entity, and page action lists. Return the setup directly; do not duplicate the resource’s role/permission checks in `GetGlobalNavActions` merely to hide its link.

This behavior is specific to setups/consumers that support omission. It does not make arbitrary direct `EwfHyperlink` construction safe for inaccessible resources. For direct links, check `UserCanAccess` or otherwise use an omission-capable API. Raw external URLs do not supply application resource authorization, and explicitly disabling a hyperlink’s authorization check bypasses normal filtering.

Buttons and search controls do not automatically acquire a destination’s access policy. Apply appropriate visibility and operation authorization. A hidden menu item is not protection: destination resources and modifications must enforce their own access rules. See `ewl-authorization`.

### Quick searches and lookup boxes

Override `GetGlobalNavFormControls()` with `NavFormControl` objects. Use `CreateText`, `CreateEmail`, or a numeric-text factory as appropriate, with `NavFormControlSetup` for width, placeholder, and optional autocomplete resource. Its validation function returns `NavFormControlValidationResult`: a trusted destination for success or a nonempty error message for failure. Resolve and authorize the requested destination before returning success; do not expose unauthorized lookup results through autocomplete. Inspect the actual destination type/conversion in the consuming system rather than substituting a raw URL.

The shell supplies distinct postback IDs for navigation form controls. These are the current counterparts of the old `GetGlobalNavLookupBoxSetups` API.

## Entity navigation and tabs

An entity setup implementing `UiEntitySetup` returns an `EntityUiSetup` from `GetUiSetup()`. Its `navActionGetter`, `navFormControls`, `actionGetter`, and `entitySummaryContent` configure the entity-level header and actions.

Tabs come from the entity setup’s listed resource groups, not global actions. Inaccessible resources are filtered out. `TabMode.Automatic` chooses horizontal tabs for one group with fewer than eight resources, otherwise vertical tabs; no listed resources means no tabs. Inspect `TabMode` for supported explicit modes. The shell also renders mobile navigation, so verify both layouts when changing entity actions, tabs, or global navigation.

## Branding and styling

Read [Branding and styling](styling.md) for custom logos, stylesheet registration, color states, fonts/external font resources, and widget themes. It includes the topic-coverage record for the three retired FogBugz procedures.

## Verification and source references

Verify the consuming EWL version; these contracts were checked against maintained source in November 2026. For UI changes, use `ewl-web-testing` to check desktop and mobile navigation, permitted/denied destinations, form-control errors, keyboard focus, and styling. Keep direct authorization tests separate from visibility tests.

Current source references:

- `Library/Files/System Template/Website/Providers/EwfUi.cs` and `Website/Providers/EwfUi.cs`: provider setup and demo actions/search controls.
- `Core/EnterpriseWebFramework/Ui/AppEwfUiProvider.cs` and `UiPageContent.cs`: provider contract, layout, action omission, desktop/mobile IDs, and tab filtering.
- `Core/EnterpriseWebFramework/Ui/Entity/`: `UiEntitySetup`, `EntityUiSetup`, `TabMode`.
- `Core/EnterpriseWebFramework/Action Components/Hyperlink/`: `HyperlinkSetup` and `HyperlinkBehavior` authorization filtering.
- `Core/EnterpriseWebFramework/Form Controls/Navigational Form Control/`: navigation-control factories, setup, and validation results.
- `Core/EnterpriseWebFramework/EwfOps.cs`: provider resolution and stylesheet order.
