# Layout quality scores and gallery

Added 2026-10-17 as step 1 of [ADR 004](../architecture-decisions/004-layout-engine-direction.md).
The fuzz invariants check that a layout is *correct*. These tools score how it *looks*, and
render it so you can judge it by eye. Code: `tests/FamilyTree.Web.Tests/LayoutQuality/`.

## The scores (`LayoutQualityMetrics`)

All in layout units (canvas pixels at zoom 1). Nothing fails on them yet; they're a baseline.

| Score | What it means |
|---|---|
| Partner gap | Horizontal distance between the two partners of every drawn couple. Over 200 (the engine's `SpouseSpacingX`) counts as a loose couple. |
| Crossings | Connector lines from two different families that cross. Lines that only touch or meet at an end don't count. |
| Lines through nodes | A connector passing through a person it doesn't start or end at. |
| Lines through names (added 2026-10-25) | A connector passing through a person's name or birth year under their circle (`LayoutQualityMetrics.LabelBox`: PersonNode's label, width estimated per character). Found live: couple lines through a partner's name, a single parent's stem through their own. |
| Node overlaps | Two people's circles overlapping. |
| Lines on top of another family's (added 2026-10-23) | Pieces of two different families' lines running together (same direction, within 3 units). They read as one family, so the drawing states a relationship that isn't there: on the live tree Ray's line from Louis + Lillian ran along Morry and Isador's, so they looked like brothers. Two sibling links that share a person may merge (everyone on them is a sibling). |
| Connector length | Total length of all connector lines. Lower means more compact. |
| Family off-centre | For each set of children sharing the same parents, how far the children's centre sits from the parents' centre. |

## Fixtures

A fixture is a family as Person + Relationship rows in JSON, loaded through `PersonMapper`
and `CoupleHelper` exactly as the site loads it.

- `Fixtures/two-bridges.json` (checked in): a reconstruction of the 2026-10-16 screenshot
  from the people visible in it. "Ex Placeholder" stands in for Joseph's former spouse, whose
  node was off-screen. David, Esther and "TF" are left out because their relationships
  weren't readable. It does **not** reproduce the live layout exactly (see "What it showed").
- `Fixtures/private/` (gitignored): live exports. **The repo is public; never commit one.**

### Exporting the live tree

**The easy way (2026-12-27):** Admin > Dashboard > "Export tree for layout testing" (super-user
only). Move the downloaded `live-<date>-<time>.json` into `Fixtures/private/`. It exports the
family your account is linked to, with `focus` and `anchor` already set to you. To study a
change, export before it and after it.

The steps below do the same by hand, for when the app can't be used.

1. Find your family's id: Azure portal > the SQL database > Query editor,
   `SELECT Id, Name FROM Families;`
2. Run `scripts/export-layout-fixture.sql` against the production database with that id, e.g.

   ```
   sqlcmd -S <server>.database.windows.net -d <database> -G -y 0 -v FamilyId="<family guid>" -i scripts/export-layout-fixture.sql -o tests/FamilyTree.Web.Tests/LayoutQuality/Fixtures/private/live.json
   ```

   Or paste the script into the portal's Query editor (replace `$(FamilyId)` with the id),
   copy the single result cell, and save it as `Fixtures/private/live.json`. Header lines or
   stray text around the JSON are ignored by the loader.
3. Add `"focus": "<your person guid>", "anchor": "<your person guid>"` after the opening `{`.
   Focus sets node sizes; anchor is the signed-in user's own person, which the archived
   engine uses to choose each lineage's side. Without it the layout can be mirrored from
   what you see on the site (added 2026-10-18, after it hid the live Ellen + Marc gap).

The script is read-only and exports only ids, first/last names, birth dates and relationship
type/end date.

## Running

```
# Scores for every fixture, printed in the test output (runs in CI too):
dotnet test tests/FamilyTree.Web.Tests --filter "FullyQualifiedName~LayoutFixtureTests" --logger "console;verbosity=detailed"

# The gallery (local only), PowerShell:
$env:FAMILYTREE_LAYOUT_GALLERY = "1"; dotnet test tests/FamilyTree.Web.Tests --filter "FullyQualifiedName~LayoutGalleryTests" --logger "console;verbosity=detailed"
```

