# Sightless — instructions for Codex

Indie game project built on the Claude-Code-Game-Studios template (49 role agents,
74 skills), adapted for Codex. Solo developer; the owner plays tests by hand.
Reply to the owner in Vietnamese unless the prompt says otherwise.

## Technology Stack

- **Engine**: Unity 6000.5.10f1 (Unity 6.5), URP 2D Renderer
- **Language**: C#
- **Version Control**: Git with trunk-based development, Git LFS
- **Build System**: Unity Build Pipeline
- **Asset Pipeline**: Unity Asset Import Pipeline (Addressables not installed)
- Engine version reference (read on demand when an API may be newer than your
  training data): `docs/engine-reference/unity/VERSION.md`

## Notes for Codex (read first)

- The template was written for Claude Code. Its shared docs, rules, agent
  definitions and scripts live under `.claude/` and are used by both tools:
  `.claude/docs/`, `.claude/rules/`, `.claude/agents/*.md`, `.claude/scripts/`.
  Codex copies: skills in `.agents/skills/`, agent roles in `.codex/agents/*.toml`,
  hooks in `.codex/hooks.json`.
- Claude Code `@path` imports do not apply here. The three docs that used to be
  imported are copied in full below; read any other file a rule or skill names.
- Where a skill or agent says `AskUserQuestion`, ask in plain text with numbered
  options and wait. Ignore `allowed-tools` frontmatter. Where a skill spawns a
  subagent (`Task`/`Agent`), do the work yourself or use a Codex subagent.
- `$CLAUDE_PROJECT_DIR` means the repository root.
- Run Unity tests with the command in `project.yaml` (`commands.test`), never a
  runner line written from memory.
- Destructive git (`reset --hard`, `clean -f`, force push) and `rm -rf` are not
  allowed. Ask before deleting tracked files.

## Technical Preferences

`project.yaml` at the repo root is the primary config store — engine, specialists,
naming, platform, performance, modes. Skills resolve it via `resolve_config`
(see `.claude/docs/config-resolution.md`).

`.claude/docs/technical-preferences.md` is the **legacy fallback**, read on demand
when a key is absent from `project.yaml`.

## Collaboration Protocol

**User-driven collaboration, not autonomous execution.**
Every task follows: **Question -> Options -> Decision -> Draft -> Approval**

- Ask "May I write this to [filepath]?" before writing files, unless the prompt
  already gives the task and the files (exempt: `active.md` appends, agent memory,
  a subagent's new file at the path its orchestrating skill named; see
  `.claude/rules/agent-memory.md`)
- Show drafts or summaries before requesting approval
- Multi-file changes require explicit approval for the full changeset
- Commits need no user approval (owner decision 12/12/2026): commit each step on the task branch, following "Commit & PR convention" below. Do not push unless the prompt says so
- Stop and ask only for **design** questions; choose technical options yourself and note them in the report
- A skipped or dismissed question is not an answer: act on nothing, re-ask in
  plain text and wait

See `docs/COLLABORATIVE-DESIGN-PRINCIPLE.md` for full protocol and examples.

## Commit & PR convention (owner decision 12/12/2026, overrides anything else in this repo)

- **Commit message = ONE subject line, no body.** English, imperative, starting with the task ID:
  `DEV-26: Let regular enemies take Strike damage at any time`. Write it in English even when
  the prompt or the conversation is in Vietnamese. Work without a task ID uses `CHORE: ...`.
- **Commit only what the game needs**: code, scenes, prefabs, assets, data, tests.
  **Never commit**: plan files (`production/plans/`), PR text (`*-pr.md`), playtest checklists
  (`docs/testing/`), evidence screenshots (`production/qa/evidence/`). They stay local
  (gitignored); files already in git stay as they are.
- **PR**: title in English (`DEV-26: ...`), description in Vietnamese with the sections
  Tóm tắt / Thay đổi / Cách kiểm tra / Ghi chú. Give the PR text in the chat; do not save it
  as a file in the repo.
- If a hook or a permission prompt stops a commit, say so and wait; never work around it
  (for example through PowerShell).

