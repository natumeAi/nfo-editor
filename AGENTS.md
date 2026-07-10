# Live NFO Editor Repository Instructions

## Startup

- Read `PROJECT_SPEC.md` and `CURRENT_WORK.md` completely as UTF-8 before task work.
- Then read only the complete owner modules required by the active phase or affected task; do not load unrelated specification modules by default.
- Summarize the active constraints and order of work, then inspect the workspace, branch, status, remotes, recent commits, and existing changes.
- Treat actual Git/tool output as repository fact. Handoff snapshots are expectations to verify.

## Scope And Git

- `PROJECT_SPEC.md` is the single specification entry; routed files collectively form the authoritative specification.
- `CURRENT_WORK.md` alone owns the active phase, open decisions, current checklist, validation count, and immediate non-goals.
- Implement only the active phase or a narrower explicitly requested scope. Do not anticipate later phases.
- Preserve all existing changes. Never modify, commit, or push `main` unless the user explicitly changes that policy.
- Commit or push only when explicitly requested; a commit request does not imply push.
- Never commit build output, logs, settings, real NFO/media, credentials, private paths, or user images.

## Engineering And Completion

- Keep Core independent of WPF, Infrastructure, the registry, and the real filesystem; keep integration in Infrastructure behind testable contracts.
- Keep business rules out of code-behind and do not expose `XDocument` to Views or ViewModels.
- Use structured XML/JSON/path APIs. Public async methods end in `Async` and accept an applicable `CancellationToken`.
- Never open, read, validate, hash, log, modify, move, rename, or delete `.mkv` / `.strm` media content.
- Derived targets stay under the selected root; errors must not expose credentials, media bodies, or unnecessary NAS paths.
- Preserve existing tests, use only artificial or sanitized fixtures, and run `CURRENT_WORK.md` validation commands in order.
- Update the owner specification and `CURRENT_WORK.md` with behavior or phase changes; keep future phases and real-environment checks accurately incomplete.
- Do not make unrelated formatting, refactoring, or metadata changes.
