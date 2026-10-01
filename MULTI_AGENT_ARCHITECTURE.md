# Multi-agent orchestration — architecture note

**Status:** design. Nothing here is implemented; the README's line that "the proposed
multi-agent orchestration has not been implemented" remains true. This note exists so the shape
is decided before code is written against the wrong one.

**Scope:** running CAD, Simulink/Simscape, FEA and UE work from Claude Code on the desktop, with
more than one agent involved.

---

## 1. The three decisions

Everything below elaborates these. If only the summary survives, keep these.

1. **Agents sit above the pipeline, never inside it.** Deterministic steps stay code.
2. **An agent may propose and interpret. Only a stage service may declare success.**
3. **Single-instance tools are held under a lease, enforced by tool permissions rather than by
   instruction.**

---

## 2. What already exists

This is not a greenfield design. The orchestration is largely built, and it is not agents:

| Piece | Where |
|---|---|
| Stages as editable data, not an enum | `DWM.Shared/Tooling/ProjectPipeline.cs` — `ProjectPipeline`, `PipelineStageDefinition` |
| Per-stage verdict | `DWM.Shared/Tooling/ToolRun.cs` — `ProducedUsableOutput`, `Warnings`, `FailureMessage`, `ResolvedVia` |
| CAD stage, proven end to end | `DWM.Shared/Tooling/Cad/FusionStageService.cs` and the runner beneath it |
| Parameters and documents | `FusionParameterService.cs`, `FusionDocumentService.cs` |
| FEA pair | `Fea/MystranRunner.cs`, `Fea/FemapPostProcessor.cs` |
| Driveable entry points | `PDQStudio/PDQStudio.WorldPackageCli/FusionCheck.cs` — `ping`, `massprops`, `revolve`, and the rest |

The Fusion chain is proven: CLI → session → runner → add-in → generated Python → Fusion → mass
properties back, checked against closed form. **What is missing is judgment at the joints, not
transport.** An agent layer that re-implements the transport would be a step backwards.

---

## 3. MCP is a tool protocol, not an agent bus

MCP connects one model to tools and resources. It carries no agent-to-agent messaging. So "agents
communicating over MCP" is a category error: MCP is how an agent reaches Fusion, not how two
agents reach each other.

Agent-to-agent structure comes from elsewhere — subagents, and separate sessions. Which leads to:

## 4. The topology is a blackboard, not a mesh

Subagents report to the session that spawned them. They do not address each other. That is what
the tooling provides, and it is also the right shape here: a mesh of agents passing artifacts
hand-to-hand has no single place where a design iteration's state is true, and no single place to
audit it afterwards. One orchestrator holding the state, with specialists reporting in, does.

---

## 5. Decision 1 — agents above the pipeline

**Deterministic work stays in code.** Generating geometry, meshing, solving, reading results back:
these must be reproducible and auditable, and an agent in the middle makes them neither. They are
already `PipelineStageDefinition`s and should stay that way.

**Agents do the judgment-shaped work**, which the pipeline cannot:

- **Triage.** A stage failed; read the log, the artifact and the source, and say why.
- **Plausibility.** Is this reading credible? This is the check that found inertia being reported
  about the document origin, and the kg·cm²→kg·m² conversion.
- **Cross-validation.** Compare against closed form. `Izz` matching `m(rᵢ²+rₒ²)/2` to a ratio of 1
  is what made the tube result trustworthy; `analytic_tau_cr()` plays the same role for frames.
- **Proposing** a parameter change, with the trade-off stated.
- **Writing the design record** so the reasoning survives the session.

The test for whether something belongs to an agent: *would two runs producing different answers be
a bug?* If yes, it is code.

---

## 6. Decision 2 — only a stage service declares success

### The evidence

Every tool in this chain can report success without having done the work:

| Tool | How it lies |
|---|---|
| MATLAB | `Execute` returns error text **as a string** — a `try` block never fires |
| FEMAP | Returns 0 without throwing |
| MYSTRAN | **Exits 0 after a FATAL** |
| Fusion add-in | Answers HTTP 200 carrying `{"success": false}` |
| Fusion MCP route | Returns success carrying `isError: true` |
| Fusion, past 10 documents | `physicalProperties` returns **0 without raising** |

This is not a list of bugs to fix. It is the environment. `FusionStageService` exists because of
it — it refuses a design where nothing has mass, rather than passing a zero downstream.

### Why agents make it worse

An agent that believes a success report hands a confident wrong answer to the next agent, which
builds on it. The error is then three stages deep with a plausible artifact attached, and the
conversation that produced it reads as competent throughout. Autonomy multiplies this failure; it
does not dilute it.

### The rule

> An agent may propose and interpret. It may not set the verdict.
>
> `ToolRun.ProducedUsableOutput` is the verdict. It is computed from evidence by the stage
> service, never asserted by a model.

### The mechanism

Instruction is not enough — an agent can forget. Put the check where it cannot be skipped, in a
`PostToolUse` hook that inspects tool output before the model sees it and rejects:

