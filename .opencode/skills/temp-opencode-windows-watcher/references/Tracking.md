# Pending OpenCode fix: Windows native watcher crash

This document retains the diagnosis, reproduction evidence, upstream issues/PRs,
and mitigation limits for the server crash during skill updates. It is an unresolved
upstream defect, not a migration to-do list.

**Status as of November 23, 2026:** the Windows watcher crash still reproduces
locally on the installed **2.3.2**. The latest published release, **2.4.1**,
includes a fix for unnecessary config reloads but leaves skill-watch teardown
unchanged and still pins Parcel watcher to **2.5.1**. OpenCode’s
subscription-retention PR #58672 and Parcel’s native fix PR #277 remain open and
unmerged. Version 2.4.1 was inspected upstream, not tested locally.

The diagnosis remains a high-confidence match to the known Parcel watcher Windows
teardown defect, not a Bun-specific failure. We did not post any upstream issue
or comment during the investigation or status reviews.

## November 23 update: 2.3.2 still crashes locally; 2.4.1 reduces config reloads

- [OpenCode 2.4.0](https://opencode.ai/changelog/v2.4.0) shipped
  [#62158](https://github.com/anomalyco/opencode/pull/62158). Skill edits no
  longer reload the entire config unless a config input changes. Skill
  subscribers still receive the events and refresh independently.
- Compared with 2.3.2, [2.4.1](https://opencode.ai/changelog/v2.4.1) leaves both
  [compatibility](https://github.com/anomalyco/opencode/blob/v2.4.1/packages/core/src/config/plugin/compatibility.ts#L43)
  and [configured](https://github.com/anomalyco/opencode/blob/v2.4.1/packages/core/src/config/plugin/skill.ts#L151)
  skill loaders and the [shared watcher](https://github.com/anomalyco/opencode/blob/v2.4.1/packages/core/src/filesystem/watcher.ts)
  unchanged. [`bun.lock`](https://github.com/anomalyco/opencode/blob/v2.4.1/bun.lock)
  still pins Parcel watcher and its Windows binaries to **2.5.1**. The
  subscription-retention and native fix PRs remain open, as does the test-only
  Windows CI PR #64880.
- The installed CLI and the standalone test servers reported **2.3.2**. With
  the original synthetic fixture and native Windows watchers confirmed, both
  mutation modes crashed: **round 4** for folder replacement and **round 2**
  for in-place edits (counting from one). Both exited with **code 3** without
  a supervisor stop, and stderr identified a segmentation fault in the same
  native module as the original crash. The idle control survived **all 30
  rounds** and was stopped intentionally.

This confirms that the crash is still reproducible on the installed build,
but does not measure its frequency in normal use or establish a runtime result
for 2.4.1. No DU sync, upgrade, or shared-service restart was performed. Local
artifacts are in the `watcher-retest-v2.3.2-9f4c-*` directories under the OpenCode
temporary directory; look for `events.json` and `stderr.txt`.

## November 19 update: 2.3.2 still unfixed; same native crash reported in Windows CI

- [OpenCode 2.3.1](https://opencode.ai/changelog/v2.3.1) and
  [2.3.2](https://opencode.ai/changelog/v2.3.2) shipped November 18. Direct
  comparison of the release tags confirms that
  [`config/plugin/compatibility.ts`](https://github.com/anomalyco/opencode/blob/v2.3.2/packages/core/src/config/plugin/compatibility.ts#L43),
  [`config/plugin/skill.ts`](https://github.com/anomalyco/opencode/blob/v2.3.2/packages/core/src/config/plugin/skill.ts#L151),
  and the [shared watcher service](https://github.com/anomalyco/opencode/blob/v2.3.2/packages/core/src/filesystem/watcher.ts)
  are unchanged from 2.3.0 in both releases. Both skill loaders still call
  `FiberMap.clear(watches)`, and [`bun.lock`](https://github.com/anomalyco/opencode/blob/v2.3.2/bun.lock)
  still pins Parcel watcher and its Windows binaries to **2.5.1**.
- [OpenCode PR #64880](https://github.com/anomalyco/opencode/pull/64880), opened
  November 19 and still open, reports nine Windows CI runs on `dev` that exited
  with code 3 after a segfault on a native `watcher.node` thread. It proposes
  disabling native watchers in test fixtures that do not exercise watching.
  The PR explicitly leaves production skill and config watcher teardown
  unchanged. The CI reports strengthen the diagnosis; they are not a local
  reproduction or a release acceptance test.
- [OpenCode PR #58672](https://github.com/anomalyco/opencode/pull/58672) (retaining
  subscriptions across quick resubscribes) and
  [Parcel PR #277](https://github.com/parcel-bundler/watcher/pull/277) (fixing
  native teardown) remain **open, unmerged**. The tracking issues
  [OpenCode #47505](https://github.com/anomalyco/opencode/issues/47505) and
  [Parcel #262](https://github.com/parcel-bundler/watcher/issues/262) remain **open**.

**Conclusion:** 2.3.2 does not establish safe bulk skill updates during DU sync.
Use the isolated acceptance workflow below when a candidate fix ships. This
review used read-only upstream inspection; no local repro, sync, or changes to
the installation or shared service were performed.

## November 17 update: 2.3.0 still unfixed; PR intake continues to exceed completion

- [OpenCode 2.3.0](https://opencode.ai/changelog/v2.3.0), released November 13,
  is the latest V2 release checked. Direct source inspection confirms
  `FiberMap.clear(watches)` remains in both
  [`config/plugin/compatibility.ts`](https://github.com/anomalyco/opencode/blob/v2.3.0/packages/core/src/config/plugin/compatibility.ts)
  and [`config/plugin/skill.ts`](https://github.com/anomalyco/opencode/blob/v2.3.0/packages/core/src/config/plugin/skill.ts).
  [`bun.lock`](https://github.com/anomalyco/opencode/blob/v2.3.0/bun.lock) still
  pins Parcel watcher and its Windows binaries to **2.5.1**. The shared
  [`watcher service`](https://github.com/anomalyco/opencode/blob/v2.3.0/packages/core/src/filesystem/watcher.ts)
  still lacks #58672’s subscription-retention mitigation. No shipped fix for this
  crash was identified. Shell-command survival across server handoffs is a separate
  2.3.0 improvement, not a repair of native watcher teardown.
- [OpenCode PR #58672](https://github.com/anomalyco/opencode/pull/58672) and
  [Parcel PR #277](https://github.com/parcel-bundler/watcher/pull/277) remain
  **open, unmerged**. OpenCode #47505 and Parcel #262 remain **open**.
- A new [November 15 report on 2.3.0](https://github.com/anomalyco/opencode/pull/58672#issuecomment-6899621605)
  describes three incidents during periodic skill refreshes across about a dozen
  standalone TUIs: one killed 11 servers together, and two killed one each. The
  reporter says each server’s last log line was the skill-watcher refresh, with no
  Windows Error Reporting entry, and disabling watchers stopped the incidents.
  This supports continued exposure on 2.3.0 but does not independently establish
  the native termination mechanism; it is not our local verification.
- A [November 16 Parcel comment](https://github.com/parcel-bundler/watcher/issues/262#issuecomment-6913298190)
  expresses confidence that #277 matches the observed defect, but explicitly says
  the commenter has not had capacity to verify it. This is not new patch-test evidence.

The latest complete week, **November 10–16**, compared with the preceding weeks
recorded in the November 10 review:

| Week | Issues opened | Issues closed | PRs opened | PRs merged | PRs closed without merge |
|---|---:|---:|---:|---:|---:|
| October 20–26 | 998 | 1,700 | 1,178 | 671 | 104 |
| October 27–November 2 | 941 | 1,054 | 919 | 480 | 63 |
| November 3–9 | 699 | 521 | 975 | 548 | 70 |
| **November 10–16** | **722** | **748** | **613** | **307** | **42** |

- Issue closures exceeded openings by **26**, reversing the previous week’s
  178-item intake surplus. **379** closures, about **51%**, concerned issues opened
  before November 10. This is older-issue cleanup, not necessarily shipped fixes.
- PR openings still exceeded total closures: **613** versus **349**, an intake
  surplus of **264**, compared with **357** the previous week. Submissions fell
  about **37%**, while merges fell about **44%**; the narrower gap does not show
  increased completion throughput.
- Only **41 of 349 PR closures**, about **12%**, concerned PRs opened before
  November 10. Completion still predominantly concerned recent submissions.
- These are repository-wide counts, including V1, and opening/closure flow
  comparisons rather than exact historical backlog changes. Reopenings are not
  accounted for. The latest week is a November 17 search snapshot; prior weeks
  retain the November 10 snapshot. Sources:
  [issue openings](https://github.com/anomalyco/opencode/issues?q=is%3Aissue+created%3A2026-11-10..2026-11-16),
  [issue closures](https://github.com/anomalyco/opencode/issues?q=is%3Aissue+closed%3A2026-11-10..2026-11-16),
  [older issue closures](https://github.com/anomalyco/opencode/issues?q=is%3Aissue+closed%3A2026-11-10..2026-11-16+created%3A%3C2026-11-10),
  [PR openings](https://github.com/anomalyco/opencode/pulls?q=is%3Apr+created%3A2026-11-10..2026-11-16),
  [PR merges](https://github.com/anomalyco/opencode/pulls?q=is%3Apr+merged%3A2026-11-10..2026-11-16),
  [unmerged PR closures](https://github.com/anomalyco/opencode/pulls?q=is%3Apr+is%3Aunmerged+closed%3A2026-11-10..2026-11-16),
  and [older PR closures](https://github.com/anomalyco/opencode/pulls?q=is%3Apr+closed%3A2026-11-10..2026-11-16+created%3A%3C2026-11-10).

**Conclusion:** slightly improved issue burndown, but PR intake still exceeds
completion, with no sustained PR-backlog reduction or reliable watcher-fix ETA.
2.3.0 does not establish safe bulk skill updates during DU sync. The isolated
acceptance workflow below remains applicable when a candidate fix ships. This
review used read-only upstream inspection; no runtime queries, reproducers, sync,
installation changes, shared-service setting changes, or restarts were performed.

## November 10 update: 2.2.7 still unfixed; repository throughput is not an ETA

- [OpenCode 2.2.7](https://github.com/anomalyco/opencode/releases/tag/v2.2.7),
  released November 10, contains no identified fix for this crash. Direct source
  inspection confirms `FiberMap.clear(watches)` remains in both
  [`config/plugin/compatibility.ts`](https://github.com/anomalyco/opencode/blob/v2.2.7/packages/core/src/config/plugin/compatibility.ts)
  and [`config/plugin/skill.ts`](https://github.com/anomalyco/opencode/blob/v2.2.7/packages/core/src/config/plugin/skill.ts).
  [`bun.lock`](https://github.com/anomalyco/opencode/blob/v2.2.7/bun.lock) still
  pins Parcel watcher and its Windows binaries to **2.5.1**. The shared
  [`watcher service`](https://github.com/anomalyco/opencode/blob/v2.2.7/packages/core/src/filesystem/watcher.ts)
  still releases the native subscription when its last consumer leaves, without
  #58672's retention mitigation.
- [OpenCode PR #58672](https://github.com/anomalyco/opencode/pull/58672) and
  [Parcel PR #277](https://github.com/parcel-bundler/watcher/pull/277) remain
  **open, unmerged**. OpenCode #47505 and Parcel #262 remain **open**. OpenCode
  #55280 and #57048 remain **open, unmerged**, with their last recorded updates
  on October 14 and October 19, respectively; #53764 remains **closed, unmerged**.

A repository-wide activity review covered the four complete weeks **October 13
through November 9**, excluding November 10's partial day. These GitHub search
counts include V1 and all other repository work, not just V2 or Windows fixes:

| Week | Issues opened | Issues closed | PRs opened | PRs merged | PRs closed without merge |
|---|---:|---:|---:|---:|---:|
| October 13–19 | 1,156 | 1,149 | 1,012 | 338 | 116 |
| October 20–26 | 998 | 1,700 | 1,178 | 671 | 104 |
| October 27–November 2 | 941 | 1,054 | 919 | 480 | 63 |
| November 3–9 | 699 | 521 | 975 | 548 | 70 |
| **Total** | **3,794** | **4,424** | **4,084** | **2,037** | **353** |

- Issue intake fell about **40%** between the first and last weeks. Closures
  exceeded openings by **630** overall, concentrated in October 20–26; the last
  week instead had more openings than closures.
- **2,179** closed issues, about **49%** of issue closures, were opened before
  October 13. This establishes older-issue cleanup, but closure does not mean a
  shipped fix: duplicates and other dispositions also count.
- PR intake substantially exceeded completion: **4,084** openings versus
  **2,390** closures, including **2,037** merges. Only **88** of those closures
  concerned PRs opened before October 13. Completion therefore predominantly
  concerned recent submissions, not retirement of the older PR queue.
- These are opening/closure flow comparisons, **not exact historical backlog
  changes**; reopenings are not accounted for. Search counts are a November 10
  snapshot, not a longitudinal event export. Sources:
  [issue closures](https://github.com/anomalyco/opencode/issues?q=is%3Aissue+closed%3A2026-10-13..2026-11-09),
  [PR merges](https://github.com/anomalyco/opencode/pulls?q=is%3Apr+merged%3A2026-10-13..2026-11-09),
  and [older PR closures](https://github.com/anomalyco/opencode/pulls?q=is%3Apr+closed%3A2026-10-13..2026-11-09+created%3A%3C2026-10-13).

**Conclusion:** strong development throughput and episodic issue cleanup, but no
convincing sustained PR-backlog burndown or reliable ETA for the watcher fix.
2.2.7 does not establish safe bulk skill updates during DU sync. The isolated
acceptance workflow below remains applicable when a candidate fix ships. This
review used read-only upstream inspection; no runtime queries, reproducers, sync,
installation changes, shared-service setting changes, or restarts were performed.

## November 9 update: 2.2.6 still unfixed; native fix proposed upstream

- [OpenCode 2.2.6](https://github.com/anomalyco/opencode/releases/tag/v2.2.6),
  released November 6, is the latest V2 release checked. The installed CLI now
  reports **2.2.6**. Direct inspection of its sources confirms
  `FiberMap.clear(watches)` remains in both
  [`config/plugin/compatibility.ts`](https://github.com/anomalyco/opencode/blob/v2.2.6/packages/core/src/config/plugin/compatibility.ts)
  and [`config/plugin/skill.ts`](https://github.com/anomalyco/opencode/blob/v2.2.6/packages/core/src/config/plugin/skill.ts).
  [`bun.lock`](https://github.com/anomalyco/opencode/blob/v2.2.6/bun.lock) still
  pins Parcel watcher and its Windows binaries to **2.5.1**, and the shared
  [`watcher service`](https://github.com/anomalyco/opencode/blob/v2.2.6/packages/core/src/filesystem/watcher.ts)
  still lacks #58672's subscription-retention mitigation. No additional fix for
  this crash was identified in 2.2.6.
- New [Parcel PR #277](https://github.com/parcel-bundler/watcher/pull/277),
  announced November 2, directly targets #262's native lifetime defect. It keeps
  a subscription alive while a read is pending, queues teardown onto the backend
  thread so `CancelIo` runs on the issuing thread, and retains ownership for the
  initial polling APC. Its author reports that a regression test crashes the
  stock build in 9 of 10 runs, while the patch passes 5,000 standalone cycles
  under both Node and Bun. This is author-reported evidence, not local
  verification. The PR remains **open, unmerged**.
- [Independent November 4 Windows testing](https://github.com/anomalyco/opencode/issues/47505#issuecomment-6638126829)
  strengthens the evidence for [OpenCode PR #58672](https://github.com/anomalyco/opencode/pull/58672):
  baseline self-built `dev` binaries crashed at cycles 48 and 244 with exit code
  3, while the patched builds survived the corresponding 80- and 1,000-cycle
  runs with no native starts or stops during churn. The PR remains **open,
  unmerged**; it mitigates repeated teardown rather than repairing native teardown.
- A [November 7 report on 2.2.5](https://github.com/anomalyco/opencode/issues/47505#issuecomment-6703159957)
  describes skill-update service termination followed by 18 automatic service
  launches in about two and a half minutes. That reporter did not capture native
  crash stderr, so the matching trigger and watcher logs do not independently
  establish the termination mechanism. They report no further crashes after
  disabling file watching, at the cost of manual reloads.
- [Parcel #262](https://github.com/parcel-bundler/watcher/issues/262) also gained
  [independent November 5 reproduction evidence](https://github.com/parcel-bundler/watcher/issues/262#issuecomment-6662254364)
  on Parcel 2.6.0 under Node on Windows Server 2025. A dependency upgrade alone
  is therefore not an established solution. OpenCode #47505 and Parcel #262
  remain **open**; OpenCode PRs #55280 and #57048 remain **open, unmerged**.

**Conclusion:** meaningful upstream progress, but no shipped crash fix in
2.2.6. Actual bulk skill writes during DU sync remain unaccepted. Track both
Parcel #277 for the underlying repair and OpenCode #58672 for mitigation, then
use the isolated acceptance workflow below when a candidate ships. This review
used read-only upstream inspection and a local CLI version query; no reproducers,
sync, shared-service setting changes, or restarts were performed by the agent.
The OpenCode update was performed by the user, not the agent.

## October 29 update: 2.2.1 retains mitigation, crash fix still pending

- Direct inspection of the [v2.2.1 sources](https://github.com/anomalyco/opencode/tree/v2.2.1)
  confirms `FiberMap.clear(watches)` remains in both skill loaders, `bun.lock`
  still pins Parcel watcher and its Windows binaries to **2.5.1**, and the shared
  watcher service does not contain #58672's two-second retention mitigation.
  No additional fix for this crash was identified in 2.2.1.
- [#53393](https://github.com/anomalyco/opencode/issues/53393) was closed as
  **completed** October 28 for the narrower unrelated-config-write trigger.
  An [independent October 27 Windows A/B report](https://github.com/anomalyco/opencode/issues/53393#issuecomment-6455046449)
  describes stock 2.1.4 versus 2.2.0 with isolated profiles and three loaded
  locations: 20 unrelated config-directory appends produced 84 native watcher
  starts/stops on 2.1.4 and zero on 2.2.0. Real skill add/edit/delete controls
  still reloaded. This is upstream-reported evidence, not our local verification
  or a bulk-skill-update crash acceptance test.
- Four related references in #58672's timeline are triage activity, not shipped
  fixes: [#58673](https://github.com/anomalyco/opencode/issues/58673) (October 24,
  Linux idle CPU/config churn) and [#58918](https://github.com/anomalyco/opencode/issues/58918)
  (October 25, macOS FSEvents churn) were closed as duplicates of #53811;
  [#53416](https://github.com/anomalyco/opencode/issues/53416) (October 27 reference,
  Windows watcher loop/service respawns) was closed as a duplicate of #53393;
  [#52049](https://github.com/anomalyco/opencode/issues/52049) (October 28 reference,
  event-stream stalls/service replacement) was closed as a duplicate of #53416.
  These reports cover related symptoms and potentially different termination
  mechanisms; their duplicate closures do not establish a native crash fix.
- The #52049 discussion also cites merged #55597 (bounded skill discovery/watches)
  and #59086 (compatibility reload filtering) as mitigations in newer releases.
  These do not establish safe native teardown during actual skill updates.
  PR #53764 is now **closed, unmerged**; #55280, #57048, and #58672 remain
  **open, unmerged**. OpenCode #47505 and Parcel #262 remain **open**.
- Log interpretation matters: `watcher subscribe` counts consumer API calls,
  whereas `watcher started`/`watcher stopped` track shared watcher acquisition and
  finalization. Subtracting stops from subscribe calls is not a live-native-watch
  count and does not by itself prove a leak.

**Conclusion:** 2.2.1 carries a confirmed fix for one unnecessary-reload trigger,
but adds no identified crash protection beyond the October 27 mitigation.
Actual bulk skill writes during DU sync remain unaccepted. The isolated
watcher-disabled workaround and future candidate-fix validation below remain the
recommended paths if interruptions are disruptive. This review made only read-only
runtime queries; no reproducers, sync, installation changes, shared-service setting
changes, or restarts were performed.

## October 27 update: reduced exposure, no confirmed fix

- [OpenCode 2.2.0](https://github.com/anomalyco/opencode/releases/tag/v2.2.0),
  released October 27, includes
  [#59086](https://github.com/anomalyco/opencode/pull/59086), merged October 25.
  It backports [#56260](https://github.com/anomalyco/opencode/pull/56260), merged
  into `beta` October 19. Compatibility reloads now filter unrelated config
  changes and route matching changes through the existing 100 ms debounce.
  This is shipped mitigation even though the separately tracked #53764 is still
  open. It does not preserve subscriptions across actual skill reloads.
- Direct inspection of the `v2.2.0` tag confirms `FiberMap.clear(watches)` remains
  in both `config/plugin/compatibility.ts` and `config/plugin/skill.ts`, and
  `bun.lock` still pins `@parcel/watcher` and its Windows binaries to 2.5.1.
  The shared watcher service does not include the new retention mitigation below.
- New [PR #58672](https://github.com/anomalyco/opencode/pull/58672), **open and
  unmerged**, retains native subscriptions for two seconds after the last consumer
  leaves, allowing quick resubscriptions to reuse them. Its updated description
  reports compiled-CLI Windows testing: the baseline crashed at cycle 320 with
  exit code 3; the patched build survived 6,000 cycles with no native starts or
  stops during the measured churn. This is author-reported evidence, not a local
  verification. The earlier October 24 tracking-issue comment predates this
  stronger comparison. Genuine removal, expiry, and shutdown can still tear down
  subscriptions; the PR does not repair Parcel's native lifetime defect.
- OpenCode #47505 and Parcel #262 remain **open**. PRs #55280, #53764, and #57048
  remain **open and unmerged**. Parcel's current `master` still uses `CancelIo`
  and clears `watcher->state` in `unsubscribe()`; no matching native fix was found.

**Expected benefit of 2.2.0:** high confidence that unrelated configuration writes
will cause fewer compatibility-watch teardown cycles. It is plausible this lowers
overall crash frequency, but no defensible percentage or magnitude is available.
The local reproducer crashes on actual skill writes, which still cause teardown,
so confidence in a substantial reduction during DU sync is lower. Debouncing may
coalesce a burst, but changes spanning multiple debounce windows can still trigger
repeated teardown. Treat 2.2.0 as risk reduction, not an accepted crash fix.

**Recommended next step:** prioritize isolated validation of the watcher-disabled
workaround and its deliberate reload workflow if interruptions remain disruptive.
Separately, use the existing reproducers to evaluate 2.2.0 or a future candidate
mitigation. No new runtime tests, installation changes, shared-service setting
changes, or restarts were performed during this status review.

## Historical shared-server exits

Two interrupted commands on October 20 coincide with server log endings amid
EwlBill skill-directory watcher activity: **07:28:04 EDT** and **09:26:38 EDT**.
Subsequent starts were logged at 07:29:42 and 09:27:02; those runs used OpenCode
2.0.32. Neither boundary recorded an exception or shutdown reason. No matching
Application Error/Windows Error Reporting event was found. Task Scheduler
Operational history was disabled. The server task had no execution timeout,
automatic restart, or stop-on-battery policy.

October 22 has two more abrupt run endings during `dotnet ewl sync` in eMOLST:
**12:41:53 EDT** (skill watcher churn; next start 12:44:27) and **17:43:22 EDT**
(generated agent-rule watcher activity; next start 17:43:45). Replacement starts
used OpenCode 2.1.2. Neither boundary logged a shutdown reason; no matching crash
or system shutdown event was found. Task Scheduler history remained disabled.
The exact termination mechanism of these historical runs is not established;
the isolated crashes below strongly match but do not prove their cause.

## Isolated reproduction and native-module identification

On October 23, isolated OpenCode **2.1.4**, embedding **Bun 1.4.4** (`38afee6c8`),
repeatedly exited with code **3** and a native segmentation-fault report on Windows
10.0.26300 x64 during bulk skill updates. The final standalone reproducer uses
only 20 synthetic skill definitions under each of `.agents/skills` and
`.claude/skills`, no EWL code or plugins, no model calls, and a fresh
home/config/state/cache/database. Both deleting/recreating skill directories and
bulk in-place updates reproduced the crash after fixture-catalog readiness was
confirmed (22 entries: 20 fixtures plus 2 built-ins).

The final replacement run crashed in round 1 and the in-place run in round 3.
An idle control survived all 30 rounds and was stopped by its own supervisor.
Earlier config-only and plugin-only probes each survived 15 rounds; these limited
controls do not establish that those update paths are safe. Repeated exploratory
runs also crashed with both EWL and synthetic skill trees.

The extracted native module named in the crash trace,
`.bun-2893622559-3cba9b8dc4fa4e45.node`, contains Parcel build-path strings,
`watcher.pdb`, and `ReadDirectoryChangesW`. Its SHA-256 is
`a8199cf7b6c5102267a5889f80321a4cc92e631d7504c474d32a35b4d440f315`—identical to
the Parcel watcher binary independently reproduced under both Node and Bun in a
comment on Parcel #262. Our faulting instruction has not been symbolized, but
this materially strengthens the identification beyond Bun's generic crash text.

## Source trace

The [OpenCode v2.1.4 tag](https://github.com/anomalyco/opencode/tree/v2.1.4)
(`68bc26b7da1990ce10ffecfbc1e09eb13aa5d824`) pins `@parcel/watcher` and its Windows
native packages to **2.5.1**. The relevant lifecycle is:

1. [`config/plugin/compatibility.ts`](https://github.com/anomalyco/opencode/blob/v2.1.4/packages/core/src/config/plugin/compatibility.ts)
   calls `FiberMap.clear(watches)` on every refresh, then recreates the watches for
   `.agents/skills` and `.claude/skills`. Skill events are debounced for 100 ms;
   `config.changes()` also triggers reloads without a change check or debounce.
2. [`config/plugin/skill.ts`](https://github.com/anomalyco/opencode/blob/v2.1.4/packages/core/src/config/plugin/skill.ts)
   likewise clears and recreates watches when refreshing OpenCode-configured skill
   sources. Moving the skill files to those sources would not remove the issue.
3. [`filesystem/watcher.ts`](https://github.com/anomalyco/opencode/blob/v2.1.4/packages/core/src/filesystem/watcher.ts)
   shares subscriptions through an `RcMap`, but releases the native subscription
   when its last scoped consumer closes. Directory watches use Parcel's native
   `windows` backend; file/immediate-entry watches use `fs.watch`.
4. Parcel's [`WindowsBackend.cc`](https://github.com/parcel-bundler/watcher/blob/v2.5.1/src/windows/WindowsBackend.cc#L70-L155)
   embeds an `OVERLAPPED` in the subscription and gives Windows a raw pointer to
   it. `unsubscribe()` clears the owning state; teardown can therefore free the
   object on a worker thread while a completion APC remains pending on the backend
   thread. `CancelIo` only cancels I/O issued by its calling thread. Even successful
   cancellation still delivers a completion, so merely using `CancelIoEx` would
   not fix the lifetime bug: the object must survive until completion is drained.

OpenCode's then-current `dev` branch still cleared watches in both skill loaders;
Parcel's then-current `master` still used the same `CancelIo`/state-release pattern.

## Existing issues and PRs

- [OpenCode #47505](https://github.com/anomalyco/opencode/issues/47505) is **open**
  and is the existing Windows skill-update/server-crash tracking issue. Reports
  [#50594](https://github.com/anomalyco/opencode/issues/50594),
  [#55679](https://github.com/anomalyco/opencode/issues/55679), and
  [#56236](https://github.com/anomalyco/opencode/issues/56236) were closed as
  **duplicates, not fixed**. Any future contribution of our 2.1.4 evidence should
  go to the existing issue rather than opening another duplicate.
- [Parcel watcher #262](https://github.com/parcel-bundler/watcher/issues/262) is
  **open** and describes the Windows unsubscribe/completion use-after-free,
  including independent Node and Bun reproductions. No matching Parcel fix PR
  was found in the search.
- [OpenCode PR #55280](https://github.com/anomalyco/opencode/pull/55280) is **open,
  unmerged**. It preserves live compatibility watches and removes only stale ones,
  while fixing discovery of newly created skill roots. This is the closest
  mitigation for our trigger, but does not fix Parcel or the other skill loader.
- [OpenCode PR #53764](https://github.com/anomalyco/opencode/pull/53764) is **open,
  unmerged**. It skips compatibility reloads for unrelated config writes and adds
  coalescing/change checks. Actual skill updates still clear watches, so it reduces
  exposure without eliminating the defect.
- [OpenCode PR #57048](https://github.com/anomalyco/opencode/pull/57048) is **open,
  unmerged**. It addresses a separate Windows `fs.watch` CPU loop after directory
  removal and explicitly leaves recursive Parcel watches unchanged.

The entries above originated in the October 23 snapshot; their open/unmerged
statuses were rechecked October 27. See the November 23 update for latest findings,
the October 29 update for subsequent statuses
(including closed, unmerged #53764), and the October 27 update for newly discovered
merged mitigations and PR #58672. A Bun-only upgrade is not an established solution.

## Mitigation limits and future acceptance

Merely replacing DU's delete/copy with unconditional in-place copy is **not** a
fix. Avoiding unchanged writes may reduce exposure but does not resolve changed-file
crashes. Debouncing alone cannot remove the native lifetime race. An OpenCode-side
mitigation should preserve unchanged subscriptions in **both** skill loaders;
the underlying Parcel fix must make native teardown safe, including genuine watch
removal and location eviction. Automatic server restart would only mask/recover
from the failure and was not enabled.

Reports confirm that disabling file watchers avoids this crash. The v2.1.4
[`server-process.ts`](https://github.com/anomalyco/opencode/blob/v2.1.4/packages/cli/src/server-process.ts)
reads `OPENCODE_FILEWATCHER_DISABLE` and its fallback alias
`OPENCODE_DISABLE_FILEWATCHER`; `1` or `true` disables watching. This sacrifices
automatic file/config/skill reloads. It was **not applied or locally validated**
as an operational workaround. Any adoption needs isolated verification and a
deliberate reload workflow, not an unnoticed shared-server setting change.

For a future candidate fix, rerun the standalone replacement/in-place reproducers
and controls, then verify full sync with independent stderr/exit-status capture.
This is future upstream-fix acceptance, **not a current user to-do**. Sync is not
generally deferred, but the investigation did not run full sync against the shared
server. No installed binaries or shared configuration were changed; the original
shared-server PID remained running and all owned test servers were stopped.

During the subsequent authorized EwlBill distribution sync on October 23, the
shared server restarted again. The saved command log confirms sync returned
successfully and started the post-sync build before the interruption. Generated
copies were verified after reconnecting; only the interrupted build verification
was rerun, and it passed. This was distribution completion, not acceptance of a
watcher fix. Its command log is retained as `ewlbill-sync-20261023/output.txt`
in the OpenCode temporary directory.
The supervisor was lost during the restart, so its status file has no final exit
record; the original post-sync build result is unknown.

Evidence and the dependency-free Node reproducer are retained outside the repo
in `server-stop-investigation` under the OpenCode temporary directory. See
`Findings.md`, `watcher-crash.mjs`, and the `portable-*-01` directories for
timestamped supervisor events, stderr crash reports, and isolated OpenCode logs.
The final script needs Node 22+, takes a **new** output directory and a
`replace`, `inplace`, or `idle` mode, and does not use the managed service.
Further repros must remain outside the active working server. Review/redact paths
before sharing diagnostics; do not publish test databases or whole home directories.

The existing shared-server log is at `~/.local/share/opencode/log/opencode.log`.
Filter to the relevant window; do not expose secrets or unrelated payloads.

