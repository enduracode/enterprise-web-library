---
name: EWL Dependency Updates
description: Review and update NuGet dependencies in the Enterprise Web Library source repository. Use for outdated package inventories, patch and minor updates, DU-generated dependency pins, and major-version compatibility reviews.
---

Follow the repository’s development workflow and load `ewl-mercurial` for commit
conventions.

For implementation requests, explicitly include local Mercurial commits in the
proposed scope: verify each focused dependency batch, then commit it separately.
Approval to execute a plan that includes those commits authorizes them; do not
ask again. If the approved scope omitted commits, clarify before starting
implementation. Inventory-only and compatibility-review requests remain read-only.

## 1. Inventory the pins

- Search tracked files across the repository for maintained NuGet pins, including
  projects outside the main solution, shared MSBuild files, .NET tool manifests,
  templates, and generators. `dotnet package list --outdated` for the solution
  is a starting point, not the full inventory. Skip build artifacts and generated
  copies. Trace each generated pin to its maintained generator or template;
  edit that source, not the generated output.
- For example, `Microsoft.Playwright` is pinned in
  `Library/Files/Agent Skills/ewl-web-testing/templates/Driver/Driver.csproj`.
  Update the maintained template, not its generated copies, and follow
  `ewl-web-testing` for verification.
- In EWL, the unit-test SDK, NUnit analyzer, and NUnit adapter are emitted by
  `Development Utility/Operations/UpdateDependentLogic.cs` into
  `Tests/Directory.Build.props`; `Tests.csproj` does not own those pins.
- Check the actual feeds and package metadata. Prefer stable versions unless a
  pinned prerelease or a specific requirement calls for something different.
  Separate packages that are current, have same-major updates, require a major
  update, or cannot be compared because of feed access or licensing. Do not
  replace a licensed package with a public or trial variant, or bump past the
  licensed version, without approval.
- Review the working copy and any recent dependency commits. If the user already
  made an update, audit the committed old-to-new diff instead of redoing it.

## 2. Review, apply, verify, and commit patch and minor updates

Check upstream notes across the version range against actual EWL usage. Do not
assume a patch or minor release preserves behavior. Look for changed defaults,
platform support, and meaningful transitive or native changes.

Update direct and generated pins as part of the same batch when appropriate.
Follow [Verification and commits for any update](#verification-and-commits-for-any-update).

## 3. Review and update major versions

Review breaking changes before editing any major-version pin.

Use upstream release notes, migration guides, published package metadata, and
API or source diffs where needed. For each candidate:

1. Check assets for EWL’s target framework, supported runtimes/platforms, and
   required transitive or companion package changes. A package release’s major
   number does not by itself establish its minimum target framework.
2. Map each relevant breaking change to EWL call sites, generated logic,
   configuration, or downstream consumers. Check source and binary API changes,
   plus behavior that a build cannot verify: hosting, authentication, native
   loading, database operations, telemetry, and persisted formats as applicable.
3. Report the required migration, the focused verification, and exclusions or
   unresolved risks. Keep the review read-only when the user has only requested
   investigation. If an upgrade requires a scope decision, such as a new runtime
   target or a paid license, settle it before applying the change.

For approved updates, group packages that must move together and keep unrelated
upgrades in focused batches. Change only maintained pins and compatibility code
the review or verification shows is needed. Follow
[Verification and commits for any update](#verification-and-commits-for-any-update)
and run the additional checks identified in the major-version review.

## Verification and commits for any update

- When generated pins change, follow `du-troubleshooting` to run `sync` with a
  local DU that contains the changes. Inspect the generated references and
  confirm the expected versions restore.
- For test-tooling changes, run Debug test discovery and execution before and
  after the update. Compare discovered tests, results, and skips.
- For each batch, inspect resolved versions and restore warnings, build and test
  as appropriate, and exercise affected runtime paths on disposable or
  authorized local targets. Follow the repository’s rules for generation inputs
  and running applications.
- After verifying each authorized batch, review the diff and commit only the
  files belonging to that batch. Keep formatting-only commits separate, leave
  unrelated changes untouched, and do not push unless requested.

## Report the outcome

Report each batch’s commit ID and explain why any changes were left uncommitted.
Report deliberate deferrals and which checks passed, were blocked, or were not
run. Distinguish a compatible restore and build from a runtime check, and call
out actionable warnings separately.