### The ratchet (added 2026-10-23)

`LayoutRatchetTests` runs in CI with the rest of the suite. It scores `TimelineLayoutEngine`
on the 500 generated families and on every fixture, and fails if any score is worse than its
limit in `LayoutQuality/ratchet.json` (all scores are lower-is-better, compared rounded to a
whole unit). The test output lists every worse score as `WORSE:` and every improvement as
`better:`. Private fixtures are checked only where the file exists, so `live` is checked on
your machine and skipped in CI.

```
# After a change that improves scores, tighten the limits (never loosens), PowerShell:
$env:FAMILYTREE_RATCHET_UPDATE = "1"; dotnet test tests/FamilyTree.Web.Tests --filter "FullyQualifiedName~LayoutRatchet"; Remove-Item Env:FAMILYTREE_RATCHET_UPDATE
```

A round of layout work: pick one gap, change the prototype, run the ratchet and look at the
gallery. When a round is worth keeping, cut it as a version (`layout-versions.md`, added
2026-10-25). If a score has to get worse for a better-looking result, edit `ratchet.json` by
hand and give the reason in the commit message. Run the update with the live export present
so its limits tighten too.

The gallery writes `artifacts/layout-gallery/index.html` (gitignored): every fixture, then
the four worst generated families for each score (judged under the archived engine). Since
2026-10-17 each one is drawn twice, by the archived engine and by the `TimelineLayoutEngine`
prototype, each with its scores and an SVG drawn from the same connectors the canvas draws.
Since 2026-10-23 there are two more rows per family, from `LayeredBaselineEngine`: an
off-the-shelf layered layout (MSAGL, the same kind of algorithm as dagre and ELK), once in
generation rows and once with the birth-year Y. It's the common-practice yardstick for the
prototype; results are in ADR 004, "Step 5". Couples wider than 200 are labelled in red; overlapping
people get a red ring. The test output also prints aggregate scores over all generated
families. Options: `FAMILYTREE_LAYOUT_GALLERY_CASES` (default 500) and
`FAMILYTREE_LAYOUT_GALLERY_OUT` (output path); generated families use the fuzz harness's
seed (`FAMILYTREE_FUZZ_SEED`, default 20261010).

## Baseline (2026-10-17, `master` at e1c21bd)

500 generated families, seed 20261010:

| | |
|---|---|
| Families with a loose couple | 164 of 500 |
| Max partner gap | mean 285, worst 1690 |
| Crossings | 792 in total, in 183 families |
| Lines through nodes | 674 in total, in 212 families |
| Node overlaps | 15 in total, in 13 families |
| Family off-centre (max per family) | mean 263 |

## Trying the prototype in the real app

The app picks its engine from `Layout:Engine` (`Legacy` by default, or `Timeline`). Locally:

```
dotnet user-secrets set "Layout:Engine" "Timeline" --project src/FamilyTree.Web
cd src/FamilyTree.Web && dotnet watch
```

Sign in as yourself (the dev sign-in has no family and no linked person, so it shows an
empty tree). `dotnet user-secrets remove "Layout:Engine" --project src/FamilyTree.Web`
switches back. Nothing changes in production unless `Layout__Engine` is set on the App
Service.

## What it showed on day one

