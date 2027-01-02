# Developer guide

This guide gives an English overview. The detailed documents in [docs/mono](mono/) are in Chinese, and they take priority if the two differ.

## Repository map

| Path | Contents |
|---|---|
| [mono/src](../mono/src/) | C# source: game adapter, layout solver and safe changes |
| [mono/tests](../mono/tests/) | Contract tests, layout replays and data tests |
| [mono/frozen](../mono/frozen/) | Fixed public test cases |
| [mono/tools](../mono/tools/) and [mono/packaging](../mono/packaging/) | Build and release checks, package files, version ledger |
| [docs/mono](mono/) | Architecture, design decisions, test and release process |
| [AGENTS.md](../AGENTS.md) | Rules for AI agents |

[VERSION.json](../VERSION.json) records the source version and the published version.

## Build and test

You need Windows x64, Python 3.10 or later, PowerShell 7, the .NET SDK named in [mono/global.json](../mono/global.json), and a local copy of the game. Game files are not in this repository. Set `PROBABLY_STOLEN_MONO_DIR` to the game folder. If the SDK is not in `PATH`, set `DOTNET_EXE` as well.

```powershell
# Portable checks: metadata, links, file paths and commit identities
python -X utf8 mono/tools/check_handoff.py dev --base <trusted-ancestor>

# Current regression tests, compared with the published package
python -X utf8 mono/tools/current.py --approved-zip $env:SIA_PUBLISHED_ZIP
```

See [build and test](mono/BUILD_TEST.md) for details. The [GitHub workflow](../.github/workflows/handoff.yml) runs only the portable checks. It does not run the game.

## Solver routes

