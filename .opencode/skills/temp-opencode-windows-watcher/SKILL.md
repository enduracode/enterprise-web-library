---
name: Temporary OpenCode Windows Watcher Tracking
description: Track the OpenCode Windows watcher crash during bulk skill updates or DU sync. Use when asked for movement on the watcher crash, whether the latest OpenCode release fixes it, or to retest it on the installed build.
---

Read [Tracking.md](references/Tracking.md) relative to this skill’s base directory for the diagnosis, release checks, upstream links, and local reproduction evidence.

For a status check, start with the official OpenCode changelog. Compare the latest relevant release tag’s skill loaders, shared watcher, and Parcel dependency pin with the last checked release. Recheck the linked OpenCode and Parcel issues and PRs. Distinguish shipped mitigations, pending changes, and locally verified results. A quieter workflow or an unmerged fix does not establish that the crash is gone.

Keep status checks read-only by default. Reproduce only when asked and when the current mode allows it. Test the installed build first using the existing standalone fixture, not the shared service. Run folder replacement and in-place edits plus the idle control, verify that native Windows watches are active, and capture the version, stderr, and exit status. Do not upgrade OpenCode, change shared-service settings, restart it, or run DU sync just to test this bug.

Keep raw logs and machine-specific paths out of version control. Once a shipped fix passes the local acceptance tests in the tracking note, propose retiring this temporary skill.