## Evidence screenshots (owner decision 16/12/2026, overrides coding-standards.md)
- Do not take, retake or review evidence screenshots, and do not build copies of the repo to check builders. Verify with EditMode tests and a short text note in the report; the owner playtests by hand.
- After a scene is built once, fix it by editing the scene directly; do not keep the builder in sync unless the prompt asks.
- Reports fit on one screen; the manual checklist lists only lines the owner must try by hand (about 10).

## Context Management

Read `.claude/docs/context-management.md` on demand. Two conventions are load-bearing:

- **`production/session-state/active.md` is the session checkpoint.** The file is
  the memory, not the conversation. Read it first after any context reset.
- **Helpers in `.claude/scripts/` emit observations, never verdicts.**

## Project Structure

*(copied from `.claude/docs/directory-structure.md`)*

```text
/
├── AGENTS.md / CLAUDE.md                    # Master configuration
├── project.yaml                 # Machine-readable project config — engine, modes, stage (source of truth)
├── .claude/                     # Agent definitions, skills, hooks, rules, docs
├── <code root>/                 # Game source code — THE PATH IS ENGINE-SPECIFIC, see below
├── assets/                      # Game assets (art, audio, vfx, shaders, data)
├── design/                      # Game design documents (gdd, narrative, levels, balance)
├── docs/                        # Technical documentation (architecture, api, postmortems)
│   └── engine-reference/        # Curated engine API snapshots (version-pinned)
├── tests/                       # Game test suites (unit, integration, performance, playtest)
├── tools/                       # Build and pipeline tools (ci, build, asset-pipeline)
├── prototypes/                  # Throwaway prototypes (outside the code root)
├── production/                  # Production management (sprints, milestones, releases)
│   ├── session-state/           # Ephemeral session state (active.md — gitignored)
│   └── session-logs/            # Session audit trail (gitignored)
└── studio-tests/                # QA for the skills/agents themselves — /skill-test, /skill-improve
```

### The code root is engine-specific

**Two of the three supported engines will not build a project whose code sits in
`src/`.** This is not a style preference — it is a hard constraint of the engine's
own toolchain:

| `engine.name` | Code root | Why it cannot be `src/` |
|---|---|---|
| **Godot** | `src/` | No constraint — Godot loads from `res://` anywhere under the project root. |
| **Unity** | `Assets/` | Unity compiles **only** `Assets/` and `Packages/`. Code outside them is invisible to the compiler. |
| **Unreal** | `Source/<Module>/` | UnrealBuildTool discovers modules under `Source/`; content lives in `Content/`. A module elsewhere is not built. |

**Resolve the code root from `engine.name` before writing any source file.** A
path shown as `src/…` alone is a Godot example: read it as *"the code root"* and
substitute the row above. `src/` is the table's Godot row, not a universal path.

**Tests follow the same rule** — the same compilers decide what they see:

| `engine.name` | Test root | Anywhere else |
|---|---|---|
| **Godot** | `tests/unit/`, `tests/integration/` | — |
| **Unity** | `Assets/Tests/EditMode/`, `Assets/Tests/PlayMode/` | not compiled: "0 tests, Passed" |
| **Unreal** | `Source/<Module>/Private/Tests/` | not built: "No automation tests matched" |

Read `tests/unit/[system]/` (or `integration/`) anywhere as the test root plus `[System]/`.

## Coordination Rules

*(copied from `.claude/docs/coordination-rules.md`)*

1. **Vertical Delegation**: Leadership agents delegate to department leads, who
   delegate to specialists. Never skip a tier for complex decisions.
2. **Horizontal Consultation**: Agents at the same tier may consult each other
   but must not make binding decisions outside their domain.
3. **Conflict Resolution**: When two agents disagree, escalate to the shared
   parent. If no shared parent, escalate to `creative-director` for design
   conflicts or `technical-director` for technical conflicts.
4. **Change Propagation**: When a design change affects multiple domains, the
   `producer` agent coordinates the propagation.
5. **No Unilateral Cross-Domain Changes**: An agent must never modify files
   outside its designated directories without explicit delegation.
6. **Read Design Docs by Section**: A brief names the sections an agent needs
   by heading. Find a heading in a GDD, ADR or the art bible with the Grep
   tool (`^#`, content mode) and Read that range with offset and limit; read a doc
   whole only when the task needs all of it, and say why. `validate-read.sh`
   refuses a whole-file read of a doc over 40 KB.
