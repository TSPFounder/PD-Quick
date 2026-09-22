# Dream World Maker — Narrative & Story

## Overview

Dream World Maker is framed as an interactive experience, not just a simulation viewer. The user enters a story that gives purpose and context to every world they help design and build.

## The Opening — The Office Meeting

The user begins in an **office environment** — a real, inhabited space that establishes the world as grounded and contemporary. In the office they meet a **representative** of the group (character TBD) who introduces the mission and walks the user through the founding process.

The office meeting is not just an introduction — it is a **founding moment**. By the end of it the user has made two defining choices and a financial commitment that establishes them as a founding member of their community.

### Choice 1 — Terrain Type
The user selects the physical landscape their community will inhabit. Terrain types include (to be finalised):

| Terrain | Character |
|---|---|
| Mountainous | Dramatic elevation, limited flat land, scenic, challenging infrastructure |
| Plains | Open, flat or gently rolling, highly buildable, agricultural potential |
| Coastal | Edge-of-land setting, water access, maritime exposure |
| Island | Surrounded by water, naturally bounded, self-reliance emphasis |
| Forest / Woodland | Tree-covered, sheltered, rich ecology, limited sightlines |
| River Valley | Linear geography defined by water, fertile, natural corridors |
| Desert / Arid | Sparse, hot, dramatic light, resource-constrained |
| Rolling Hills | Varied terrain, scenic, moderate buildability |

### Choice 2 — Environment Type
The user selects the character and density of their community — how people will live together within that landscape:

| Environment | Character |
|---|---|
| Urban | Dense, transit-oriented, cultural, shared infrastructure |
| Suburban | Residential, family-oriented, balance of private and shared space |
| Small Town | Low-density, walkable, civic, locally self-sufficient |
| Small Island | Maritime-oriented, off-grid or semi-off-grid, close-knit |
| Rural | Agricultural or land-based, open space, quiet, food production |

The combination of terrain and environment defines the community's physical identity — a Mountainous + Small Town community is a fundamentally different place from a Plains + Urban one, and the DWM pipeline will produce different design priorities for each.

### The Deposit — Community Fund
At the close of the meeting, the user makes a **large deposit into the community fund** — a cooperative financial structure modelled on a community bank. This is their founding contribution: it establishes their stake in the community, funds the initial design and development work, and signals commitment to the cooperative model.

The community fund is the economic backbone of the community. It is collectively managed, used to finance infrastructure and design projects, and grows as more members join. The user's deposit makes them a principal founding member with a say in what gets designed and built.

This financial commitment gives every subsequent design project weight — the user isn't designing for abstract reasons, they are investing in a real community that will reflect their choices.

## The Group

The group is an organization dedicated to supporting the establishment of cooperative communities — groups of people who have chosen to design and build the life they actually want to live, collectively. The group does not impose a vision; it provides the tools, expertise, and network for communities to realize their own.

The representative is the group's liaison: knowledgeable, enabling, non-directive. Their role is to guide the user through choices, not make choices for them.

## The User's Role

Once the office meeting is complete — terrain chosen, environment chosen, deposit made — the user becomes a founding member of their community. Their ongoing role is to commission and oversee the design and simulation of the things that community needs, using the DWM engineering pipeline, so the community can see and evaluate its world before committing to building it in reality.

## Narrative Progression (outline — to be developed)

1. **Office meeting** — representative introduces the group; user selects terrain type and environment type; user makes founding deposit into the community fund
2. **Community introduction** — the user's chosen world is revealed: terrain + environment rendered in UE 5.7 as an initial landscape
3. **First design project** — community needs something; user takes it through the DWM pipeline (bike is the reference example)
4. **Pipeline engagement** — requirements → design → analysis → simulation; community sees the result and responds
5. **World expansion** — further projects fill out the community; the world becomes more complete over time

## Open Questions

- What is the group called? Who is the representative?
- What is the office setting — geography, era, architectural tone?
- How is the community fund visualised — is there a running balance the user can see?
- Does the deposit amount affect what the user can commission early on (resource constraints)?
- Do other community members appear as NPCs, or is the community represented more abstractly at first?
- Is there conflict or tension — communities with competing needs, budget constraints, design tradeoffs?
- Single-player or multi-user (multiple founding members contributing to the same community)?
- Can a user be a member of more than one community?

## UE Implications

- The **office scene** is a UE 5.7 level: the entry point and potentially a persistent home base the user returns to between projects
- The office scene requires a **terrain/environment selection UI** — presented naturally within the meeting (a map, a planning table, a digital display)
- The **community fund deposit** needs a UI moment — a signature, a transfer confirmation, something that makes it feel real and consequential
- The **representative** is an NPC requiring character design, dialogue, and animation
- Each **community world** is a UE 5.7 level assembled from the terrain and environment asset library, seeded by the user's two founding choices
- The DWM pipeline output — validated objects from UE 5.3 — is added to the community level as projects are completed, making the world progressively more inhabited