- a Fusion response carrying `"success": false` despite HTTP 200
- mass properties reading `0` (the Inactive/Read-Only symptom; see
  `FusionDocumentService.FreeTierActiveDocumentLimit`)
- a MATLAB return that begins `Error`
- a MYSTRAN exit of 0 whose `.F06` contains `FATAL`

`PDQStudio/tools/structures/FrameDeck.py` already does the last of these in `parse_f06`, which
looks for the FATAL *before* it looks for an answer. The hook generalises that to every tool.

---

## 7. Decision 3 — the lease, enforced structurally

### The hazard

Fusion's contract addresses `documents/active` — *whatever has focus*. Two agents both operating
on "the active document" silently operate on each other's model. There is no addressing that keeps
them apart, so **this is not a locking bug that can be fixed inside the agents; it is the shape of
the API.** The MATLAB workspace has the same property.

### The enforcement

Subagent definitions restrict which tools an agent may use. So give **only the CAD agent the Fusion
tools**. The Simulink and UE agents then cannot reach Fusion — not by discipline, but because the
capability is absent. Structural, not procedural, and it survives an agent that has forgotten its
instructions.

### What may run in parallel

Agents whose tool sets do not overlap on a single-instance resource. A reasonable split:

| Agent | Holds | May run alongside |
|---|---|---|
| `cad` | Fusion tools | everything except another `cad` |
| `simulink` | MATLAB/Simulink tools | everything except another `simulink` |
| `fea` | MYSTRAN, FEMAP | all |
| `ue` | UE launch and packaging | all |
| `docs` | repository files only | all |

Serial through each instrument, parallel across them.

---

## 8. Each agent carries its own traps

**Subagents start cold.** They do not inherit the conversation, so anything an agent must not
rediscover belongs in its definition, not in chat history:

- **CAD** — Fusion's internal unit is the **centimetre** and angles are **radians**, whatever the
  document displays; **inertia is reported about the document origin, not the centre of mass**;
  past ten active documents mass properties read 0 with no error; **any modal dialog blocks
  Fusion's main thread**, including the Scripts and Add-Ins dialog itself, so a hang is a timeout
  rather than an error.
- **Simulink** — `Execute` returns errors as strings; R2011a and R2025b are both selectable and the
  choice is per world, so an agent must not assume a release.
- **FEA** — MYSTRAN exits 0 after a FATAL and is not a commercially validated code; FEMAP returns 0
  without throwing.
- **All** — a tool reporting success is not evidence that it did the work.

---

## 9. The concrete shape in Claude Code

| Need | Mechanism |
|---|---|
| Reach the tools | MCP servers in `.mcp.json`, or Bash against the existing `FusionCheck` verbs |
| Domain agents with restricted tools | `.claude/agents/*.md` |
| Rules that must never be forgotten | `CLAUDE.md` |
| Verification that cannot be skipped | `PostToolUse` hooks in `settings.json` |
| Repeatable procedures | `.claude/skills/<name>/SKILL.md` |
| One-command iteration | `.claude/commands/*.md` |

MCP wrappers are a tidiness upgrade over the CLI, not an enabler. The CLI already works; wrap it
when the addressability is worth the maintenance, not before.

---

## 10. Where this must run

**On the desktop.** Fusion, MATLAB, FEMAP, MYSTRAN and UE are local Windows applications reached
over `localhost`. A cloud session cannot see any of them, whatever the architecture — which makes
the obvious route from a tablet (the web app) the one route that cannot work. Drive it over SSH or
Remote Control instead, so the session runs on the machine that holds the tools.

Unattended operation needs care beyond that: Fusion is a GUI application, so the Windows session
must stay unlocked and awake; a modal dialog cannot be dismissed remotely; and the ten-document cap
is precisely the failure a long automated loop manufactures. The hooks in §6 are what turn those
from *silently wrong* into *stopped, with a reason*.

---

## 11. Acceptance

One demonstration exercises the whole of this:

> A part designed in the CAD pipeline, analysed through the FEA pair, its result cross-checked
> against closed form by an agent, a parameter change proposed and applied, and the second
> iteration recorded — with every stage verdict set by its stage service and no agent having
> declared anything successful.

Nothing short of that proves the loop closes.

---

## 12. Open questions

| # | Question | Why it matters |
|---|---|---|
| 1 | Who holds the lease mechanically — tool restriction alone, or an explicit lock file too? | Tool restriction stops *other agents*. It does not stop a second Claude Code session, or the user working in Fusion by hand. |
| 2 | Does a design iteration's provenance live in `ToolRun`, or somewhere new? | An agent-proposed parameter change should be as auditable as a stage run. `ToolRun` carries `ResolvedVia`; it may or may not be the right home. |
| 3 | MCP wrappers over `FusionCheck`, or leave it a CLI? | Maintenance cost against addressability. Not urgent. |
| 4 | What persists between sessions beyond files in the repository? | Subagents start cold by design; the orchestrator's state currently does too. |
| 5 | Is a second Claude Code session ever wanted, or are subagents always enough? | Sessions can message each other; subagents cannot. That is the only reason to reach for one. |