7. **Nothing Goes Upstream**: Never file, open or comment on an issue or pull
   request in an engine, plugin or vendor repository, even when asked. Write a
   draft (`/bug-report` drafts only) and the user submits it.

### Model Tier Assignment

Read `.claude/docs/model-tiers.md` on demand. It carries the tier table, the
per-skill assignments and the authoring rule.

**Key point:** whether a skill's `model:` is used
depends on how the skill starts. Typed as `/skill-name`: yes, except a `haiku`
pin in auto mode. Started by Claude through the Skill tool: no. Never tell a
user a `haiku` skill saves money; an `opus` skill typed in a Sonnet session
costs more. The agent-side `model:` is a different mechanism, and is applied.

### Subagents vs Agent Teams

This project uses two distinct multi-agent patterns:

#### Subagents (current, always active)
Spawned via the `Agent` tool within a single Claude Code session. Used by all
`team-*` skills and orchestration skills. Subagents share the session's
permission context, run sequentially or in parallel within the session, and
return results to the parent.

**When to spawn in parallel**: If two subagents' inputs are independent (neither
needs the other's output to begin), spawn both `Agent` calls simultaneously
rather than waiting. Example: `/review-all-gdds` **Phase 2** (consistency) and
**Phase 3** (design theory) are independent — spawn both at the same time.
Phase 1 loads the GDDs and both depend on it, so it is the one phase here that
must NOT be parallelised.

#### Agent Teams (experimental — opt-in)
Multiple independent Claude Code *sessions* coordinated via a shared task list.
Opt-in only — read `.claude/docs/agent-teams.md` on demand before proposing one.

### Parallel Task Protocol

When an orchestration skill spawns multiple independent agents:

1. Issue all independent `Agent` calls before waiting for any result
2. Collect all results before proceeding to dependent phases
3. If any agent is BLOCKED, surface it immediately — do not silently skip
4. Always produce a partial report if some agents complete and others block

## Coding Standards

*(copied from `.claude/docs/coding-standards.md`; the evidence rules above override its screenshot rows)*

- All game code must include doc comments on public APIs
- Architecture decisions are recorded as ADRs in `docs/architecture/`. **How many is
  set by `modes.workflow`** — all ADRs at `full`, *critical* ADRs only at `standard`,
  and none required at `minimal`, where the decision log and `design/game-brief.md`
  carry the rationale instead. See `.claude/docs/workflow-modes.md`.
- Gameplay values must be data-driven (external config), never hardcoded
- All public methods must be unit-testable (dependency injection over singletons)
- Commits must reference the relevant task ID
- **Commit messages** (project convention, owner decision 12/12/2026 — overrides Conventional Commits):
  ONE subject line, no body. English, imperative mood, starting with the task ID — e.g.
  `DEV-05: Schedule Tell 1 with PlayScheduled`. Task IDs come from the sprint plan
  (`DEV-`, `ART-`, `AUD-`, `GD-`, `LD-`, `TEST-`, `PM-`, `FIX-`). Work with no task ID
  (tooling, studio setup) uses `CHORE: <imperative summary>`. Do not use `feat:`/`fix:` prefixes.
  Do not commit plans, PR text, playtest checklists or evidence screenshots (see AGENTS.md / CLAUDE.md).
- **Branches and PRs**: one branch per task, named `<area>/<number>-<desc>` (e.g.
  `dev/05-audio-scheduler`); one PR per task or task group, title in English = task ID + summary,
  description in Vietnamese with sections Tóm tắt / Thay đổi / Cách kiểm tra / Ghi chú; merge with
  "Create a merge commit", message `<PR title> (#n)`, then delete the branch.
- **Verification-driven development**: Write tests first when adding gameplay systems.
  For UI changes, verify with screenshots. Compare expected output to actual output
  before marking work complete. Every implementation should have a way to prove it works.
- **A parse check is not a run.** Every story that changes something
  player-observable is launched and observed before it closes, and the
  observation is a retained screenshot in `production/qa/evidence/`. Procedure
  per engine: `.claude/docs/run-and-observe.md`. Not waived at
  `qa.level: minimal` — tests are, the look is not.

## Design Document Standards

