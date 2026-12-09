# Pages

## Page member ordering

When adding, moving, or reviewing page members, read [member ordering](member-ordering.md) and follow its logical lifecycle order. This applies across `ResourceBase` and `PageBase`, not as separate ancestor-first groups. Keep related private helpers near their callers. Ordering applied by the cleanup agent takes precedence.

## Creating a page

Every page is a `partial class` with a `// EwlPage` comment directive above the class declaration. The Development Utility generates the other partial.

```csharp
// EwlPage
namespace MySystem.Website;

partial class Home {
	protected override string getResourceName() => "";

	protected override IEnumerable<UrlPattern> getChildUrlPatterns() =>
		RequestDispatchingStatics.GetFrameworkUrlPatterns( WebApplicationNames.Website );

	protected override PageContent getContent() =>
		new UiPageContent().Add( new Paragraph( "Hello!".ToComponents() ) );
}
```

Use `// EwlResource` instead of `// EwlPage` for non-page resources such as file downloads, CSS, or robots.txt.

Run `sync` after adding or changing any page class.

## Page parameters

Declare parameters via comments above the class. The DU generates constructor parameters, URL encoding/decoding, and typed `UrlPatterns` methods.

```csharp
// EwlPage
// Parameter: int serviceOrderId
```

Optional parameters use `// OptionalParameter:` and can have defaults:

```csharp
// EwlPage
// Parameter: int organizationId
// OptionalParameter: int? roomId
// OptionalParameter: int calendarViewId
```

The generator supports `LocalDate?`, but not Noda Time’s `YearMonth?`. To represent a selected month in the URL, use an optional `LocalDate?` set to the first day of that month, and work with `YearMonth` in month-based comparisons and display.

Provide defaults via the generated `specifyParameterDefaults` partial method:

```csharp
static partial void specifyParameterDefaults( OptionalParameterSpecifier specifier, Parameters parameters ) {
	specifier.CalendarViewId = CalendarViewsRows.MonthView;
}
```

## Parent pages and URL routing

Every page (except the root) must specify a parent:

```csharp
protected override ResourceParent createParent() => new Home();
```

Parent pages declare child URL patterns in `getChildUrlPatterns`:

```csharp
protected override IEnumerable<UrlPattern> getChildUrlPatterns() =>
	RequestDispatchingStatics.GetFrameworkUrlPatterns( WebApplicationNames.Website )
		.Append( ServiceOrder.UrlPatterns.ServiceOrderIdPositiveInt( "create" ) );
```

This creates child URLs like `/123` for each existing ID and `/create` for creating new records.

## Entity setups

Entity setups group related pages under a shared parent with navigation tabs:

```csharp
// EwlPage
// Parameter: int organizationId

partial class EntitySetup {
	protected override ResourceParent createParent() => new Home();

	protected override IEnumerable<ResourceGroup> createListedResources() =>
		new ResourceGroup( new Details( this ), new Rooms( this ), new Users( this ) ).ToCollection();
}
```

Child pages take the entity setup as a constructor parameter and use it as their parent.

## Page content

### Initialization

Use `init` for request-local prerequisites such as retrieving the row identified by a page parameter and storing it in a field. Load `ewl-data-access` for retrieval APIs and follow the system’s missing-row handling; a supplied but nonexistent ID is not add mode. Keep persistent writes out of initialization and content construction. Use the framework’s modification callbacks for writes. A page can be recreated during postbacks, so initialize prerequisites on each instance rather than relying on earlier content construction or page-view modifications. See [member ordering](member-ordering.md) for the lifecycle caveats and [add/edit](add-edit.md) for nullable-ID branching.

### Content construction

For the standard UI shell, application-level `AppEwfUiProvider` configuration, navigation, branding, and styling, see [UI and navigation](ui-navigation.md).

`UiPageContent` provides the standard EWL UI chrome (sidebar, content area). Use `BasicPageContent` for pages without the EWL UI shell. The `Add` method is chainable:

```csharp
protected override PageContent getContent() =>
	new UiPageContent()
		.Add( formItemList )
		.Add( table );
```

## Securing pages

Override `userCanAccess` to restrict access:

```csharp
protected override bool userCanAccess => SystemUser.Current is not null;
```

Authorization is hierarchical: child pages inherit the parent's restrictions and can only add additional ones. A child's `userCanAccess` never loosens the parent's. To access a child, the user must pass `parentConditions && childConditions`. Load `ewl-authorization` for access-control work.

Resource-backed `HyperlinkSetup` automatically omits inaccessible destinations when used by action-list consumers such as global navigation. Do not duplicate destination authorization checks solely to hide these setups. Direct `EwfHyperlink` construction is different: check `UserCanAccess` or use an omission-capable API before constructing a link to a potentially inaccessible resource. See [UI and navigation](ui-navigation.md#navigation-and-accessibility-filtering) for filtering scope and exceptions. Destination access control is still required.

## Request dispatching

Each web application must have a `RequestDispatching` provider:

```csharp
partial class RequestDispatching {
	protected override IEnumerable<BaseUrlPattern> GetBaseUrlPatterns() =>
		Home.UrlPatterns.BaseUrlPattern().ToCollection();

	public override UrlHandler GetFrameworkUrlParent() => new Home();
}
```
