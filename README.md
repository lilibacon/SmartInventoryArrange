# Smart Inventory Arrange

[![Current Steam subscribers](https://img.shields.io/steam/subscriptions/3829206666?label=Steam%20subscribers)](https://steamcommunity.com/sharedfiles/filedetails/?id=3829206666)

A mod for the PC game *Probably Stolen* that tidies storage containers. It keeps items of the same kind together, lines them up, and brings the free space together.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/readme/stats-dark.svg">
  <img src="docs/readme/stats-light.svg" width="800" alt="Steam Workshop, 30 December 2026: more than 750,000 subscribers in the first 62 days, 99% positive from 3,243 ratings, 72 updates.">
</picture>

Behind the button is a two-dimensional packing problem: irregular shapes, a limited grid, and goals that pull against each other. Warehouses face a similar question, called slotting: where should each product go so that orders are quick to pick?

I design and maintain the mod as **PtitLardon**. I wrote the first prototypes in Python: a greedy rule-based version, then dynamic programming and beam search. Codex, an AI coding agent, ported them to C# and wrote the later solver, tests and documentation under my direction.

[Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3829206666) · [Nexus Mods](https://www.nexusmods.com/probablystolen/mods/691) · [Change notes](https://steamcommunity.com/sharedfiles/filedetails/changelog/3829206666) · [Developer guide](docs/DEVELOPMENT.md)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/readme/example-dark.svg">
  <img src="docs/readme/example-light.svg" width="800" alt="Two containers before sorting, after two built-in sorts, and after Smart Arrange. First container: 29, 21, 18 and 13 groups; 36, 49, 5 and 0 gaps; 16, 14, 13 and 10 rows. Second container: 49, 28, 28 and 15 groups; 88, 56, 5 and 0 gaps; 18, 15, 14 and 11 rows.">
</picture>

*Each colour is one kind of item. Gaps are empty cells cut off from the main free area. Sorted offline with v3.17.81; see [more examples](docs/DEVELOPMENT.md#example-containers).*

## Using the mod

1. Subscribe on the Steam Workshop, enable the mod in the game's mod manager, and restart the game.
2. Open a container, right-click an empty cell, and choose **Smart Arrange**.
3. Choose **Keep-in-Place Arrange** if some items, such as machines, should not move.

Press **F6** for settings and optional features, such as making room for a new item. The mod supports English, Simplified Chinese and Russian, and sends no usage data.

## The layout problem

For every movable item, the solver chooses a position and, if rotation is allowed, an orientation. Items must stay inside the usable cells, they cannot overlap, and fixed items cannot move. The game must also accept every move.

Among the layouts that follow these rules, the solver looks for one that is easy to read:

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/readme/layout-goals-dark.svg">
  <img src="docs/readme/layout-goals-light.svg" width="800" alt="Three pairs of small grids. A better layout keeps one kind together, lines up the rows, and leaves usable space.">
</picture>

Keeping one kind together may leave a gap, and filling that gap may split another kind. When the goals conflict, tidiness comes first.

## How the solver works

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/readme/solver-routes-dark.svg">
  <img src="docs/readme/solver-routes-light.svg" width="800" alt="Flow chart. If items can rotate, a general search is used. If not, containers with up to 100 usable cells use the solver from version 3.17.63. Larger ones use a block search and return to the version 3.17.63 solver if the result misses the targets. Every result is checked, applied and verified.">
</picture>

- **Search longer when arranging isn't solved** (experimental, off by default): For containers of about 100 cells or more. If the normal search runs out, try once more. The layout may get tidier, or it may take longer with the same result. Enable it under **Arrange** in F6 with item rotation disabled.
- **General search** remembers dead ends, so it can skip them later. A weighted score picks the final layout, and a small learned model breaks ties.
- **Block search** treats each kind of item as one building block, then solves the rest as an exact cover problem with Algorithm X. If the result misses its targets, the v3.17.63 solver takes over.
- **The search limit** counts steps, not seconds, so slow and fast computers get the same layout.

The [developer guide](docs/DEVELOPMENT.md#solver-routes) describes the routes in detail.

## What the tests show

**Tidier layouts.** In an offline test on 36 containers that the built-in sort leaves untidy, Smart Arrange put every kind in a single group each time. It also used the fewest rows in all 36: 11.0 on average, against 13.8 and 14.3 for the two built-in sorts.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/readme/test-results-dark.svg">
  <img src="docs/readme/test-results-light.svg" width="800" alt="Left: with about eight times the search limit, gaps in 22 containers fall from 92 to 36, while the longest search grows from 0.9 to 2.9 seconds. Right: in 30 blind pairs the new solver wins 22, ties 6 and loses 2. In 52 earlier pairs the author agrees with the score in 26, has no preference in 22 and disagrees in 4.">
</picture>

**More search or less waiting.** In an offline study, 22 of 461 containers reached the search limit. With about eight times the limit, their gaps fell from 92 to 36, but the longest search grew from 0.9 to 2.9 seconds. The extra search helped in 13 of the 22; 7 others had no gaps to remove.

**When the score and I disagree.** I also judged pairs of layouts without knowing which solver made them. In October, I had a clear preference in 30 of 52 pairs. In 4 of those I disagreed with the score used at the time, and each time I picked the layout that split a kind into more groups. Later rounds decided what stayed in the solver: a step that completes full rows won 12 of 20 pairs and was kept, while a column-based idea won 2 of 6 and was dropped.

## Two releases that went wrong

**A default that was wrong.** On 3 November 2026, v3.17.41 added automatic room-making: if a new item did not fit, the mod moved other items. I released it switched on, when the mod had about 138,000 subscribers. Players told me it had scrambled layouts they had arranged by hand. About 13 hours after the release, I switched it off for everyone. Undo followed on 6 November. The feature is still off by default today.

**A problem with no known cause.** On 11 December, players reported that v3.17.82 refused items even when there was space. Offline tests could not reproduce it. I decided not to wait for an explanation and went back to v3.17.81, about five hours after the release.

## How it was built

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/readme/development-path-dark.svg">
  <img src="docs/readme/development-path-light.svg" width="800" alt="The author's Python prototypes go to Codex, which ports them to C#, builds the solver and writes tests. Changes pass release checks and need the author's approval before release. Player feedback returns to the author, who sets the goals and rules for the next change.">
</picture>

I started with almost no background in algorithms. My first version placed items one by one and stood every rotatable item upright, because that was the simplest thing to code. I did not like the results, so I did not release it. I used ChatGPT and the literature to learn about other methods, wrote two more versions in Python, and compared them with the first. When the results were good enough, the algorithm was ported to C# and I released the mod.

The more advanced search was beyond my own skills, so I had Codex build it, following the rules in [AGENTS.md](AGENTS.md). My part is to set the goals and safety rules, judge layouts, read player feedback and decide what to release. Nothing is published without my approval. The early Python prototypes are not in this repository. This README was drafted with Claude and checked by me.

## Limits and next steps

- The search stops at a fixed limit, so a better layout may exist.
- A tidy layout is not always the most compact one. The guide includes a container where a built-in sort leaves fewer gaps.
- I have been the only judge of layout quality. The next step is a small study with players.
- The last timing inside the game is from v3.17.22, where ten sorts took 0.1 to 4.1 seconds. The current version needs a new one.

## For developers

The C# source is in [mono/src](mono/src/) and the tests are in [mono/tests](mono/tests/). The [developer guide](docs/DEVELOPMENT.md) covers building, testing, safety checks and the source of each number above.

The project's original work is under the [MIT licence](LICENSE). Game files are not included; see the [licence scope](LICENSE_SCOPE.md).

### Archive

The old IL2CPP version, with its original credits and licences, is kept for reference under the tag [`archive/il2cpp-final`](https://github.com/lilibacon/SmartInventoryArrange/tree/archive/il2cpp-final).