The flow chart in the [README](../README.md#how-the-solver-works) shows the main routes for a manual sort. These are the exceptions and details:

| Case | Route |
|---|---|
| No rotation, with a movable firearm | v3.17.63 solver, for any container size |
| No rotation, with fixed items and no movable firearm | General search, with extra scoring for this mode |
| Repeated sort of an unchanged container, general search | The search continues from where it stopped |
| Automatic sort after an item is dropped, no rotation, with fixed items or a movable firearm | General search |

- "No rotation" has been the default for new installs since v3.17.47. Firearms may still turn so that they fit together. Existing users keep their setting.
- The general search uses a weighted score. The block search does not. It compares height first, then a fixed list of other measures.
- For containers over 100 usable cells, the block search tries up to four heights. A result is accepted if it reaches the lower limits. Otherwise it must be no worse than v3.17.63 in height, medium-sized gaps, all gaps and firearms that are not fitted together.
- **Search longer when arranging** (experimental, off by default): Each arrange takes about 3 times as long to calculate. A few containers end up tidier; most stay the same. It passes `longer: true` to `FastPack.Best`, which allows up to four times the search. When a container falls back to the block-segment engine, a shared-work or search-slice fallback triggers one retry with four times the shared budget; only on that retry for 101–300 usable cells are the slab and column limits also quadrupled.
- Beam search is no longer the main method, but two helper steps still use a small beam.
- [DeterministicSolver.cs](../mono/src/PortedShared/Core/DeterministicSolver.cs) still contains an older solver based on free rectangles and a skyline. The current mod does not call its main search. Its density modes appear only in logs.

Start with [Native34Solver.cs](../mono/src/PortedShared/Core/Native34Solver.cs), [GlobalSearchSession.cs](../mono/src/PortedShared/Core/GlobalSearchSession.cs) and [BlockSegmentArrangeController.cs](../mono/src/PortedShared/BlockSegmentRC/Engine/BlockSegmentArrangeController.cs).

## Safe changes

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="readme/safe-changes-dark.svg">
  <img src="readme/safe-changes-light.svg" width="800" alt="Five steps: snapshot, plan, check, apply and verify. If a move is refused or the final state differs, the original layout is restored and checked.">
</picture>

The solver works on a copy of the data and never touches live game objects. If the game refuses a certain item, the mod can keep that item in place and plan the rest again, for up to three items per sort. Undo restores positions and directions. It does not turn back game progress. See [design decisions](mono/DECISIONS.md) and [undo](mono/UNDO.md).

## What the tests cover

| Test set | What it checks | In this repository |
|---|---|---|
| 8,205 JSON cases | Reading and writing data, not layout quality | Yes |
| 208 synthetic layouts | Solver output against an approved build | Yes |
| 1,383 sort replays | 461 inputs, each sorted three times | No |
| 63 contract test folders | Settings, moving items, undo, text and other rules | Yes |

One old contract expectation still fails and is listed in the [maintenance notes](mono/MAINTENANCE_TODO.md). The game itself is not part of these tests.

## Example containers

The two examples in the README come from a set of 36 containers. The set was picked from 1,560 generated containers, by theme and size, as the ones that the built-in sort left most untidy. All 36 were sorted with v3.17.81 and no rotation.

| Average over 36 containers | Groups | Gaps | Rows used |
|---|---:|---:|---:|
| Built-in sort, large items first | 24.1 | 40.2 | 13.8 |
| Built-in sort, small items first | 21.1 | 5.3 | 14.3 |
| Smart Arrange | 12.8 | 1.0 | 11.0 |

The containers hold 12.8 kinds of item on average, so 12.8 groups means one group for each kind. Smart Arrange left no gaps in 24 of the 36. The solver has been stable since then: v3.17.81 and v3.17.88 gave identical layouts in all 1,383 sort replays.

The container below is a harder one. It has 123 items of 7 kinds, and its contents were fixed before any sort was run. Smart Arrange still keeps each kind in one group, but the second built-in sort leaves fewer gaps.

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="readme/fixed-sample-dark.svg">
  <img src="readme/fixed-sample-light.svg" width="800" alt="The same 123 items before sorting, after two built-in sorts, and after Smart Arrange. Separate groups: 103, 13, 8 and 7. Gaps: 88, 38, 6 and 18.">
</picture>

The built-in sort was reproduced offline from the game's own rules.

## Where the README numbers come from

Private evidence is not published because it includes captured inventories and evaluation material.

| Number | Source | Version or date |
|---|---|---|
| 750,000+ subscribers in the first 62 days | [Steam Workshop page](https://steamcommunity.com/sharedfiles/filedetails/?id=3829206666): 755,744 current subscribers. The badge in the README shows today's number, read from Steam by Shields.io | 30 December 2026 |
| 99% positive, 3,243 ratings | Steam Workshop statistics: 3,226 positive, 17 negative | 30 December 2026 |
| 72 updates | Public [change notes](https://steamcommunity.com/sharedfiles/filedetails/changelog/3829206666) | 30 December 2026 |
| 36 containers: groups, gaps and rows | Counted from stored solver output for generated containers | v3.17.81, December 2026 |
| Harder example: 18 and 6 gaps | Private offline report, generated input with a fixed seed | v3.17.81, 10 December 2026 |
| 22 of 461, 92 to 36, 0.9 to 2.9 s | Private solver study. The 22 include several snapshots of the same containers. Seven had no gaps at either limit | v3.17.89, 16 December 2026 |
| 52 pairs, 30 preferences, 4 against the score | Private review of my labels. All pairs were synthetic containers at least 90% full | October 2026 |
| 22 wins, 2 losses, 6 ties; 12 of 20; 2 of 6 | Private preference index. The full-row step also had 4 losses and 4 ties; the column idea had 4 losses | November 2026 |
| About 138,000 subscribers, about 13 hours (12 h 51 min) | Private publishing records; public [change notes](https://steamcommunity.com/sharedfiles/filedetails/changelog/3829206666) | 3 and 4 November 2026 |
| About five hours to roll back | Private publishing records | 11 December 2026 |
| 0.1 to 4.1 s in the game | Private timing report, ten sorts on one computer. The eight that changed the layout took 0.9 to 2.9 s | v3.17.22, 31 October 2026 |

In the examples, gaps are empty cells outside the largest free area. In the solver study, they are free areas that do not reach the open end of the container. Offline and in-game times are separate measurements.

### Memory

These are median allocations in offline tests that use the game's Mono runtime, from v3.17.68 to v3.17.69.

| Case | Before | After |
|---|---:|---:|
| Large firearm cabinet | 90.9 MB | 65.1 MB |
| Over 300 cells, no firearms, new search | 16.6 MB | 8.3 MB |
| Making room for an item | 14.5 MB | 2.0 MB |

## Releases

Only the reviewed package is published, and it is not rebuilt after approval. After publishing, it is downloaded again and compared file by file. Each release is added to the [version ledger](../mono/packaging/versions.json). See the [release process](mono/PROCESS.md).
