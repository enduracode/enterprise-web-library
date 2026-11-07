# Branding and styling the EWF UI

Read [UI and navigation](ui-navigation.md) when changing provider configuration. Use `ewl-web-testing` for rendered desktop/mobile, keyboard-focus, and fallback-font verification.

## Custom logo

Override `AppEwfUiProvider.GetLogoComponent()` and return an `IReadOnlyCollection<FlowComponent>` containing the logo. Use current image and hyperlink components and generated static-resource classes; provide appropriate alternative text for an image logo. Return null to retain the application/system display name. The shell places branding in its global header and may use the display-name fallback before intermediate-installation authentication.

The historical `GetLogoControl()` returning `System.Web.UI.WebControls.WebControl` is obsolete. Do not introduce Web Forms controls into current component-based UI.

## Stylesheet registration and order

Put application CSS in the web project’s static files and run the appropriate DU sync after adding resources so their typed resource classes are generated. Return those resources from `AppEwfUiProvider.GetStyleSheets()` (`List<ResourceInfo>`). Use the generated names actually present in the system; the old `new YourStyleSheet.Info()` pattern is not current.

EWL loads built-in widget CSS and basic styles, then standard UI styles when the content uses the UI, then application standard-page styles, then EWF-UI-provider styles. Later application rules can override defaults subject to CSS specificity. `AppStandardPageLogicProvider.GetStyleSheets()` applies more broadly than the UI provider’s method; `GetCustomUiStyleSheets()` serves pages without the standard UI. Do not configure these through the historical `Global.asax` API.

Keep overrides in application-owned stylesheets, not framework/generated files. EWL CSS uses named `ewf...` elements that are translated to selectors; use current names from the framework CSS and component `CssElementCreator` implementations. Do not assume old `ewfActionControl...` names still exist or will work as literal selectors in an external, unprocessed stylesheet.

## Colors and interaction states

Prefer the current CSS custom properties before copying large selector lists:

```css
:root {
	--ewf-ui-primary-color: #243746;
	--ewf-ui-secondary-color: #176a9b;
	--ewf-ui-activation-color: #a43c00;
}
```

These are illustrative brand values, not a preverified accessible palette. Inspect `Core/EnterpriseWebFramework/StaticFiles/styles/ui/colors.css` for the current properties and where they apply, including text, backgrounds, borders, navigation, entity actions, side tabs, and footers. For more specific overrides, use its current action-component selectors. Cover normal/visited text and icons, hover/active states, button backgrounds, and keyboard focus; do not remove visible focus. Check contrast and print behavior as well as desktop/mobile rendering. The old procedure’s purple-action-control selector recipe is superseded by this variable-first approach and current selectors.

## Fonts and external font stylesheets

Changing only `body` does not replace all EWF UI fonts. Current `fonts.css` assigns body/table-action text separately from page paths, section headings, large action buttons, table captions, and table headings. Diagnostic output has a monospace family. Override the relevant current selectors while preserving intentional monospace formatting. Check form controls and navigation for inheritance too.

For a hosted font, include its CSS using an `ExternalResource` returned from `GetStyleSheets()`, for example an HTTPS Google Fonts CSS URL for the chosen family and weights. No custom `CssInfo` subclass or throwing `appRelativeFilePath` override is needed. Alternatively serve font files from the application and use `@font-face`. Supply fallback fonts and check layout when the external font is unavailable.

See `Core/EnterpriseWebFramework/EwfOps.cs` for built-in font CSS loading and `StaticFiles/styles/ui/fonts.css` for actual family selectors; inspect the consuming version rather than copying the old heading/action selector list.

## Widget themes

The old procedure described jQuery UI themes for date/time pickers and modal windows. Do not assume those widgets still use jQuery UI. The current bundled `StaticFiles/versioned/third-party/jquery-ui/ReadMe.txt` lists Autocomplete and Effects Core and specifies the Smoothness theme. Current EWF UI colors also wire Duet date-picker variables (`--duet-color-*`) to the EWF UI palette.

Identify the widget and version actually used, then override its supported theme variables or selectors in application CSS. If a custom jQuery UI theme is needed, match the bundled version and required components, retain its referenced image assets and relative paths, and register its CSS as an application stylesheet after the bundled theme. Do not replace framework-managed assets. The historical ThemeRoller URL and `Web Site/Ewf/ThirdParty/JQueryUi` path are not current setup instructions; consult the bundled README and actual widget files.

## Historical coverage record

The following FogBugz PDFs (2013–2014) supplied the topic checklist. This skill is self-contained and does not require keeping or accessing those PDFs.

| Retired procedure | Preserved coverage and current replacement |
|---|---|
| Enabling the Global Nav Bar | Standard UI prerequisite; global links/buttons via `GetGlobalNavActions`; quick searches via `GetGlobalNavFormControls` and `NavFormControl`; covered in [UI and navigation](ui-navigation.md). |
| Displaying a Custom Logo | Header branding via `GetLogoComponent`, component return type and display-name fallback; covered above. |
| Styling the EWF UI | Stylesheet generation/registration and load order, logo, action colors and interaction states, body/headings/table/action fonts, external fonts, and widget themes/assets; covered above. |

Obsolete APIs and paths are identified explicitly rather than retained as working examples. Current framework source is authoritative when changing these recipes.
