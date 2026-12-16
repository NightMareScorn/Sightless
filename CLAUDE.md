# Claude Code Game Studios -- Game Studio Agent Architecture

Indie game development managed through 49 coordinated Claude Code subagents.
Each agent owns a specific domain, enforcing separation of concerns and quality.

## Technology Stack

- **Engine**: Unity 6000.5.10f1 (Unity 6.5), URP 2D Renderer
- **Language**: C#
- **Version Control**: Git with trunk-based development
- **Build System**: Unity Build Pipeline
- **Asset Pipeline**: Unity Asset Import Pipeline (Addressables not installed)

> **Note**: Engine-specialist agents exist for Godot, Unity, and Unreal with
> dedicated sub-specialists. Use the set matching your engine.

## Project Structure

@.claude/docs/directory-structure.md

## Engine Version Reference

<!-- ENGINE-REFERENCE-IMPORT: the line below is engine-specific. /setup-engine
     rewrites it to @docs/engine-reference/<engine>/VERSION.md for the chosen
     engine, so a Unity or Unreal project stops loading the Godot reference every
     session. It defaults to Godot (the template's example engine); skills that
     need the pinned version read docs/engine-reference/<engine>/VERSION.md on
     demand regardless of this import. -->
@docs/engine-reference/unity/VERSION.md


## Technical Preferences

`project.yaml` at the repo root is the primary config store — engine, specialists,
naming, platform, performance, modes. Skills resolve it via `resolve_config`
(see `.claude/docs/config-resolution.md`).

`.claude/docs/technical-preferences.md` is the **legacy fallback**, read on demand
when a key is absent from `project.yaml`. It is not imported here: before
`/setup-engine` runs it is almost entirely `[TO BE CONFIGURED]` placeholders, and
after it runs `project.yaml` holds the real values.

## Coordination Rules

@.claude/docs/coordination-rules.md

## Collaboration Protocol

**User-driven collaboration, not autonomous execution.**
Every task follows: **Question -> Options -> Decision -> Draft -> Approval**

- Agents MUST ask "May I write this to [filepath]?" before using Write/Edit tools
  (exempt: `active.md` appends, agent memory, a subagent's new file at the path
  its orchestrating skill named; see `.claude/rules/agent-memory.md`)
- Agents MUST show drafts or summaries before requesting approval
- Multi-file changes require explicit approval for the full changeset
- Commits need no user approval (owner decision 12/12/2026): commit each step on the task branch, following "Commit & PR convention" below. Do not push unless the prompt says so
- A skipped or dismissed question is not an answer: act on nothing, re-ask in
  plain text and wait
- Started outside this file's folder? Warn first: hooks, deny rules and the
  ask-first mode load only when Claude Code starts here

See `docs/COLLABORATIVE-DESIGN-PRINCIPLE.md` for full protocol and examples.

> **First session?** If the project has no engine configured and no game concept,
> run `/start` to begin the guided onboarding flow.

## Commit & PR convention (owner decision 12/12/2026, overrides anything else in this repo)

- **Commit message = ONE subject line, no body.** English, imperative, starting with the task ID:
  `DEV-26: Let regular enemies take Strike damage at any time`. Write it in English even when
  the prompt or the conversation is in Vietnamese.
- **Commit only what the game needs**: code, scenes, prefabs, assets, data, tests.
  **Never commit**: plan files (`production/plans/`), PR text (`*-pr.md`), playtest checklists
  (`docs/testing/`), evidence screenshots (`production/qa/evidence/`). They stay local
  (gitignored); files already in git stay as they are.
- Evidence screenshots are still taken and kept in `production/qa/evidence/` (see Coding
  Standards), just not committed.
- **PR**: title in English (`DEV-26: ...`), description in Vietnamese with the sections
  Tóm tắt / Thay đổi / Cách kiểm tra / Ghi chú. Give the PR text in the chat; do not save it
  as a file in the repo.
- If a hook or a permission prompt stops a commit, say so and wait; never work around it
  (for example through PowerShell).

## Evidence screenshots (owner decision 16/12/2026, overrides coding-standards.md)
- Do not take, retake or review evidence screenshots, and do not build copies of the repo to check builders. Verify with EditMode tests and a short text note in the report; the owner playtests by hand.
- After a scene is built once, fix it by editing the scene directly; do not keep the builder in sync unless the prompt asks.

## Coding Standards

@.claude/docs/coding-standards.md

## Context Management

Read `.claude/docs/context-management.md` on demand — it is a reference, not
session context. Two of its conventions are load-bearing and cited by name
elsewhere in the repo, so they are restated here rather than lost:

- **`production/session-state/active.md` is the session checkpoint.** The file is
  the memory, not the conversation. Read it first after any compaction, crash, or
  `/clear`.
- **Helpers in `.claude/scripts/` emit observations, never verdicts.** A script
  that scores or judges will eventually contradict a mode or override it cannot
  see. (Cited by `artifact-check.sh` and `adr-dep-graph.sh`.)
