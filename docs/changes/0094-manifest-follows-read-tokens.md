---
title: "The strip manifest follows the read path's tokens"
kind: addition
status: fork-only
depends_on: [0086, 0093]
---

# 0094 The strip manifest follows the read path's tokens

## What and why

`lake(0093)` passes the writer's token to `ValidateFileAsync` and `GoBeforeFooterAsync` in the append branch of
`ParquetWriter.PrepareFileAsync`. That method holds a stripped branch, the `else` of `_footer == null`
(`lake(0086)`), and the manifest's hash covers the whole method, so the Lake build refused it. The stripped branch is
unchanged and still unreachable: `_footer` is null on the method's only non-append call. Its hash in
`eng/lake/strip-members.json` is refreshed (`f978cff0f2fa07fa` to `d129bba9f1779cbb`).

This is its own change rather than part of `lake(0093)` because a code change's branch is built on upstream, which
has no manifest. When the stack is regrouped with bug fixes below the late strips, it folds into the change
that strips `PrepareFileAsync`'s branch.

## Evaluation

- **The renamed build** (strip, rename, build net8.0 and net10.0 with the analyzer gate): 0 errors, with 272 members
  and 9 branches left out; without the refreshed hash, `StripMembers.cs` refuses the member.
- **The plain build** is unchanged.

## Upstream

Not applicable.

## Compatibility

None: the same branch leaves the package.
