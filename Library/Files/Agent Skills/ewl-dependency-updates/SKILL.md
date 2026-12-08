---
name: EWL Client Dependency Updates
description: Inventory and update dependencies in an EWL client system, including EWL upgrades, release-note migrations, and reviews of NuGet packages and other versioned tools or assets.
---

For a general dependency update, handle EWL first. A request to update only a
particular dependency stays targeted. Inventory and compatibility reviews are
read-only: report the available updates without changing the manifest or running
sync. Follow the client’s development mode, verification rules, and commit
instructions. Include the separate local commits in the implementation plan.

## 1. Update the client’s EWL version

1. Find the local .NET tool manifest that provides `ewl`. Check that package ID
   and the configured feeds for the newest applicable **stable** release. Use a
   prerelease only when explicitly instructed, even if the installed version is
   already a prerelease. If the installed version is newer than the latest
   stable, leave it in place and report that; do not downgrade or switch feeds
   or package IDs to obtain a different version.
2. Before upgrading, review the EWL release notes (“accomplishments”) for the
   whole installed-to-target version range. If they are unavailable, ask the
   user to paste them. Identify which changes apply to this client, including
   any migrations required before or after sync.
3. From the solution directory, use `dotnet tool update <package-id> --version
   <target-version>` to update the manifest, then `dotnet ewl sync` to consume
   the new DU. Follow the migration order in the release notes. Sync updates
   generated EWL and provider references, rules, and skills. Honor updated
   guidance delivered by OpenCode; if sync changed a skill you are using and
   its new text was not delivered, reload that skill before continuing.
4. Inspect the generated changes, restore and build, and verify the affected
   client behavior. Resolve a failed migration or sync before proceeding with
   other updates. Commit the verified EWL upgrade and its required client
   migrations separately with the exact message `Updated EWL.` Put the old
   and new versions in the report, not the commit message.

If no EWL upgrade is needed, proceed using the current checkout.

## 2. Inventory the remaining dependencies

Start from the post-sync checkout. Inspect the working copy and recent update
commits to distinguish existing work from updates still needed. Use `dotnet
package list --outdated` as a starting point. Look for **maintained inputs**
throughout the repository, including projects outside the solution:

- NuGet references in project and shared MSBuild files, `Directory.Packages.props`,
  legacy `packages.config`, and local .NET tool manifests.
- Tools and binaries acquired by `Library/Configuration/CustomSyncLogic.cs`,
  setup scripts, or build targets. Check for a system-specific integration skill.
- Other package manifests, vendored web assets, and versioned CDN references.
- SDK pins such as `global.json`, container base images, and client-maintained
  pipeline or deployment tools. Flag runtime or hosting changes separately.

Trace lockfile entries, transitive dependencies, and generated references back
to their owner. For example, newer test packages in DU-generated MSBuild files
are an EWL concern; do not override them locally to clear an outdated-package
report. For each client-owned pin, check its actual feed or upstream release
source. Distinguish updates on the current major version, major upgrades,
deliberate pins, and versions you could not check. Preserve licensing constraints.

## 3. Review and apply client-owned updates

For patch and minor versions, check release notes across the version range
against actual usage, including changes to defaults, native or transitive
dependencies, and integration behavior.

Before a major upgrade, check the migration guide, package assets for the
client’s framework and runtime, and companion version requirements. Map
breaking changes to the client’s call sites, configuration, and persisted data.
Identify the migration and focused runtime checks; settle scope changes such
as a new runtime target or paid license before editing.

Group dependencies that must move together. Change the maintained pins and
only the compatibility code those updates require. Regenerate lockfiles or
other output with the tool that owns them.

## 4. Verify, commit, and report

For each focused batch, confirm resolved versions, inspect restore warnings,
build and test the affected projects, and exercise the changed behavior on a
disposable or authorized local target. For test-tooling updates, compare
discovery, results, and skips before and after. Review the diff and commit only
the batch’s files; preserve unrelated work and keep formatting commits separate.
Do not push unless requested.

Report the EWL version before and after, applicable release-note migrations,
and what sync changed. Identify the other batches and their commit IDs, explain
any uncommitted changes or deferrals, and report actionable warnings and
checks passed, blocked, or skipped. Distinguish a successful restore and build
from verified runtime behavior.