`two-bridges` on `master` (with PR #63): Ellen + Marc sit 200 apart, but Ray is 1000 away
from under his parents, Louis + Lillian, and his connector runs across Rebecca + Joseph's
whole family. On the code before PR #63 the same fixture had Ellen + Marc 360 apart and a
worst family off-centre of 760. Closing one gap moved the cost elsewhere, which is the
pattern ADR 004 describes. The live screenshot's gap is wider than either: about 830 screen
pixels, roughly 680 layout units if Rebecca + Joseph (245 screen pixels apart) are at the
standard 200. So the live tree has relatives the reconstruction lacks, and a live export is
needed to see why.

## The live tree (exported 2026-10-18)

30 people, 8 couples, exported through the portal Query editor (replace `'$(FamilyId)'` on
the `DECLARE` line with the family's id first; the portal doesn't substitute sqlcmd
variables and fails with "Conversion failed when converting from a character string to
uniqueidentifier"). The copied result cell loaded without truncation.

Set `"focus"` and `"anchor"` to your own person id. The site passes the signed-in user's
person as the anchor, and the archived engine uses it to choose which lineage goes on which
side; without it this tree laid out mirrored and looked fine.

| Score | Archived, `master` (deployed) | Prototype, 2026-10-17 | Prototype, 2026-10-18 |
|---|---|---|---|
| Couples over 200 | 1 (Ellen + Marc, 680) | 0 | 0 |
| Width | 1900 | 1400 | 1240 |
| Family off-centre, worst | 287 (Rose's siblings) | 300 (William) | 274 (Rebecca's nephews) |
| Node overlaps | 1 | 0 | 0 |
| Crossings | 1 | 1 | 0 |
| Lines through nodes | 1 | 6 | 4, all dashed sibling links |
| Connector length | 6727 | 6709 | 5911 |

- **Why Ellen + Marc are wide:** the archived engine reproduces the 2026-10-18 live
  screenshot node for node. With the anchor, Rose's family sits between Louis + Lillian's
  and Bud + Florence's; Rose takes the edge next to Ray, so Fannie and Max land between
  Ellen and Marc. Ellen can't move past Ray, nor Marc past Florence, which is the mechanism
  described in ADR 004's Context. PR #63 is deployed (8b18c70, 2026-10-17 03:17 UTC) and
  doesn't change this. (A first pass without the anchor wrongly concluded the gap was
  pre-#63 code.)
- **The overlap:** a sibling of Louis with no parents on the tree is drawn 10 units from
  Louis on the same row, also visible live.
- **The prototype** (second round, 2026-10-18) uses the anchor too: Rebecca's family on the
  left, then Louis's, then Bud + Florence's. Ray sits under Louis + Lillian with Rose beside
  him, Louis's two orphan siblings sit beside Louis's block, and Ellen + Marc are
  at 200. Weak spots: Rebecca's nephews (her sibling's sons) sit 274 from under their
  parent, and the four lines through people are dashed sibling links crossing a block (the
  Libby↔Lillian link crosses their husband Louis).
- `two-bridges.json` has no anchor, so its archived-engine numbers above aren't what Doug
  sees either.

## Neutral test families (B7 step 0, 2026-10-25)

Until now every fixture was Doug's own family, the one both engines were tuned on. Six
made-up families (names invented; the repo is public) now sit in `Fixtures/` beside
`two-bridges.json`. Each file's `note` says what it covers:

| Fixture | People | What it is |
|---|---|---|
| `vanilla-four-generations` | 42 | Every date known, both parents, one marriage each, two founding couples whose children marry. The easy case. |
| `realistic-descendants` | 44 | The descendants of one couple as a family historian enters them: old generations dateless, about a fifth of marriages ended, some second marriages with children, a few children with one parent recorded. |
| `realistic-ego-centred` | 33 | How a new user builds a tree: themself, parents (divorced, father remarried with a child), both sets of grandparents, aunts, uncles and cousins, some aunts entered as siblings with no parents, a great-grandparent line on one side only. |
| `realistic-two-families` | 33 | Two families entered separately and joined by a marriage, a second marriage between them a generation later, a widow who remarries, a child with only a mother. |
| `extreme` | 44 | Fourteen siblings, a man married five times (children by three wives), first cousins who marry, two sets of twins, an adopted child whose birth mother is also on the tree (three parents), a half-sibling by the founder's first wife, dateless people. |
| `deep-ancestor-line` | 30 | One surname line back ten generations, dateless before 1790. |

The script that wrote them was a one-off and isn't checked in; edit the JSON directly. The
fixture format gained an optional `isEnded` (an ended marriage with no date, as A1 stores
it). Scores for every fixture under every engine:

```
dotnet test tests/FamilyTree.Web.Tests --filter "FullyQualifiedName~EveryFixture_ScoredByEveryEngine" --logger "console;verbosity=detailed"
```

### Results, `master` at 70e2476

Scores per family: archived / prototype / layered baseline in generations / layered
baseline with birth years. The last one is the like-for-like yardstick for the prototype,
which keeps the birth-year axis.

| Fixture | Crossings | Lines through names | Overlaps | Couples over 200 (worst gap) | Family off-centre, worst | Width |
|---|---|---|---|---|---|---|
| vanilla | 4 / **0** / 0 / 0 | 14 / **0** / 0 / 12 | **5** / 0 / 0 / 0 | 0 / 0 / 0 / 0 | 213 / 160 / 156 / 156 | 1880 / 2465 / 2221 / 2221 |
| descendants | 4 / **4** / 0 / 2 | 18 / 0 / 4 / 18 | 0 / 0 / 0 / 0 | 0 / 0 / 0 / 0 | 700 / **493** / 1137 / 1137 | 4800 / 4280 / 4248 / 4248 |
| ego-centred | 2 / **0** / 7 / 1 | 7 / 0 / 4 / 6 | 1 / 0 / 0 / 0 | 0 / 0 / 0 / 0 | 900 / **158** / 232 / 232 | 1760 / 1617 / 2145 / 2145 |
| two-families | 1 / **6** / 0 / 7 | 6 / 0 / 1 / 7 | 0 / 0 / 0 / 0 | 2 (440) / 0 / 0 / 0 | 327 / **360** / 232 / 232 | 2000 / 2160 / 1987 / 1987 |
| extreme | 9 / **3** / 0 / 5 | 19 / 4 / 11 / 13 | 0 / 0 / 0 / 1 | 4 (600) / 4 (**800**) / 4 (600) / 4 (600) | 4180 / **2479** / 2887 / 2887 | 4540 / 4660 / 3653 / 3653 |
| deep line | 0 / **0** / 0 / 0 | 7 / 0 / 0 / 7 | 0 / 0 / 0 / 0 | 0 / 0 / 0 / 0 | 190 / **63** / 151 / 151 | 1040 / 592 / 602 / 602 |

Prototype lines through nodes: 0 to 2 per family, 3 on `extreme`. Lines on top of another
family's: none, except 8 on `extreme`.

- **The prototype holds up on families it wasn't tuned on.** No overlaps, no lines through
  names except in `extreme`, every couple at 200 except where one person has five
  partners, and the most centred families on four of six (within 4 of the best on `vanilla`). Against the birth-year baseline it
  has fewer or equal crossings on five of six.
- **The archived engine overlaps people on the easy family** (5 overlaps on
  `vanilla-four-generations`), relevant to A5.
- **Where the prototype is weak** (from the gallery drawings):
  - *Many partners.* Amos's five wives are strung out to his left at 200, 400, 600 and 800,
    their dashed lines stacked across each other; his first wife's children sit on his
    right under his current wife's line, so they read as hers.
  - *Three parents.* The adopted child's adoptive parents are drawn 400 apart with his birth
    mother between them, so the couple line runs through her.
  - *A child by a founder's earlier marriage* (Boaz) lands at the far end of the row; his
    line spans all fourteen half-siblings.
  - *Two families joined twice* (`realistic-two-families`, 6 crossings): the bridge couple's
    children and their cousins share one band with a third family's line, and one child
    sits left of his parents' family. The generation-row baseline has 0 here, the
    birth-year one 7, so most of the cost is the birth-year axis, not the prototype.
  - *Children of a second marriage* in `realistic-descendants` spread under the
    neighbouring family, where the 4 crossings come from.

`extreme` has all four engines over 200 on four couples: a person can have at most two
partners beside them, so that score can't reach zero there.

## Comparing saved versions and experiments (added 2026-12-30)

One page showing one family drawn by the archived engine, every `layout-vN` tag, the last
commit and any experiment, with crossings, width and how far each generation of direct
ancestors stands from the child you descend from:

```
python scripts/compare-layouts.py <family.json> <your first name> [--experiments <folder>]
```

It writes `artifacts/layout-compare/index.html` (gitignored: it holds real names). Each version
is built in a throwaway worktree, so it takes several minutes. An experiment is a `.patch`
against the last commit whose first line is its title; other uncommitted changes are
drawn only for the hourglass prototype. Drawings of tags are kept in `artifacts/layout-compare/kept`. `LayoutSnapshotTests.cs` is copied into old versions, so it may only use code every
tag has. Folding and the stored "Improved" arrangement are not shown.