- All design docs use Markdown
- Each mechanic has a dedicated document in `design/gdd/`
- **How many of the 8 sections are required depends on `modes.workflow`** —
  all 8 at `full`, 5 (+ Formulas when the system defines numeric rules — rates,
  curves, thresholds, costs; the system's `Category` is a hint, not the test) at
  `standard`, and no
  GDD at all at `minimal`, where `design/game-brief.md` is the design record.
  See `.claude/docs/workflow-modes.md`. The 8 sections:
  1. **Overview** -- one-paragraph summary
  2. **Player Fantasy** -- intended feeling and experience
  3. **Detailed Rules** -- unambiguous mechanics
  4. **Formulas** -- all math defined with variables
  5. **Edge Cases** -- unusual situations handled
  6. **Dependencies** -- other systems listed
  7. **Tuning Knobs** -- configurable values identified
  8. **Acceptance Criteria** -- testable success conditions
- Balance values must link to their source formula or rationale

## Testing Standards

### Test Evidence by Story Type

All stories must have appropriate test evidence before they can be marked Done:

| Story Type | Required Evidence | Location | Default Gate Level |
|---|---|---|---|
| **Logic** (formulas, AI, state machines) | Automated unit test — must pass | `tests/unit/[system]/` | BLOCKING |
| **Integration** (multi-system) | Integration test OR documented playtest | `tests/integration/[system]/` | BLOCKING |
| **Visual/Feel** (animation, VFX, feel) | Retained screenshot + lead sign-off | `production/qa/evidence/` | BLOCKING |
| **UI** (menus, HUD, screens) | Retained screenshot of each screen touched | `production/qa/evidence/` | BLOCKING |
| **Config/Data** (balance tuning) | Smoke check pass | `production/qa/smoke-[date].md` | ADVISORY |

The **Default Gate Level** applies when `testing.strict` is not set in
`project.yaml`. A project may override it per test type: `testing.strict.logic`,
`.integration`, `.visual`, `.ui`, and `.config` each take `true` (BLOCKING) or
`false` (ADVISORY). `/story-done`, `/story-readiness`, `/dev-story`,
`/gate-check`, and `/smoke-check` resolve the effective level from that setting,
falling back to the defaults above when it is absent.

> **Why Visual and UI block.** "Retained" is load-bearing — the screenshot must
> still be on disk in `production/qa/evidence/` when the story is closed. One
> that was captured and discarded is an assertion, not evidence. These two rows
> block because for a game the way it looks *is* the product: an advisory visual
> gate gets deferred in favour of whatever does block, and the result is a
> well-tested game that looks wrong.

> **Exception — `/smoke-check`.** The ADVISORY default for **Config/Data** above
> applies to *per-story evidence* gates. `/smoke-check` is a build-health gate,
> not a per-story evidence gate, so its own unset default for
> `testing.strict.config` is **BLOCKING**. The two defaults differ on purpose.

### Automated Test Rules

- **Naming**: per engine — `.claude/rules/test-standards.md`
- **Determinism**: Tests must produce the same result every run — no random seeds, no time-dependent assertions
- **Isolation**: Each test sets up and tears down its own state; tests must not depend on execution order
- **No hardcoded data**: Test fixtures use constant files or factory functions, not inline magic numbers
  (exception: boundary value tests where the exact number IS the point)
- **Independence**: Unit tests do not call external APIs, databases, or file I/O — use dependency injection

### What NOT to Automate

- Visual fidelity (shader output, VFX appearance, animation curves)
- "Feel" qualities (input responsiveness, perceived weight, timing)
- Platform-specific rendering (test on target hardware, not headlessly)
- Full gameplay sessions (covered by playtesting, not automation)

### CI/CD Rules

- Automated test suite runs on every push to main and every PR
- No merge if tests fail — tests are a blocking gate in CI
- Never disable or skip failing tests to make CI pass — fix the underlying issue
- Engine-specific CI commands:
  - **Godot**: `godot --headless -s -d --remote-debug tcp://127.0.0.1:0 res://addons/gdUnit4/bin/GdUnitCmdTool.gd -a res://tests --ignoreHeadlessMode`
  - **Unity**: `game-ci/unity-test-runner@v4` (GitHub Actions)
  - **Unreal**: headless runner with `-nullrhi` flag

