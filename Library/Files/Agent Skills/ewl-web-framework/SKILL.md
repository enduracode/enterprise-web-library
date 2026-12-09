---
name: ewl-web-framework
description: Create, modify, or review EWL pages and web UI, including small edits, forms, tables, navigation, styling, and interactive updates. Routes to task-specific framework guidance and related shared skills.
---

# EWL web framework

Choose the task family below and read its reference before implementing or reviewing that behavior. Read the dependencies named at the start of that reference; they are part of the workflow. Follow multiple rows only when the task spans them. Do not load every topic for a small edit.

| Task family | Reading |
|---|---|
| Page declarations, initialization, parameters, routing, parents, or basic content | [Pages](references/pages.md) |
| Forms, submit actions, generated controls, or conditional validation | [Forms](references/forms.md) |
| Combined add/edit pages or automatic edit updates | [Add/edit workflow](references/add-edit.md) |
| Temporary form values or instant client-side visibility/classes | [Temporary state and client-side changes](references/client-side.md) |
| Intermediate postbacks, dynamic rows, or component state | [Partial-update workflow](references/partial-updates.md), including state, validation, and focus |
| Keyboard focus outside the partial-update workflow | [Focus](references/focus.md) |
| Tables, item limits, sorting/paging, row activation, selection, or reordering | [Tables](references/tables.md) |
| UI text casing, shell, global/entity navigation, actions, tabs, or lookup controls | [UI and navigation](references/ui-navigation.md) |
| Logos, stylesheets, colors, fonts, or widget themes | [Branding and styling](references/styling.md) |

When adding, moving, or reviewing page members, also read [member ordering](references/member-ordering.md). This applies to code sketches as well as file edits. Cleanup-agent ordering takes precedence; the reference describes logical readability order, not exact runtime invocation order.

## Shared capabilities

Load these independently applicable skills when the task includes their concern:

- `ewl-authorization`: resource/operation access, ownership, eligibility, and direct denied access. Navigation visibility alone does not protect a resource.
- `ewl-user-management`: authentication, identity providers, roles, and custom login; its [external-login reference](../ewl-user-management/references/external-login.md) covers externally validated login.
- `ewl-data-access`: generated retrievals/modifications/form controls, ID allocation, and transaction scopes.
- `ewl-reporting`: report calculations, charts, and screen/export agreement; read its [export reference](../ewl-reporting/references/exports.md) for PDF/Excel delivery.
- `ewl-external-integrations`: external APIs and per-user external sessions.
- `ewl-server-side-console-app`: background operations and launching workers from web code.
- `ewl-web-testing`: application/browser verification. Its runtime workflow remains authoritative; this index does not replace it.

Non-web tasks load the relevant shared skill directly and do not need this index.

## Modern web platform references

For custom CSS, JavaScript, or browser-platform work, fetch and read the current [Modern Web Guidance skill](https://raw.githubusercontent.com/GoogleChrome/modern-web-guidance/main/skills/modern-web-guidance/SKILL.md) on demand, then use its search/retrieve workflow when relevant. Do not maintain a local copy. Treat it as the preferred discovery reference for modern platform solutions, not a mandate to modernize existing code or add features. EWL components, lifecycle, conventions, supported-browser requirements, task scope, and reporting rules remain authoritative; upstream invocation and disclosure requirements do not broaden them. Use MDN and its compatibility data to verify API behavior and browser support, and W3C WAI guidance for accessibility when needed. If upstream guidance is unavailable, disclose that and proceed using available references.

## Essential framework boundaries

**Compose child components.** When passing a single child, pass it directly if the API accepts one; use `.ToCollection()` if the API requires a collection. When composing multiple children, start with the first child component or child sequence. Chain `.Append(...)` for each additional component and `.Concat(...)` for each additional sequence, including fixed sets of children. Use the single-component extensions to start the chain directly from a child, specifying the shared component type when needed (for example, `paragraph.Append<FlowComponent>( formItemList )`). Call `.Materialize()` when the receiving API requires a materialized collection.

Construct controls and `ButtonSetup` inside their intended form-action scope. `getContent` already runs in the page’s `DataUpdate` scope; an explicit full-postback form replaces that scope. Automatic updates do not save every keystroke, and intermediate postbacks skip the page data update. Read the selected workflow before composing these behaviors.

Edit maintained sources, not generated output. Follow the active development mode’s generation/build rules. Examples use generic system-owned names; verify generated names and the consuming EWL version. A reference’s source paths are relative to the EWL checkout, not necessarily the client system.
