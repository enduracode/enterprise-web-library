# Page member ordering

Use this order for hand-written overrides in EWL page classes. Include only
members the page needs; do not add overrides merely to fill the list. This is
a logical lifecycle/readability convention, not a guarantee of exact invocation
order on every request. It spans `ResourceBase` and `PageBase` rather than
grouping members mechanically by ancestor.

| Order | Member |
|---:|---|
| 1 | `init` |
| 2 | `createParent` |
| 3 | `getResourceName` |
| 4 | `IsIntermediateInstallationPublicResource` |
| 5 | `userCanAccess` |
| 6 | `GetLogInPage` |
| 7 | `createAlternativeMode` |
| 8 | `getUrlParent` |
| 9 | `ConnectionSecurity` |
| 10 | `getChildUrlPatterns` |
| 11 | `IsSlow` |
| 12 | `getPageViewDataModificationMethod` |
| 13 | `dataUpdateIsSlow` |
| 14 | `getContent` |
| 15 | `javaScriptPageInitFunctionCall` |
| 16 | `AllowsSearchEngineIndexing` |

Keep related private helpers near their callers, following the call tree;
they may occur between the overrides above. Keep instance-only helpers
non-static even when they do not access instance state, as required by the
general rules. Leave generated members in generated output. Other members,
such as fields, constructors, and parameter-default partial methods, follow
the surrounding conventions and cleanup profile rather than this override list.

**Cleanup-agent ordering wins.** If cleanup imposes a different member order,
accept it; do not restore this order afterward or create a formatting loop.

## Why this order

Initialization and resource configuration establish the page’s identity,
hierarchy, access rules, and routing. The page-specific hooks then follow the
normal page-view flow into content and response construction. Properties such
as the resource name are lazy, and URL resolution can precede authorization,
so the list must not be treated as a strict temporal contract.

For a normal GET, `PageBase.getOrHead` calls
`executePageViewDataModifications().buildPageAndGetResponse(...)`:

1. `getPageViewDataModificationMethod` supplies the action to execute before
   rendering. After modifications, EWL recreates the page and rechecks its URL,
   authorization, and alternative mode.
2. `buildPage` reads `dataUpdateIsSlow` when constructing the page’s
   `DataUpdateAction`. This configures a later data-update operation; it does
   not execute that operation.
3. EWL calls `getContent` within the form-action context using that action.
4. JavaScript initialization statements are assembled for the page, including
   `javaScriptPageInitFunctionCall`.
5. Response-header creation consults `AllowsSearchEngineIndexing` in Live
   installations. Although declared by `ResourceBase`, this override belongs
   after the page-content hooks, not in an ancestor-first group at the top.

Postbacks can rebuild content before executing page-view modifications.
Do not rely on page-view modifications to establish prerequisites for every
`getContent` call; follow the framework’s documented postback behavior.

Some older pages append legacy `getUrlParent` overrides at the bottom. Those
existing exceptions are not the preferred placement for newly added or
deliberately reorganized members.
