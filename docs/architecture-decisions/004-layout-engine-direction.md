# ADR 004 — Direction for the tree layout engine: measure, then replace placement

**Date:** 2026-10-17
**Status:** Accepted 2026-10-17. The archived engine is frozen, step 2 is decided (keep the
birth-year timeline, option 1 below), the step 3 prototype exists behind a switch, and step 4
(both engines through the same tests) is done as of 2026-10-18.

## Context

After the layout-fuzz hardening round (R0-R13, 2026-10-10 to 2026-10-17),
`FamilyTreeLayoutEngine.cs` is about 2,300 lines and every fuzz invariant passes, but the
live tree still doesn't look refined. The screenshot from 2026-10-16 is the example:
Rebecca + Joseph and Florence + Bud sit at a normal partner distance, while Ellen + Marc
are about 830px apart.

Why that specific gap exists:

1. Ellen and Marc are a **cross-root couple** (they come from two families that are each
   already on the tree). Each is placed under their own parents first, then a post-pass
   pulls them together (`Pull cross-root partners together (R6/R12)`). That pass never
   lets a partner move past the outer edge of their own parents. Ellen is already directly
   under Ray, the right end of her parents, and Marc directly under Florence, the left end
   of his, so neither can move.
2. Rose's family (Rebecca + Joseph's children) sits between two families it connects to:
   Rose married Ray, from Louis + Lillian's family on the left, and her daughter Ellen
   married into Bud + Florence's family on the right. Rose can only take one edge of her
   siblings, so Fannie and Max end up between Ellen's line and Marc's. Space is reserved
   per family, regardless of row, so Bud's family can't use the empty space under Fannie
   and Max even though they are drawn about 25 years higher.

The shape of the problem is the engine, not this one couple:

- **Placement is greedy, plus a growing list of special cases.** Root groups are placed
  one by one, each family reserves its full width, and post-passes nudge things (pull
  partners together, turn couples, sort children to an edge, attach second marriages).
  Each R-fix added a rule; the rules now interact (a fix rejected because it moved a
  family 240px; two rules wanting opposite edges for Rose).
- **A family tree with marriages between lineages is a graph, not a tree.** The engine
  uses a tree-style method and treats every cross-family marriage as an exception, and
  those exceptions are the worst-looking parts of the live tree.
- **The Y axis is birth year, not generation.** Rows don't line up, so the engine can't
  pack row by row. `docs/FutureFeatures/bulk-import-deactivated.md` already floats moving
  to generation rows.
- **The tests measure correctness only.** The fuzz invariants catch overlaps, children
  away from their parents and order-dependence. Nothing scores compactness or partner
  distance, so every test can pass while the tree looks loose.

## Decision

Stop adding placement rules to the current engine. Keep its test harness, and replace the
placement algorithm, in this order:

1. **Measure looks, not just correctness.** (Started on `feat/layout-quality-metrics`,
   see "Step 1 status" below.)
   - Export the live tree into a test fixture, kept out of git because the repo is public.
   - Quality scores rather than pass/fail checks: partner distance, total width, connector
     crossings, connectors running through nodes, connector length, how far each family's
     children sit from under their parents.
   - A gallery page that renders each fixture (the live tree plus the worst generated
     cases) as SVG, so "does it look refined" can be judged in a minute.
2. **Decide: keep the birth-year timeline, or switch to generation rows.** A product call.
   Generation rows make the standard layered layout usable and remove the birth-year
   inference code (`EnforceGenerationConstraints` and friends). Keeping the timeline is
   possible but makes every layout harder.
3. **Prototype a layered layout in a fixed time box.** The standard method for family
   graphs:
   - each marriage becomes a small family node linking two partners to their children,
     so cross-family marriages are ordinary edges, not special cases;
   - each person gets a row (generation);
   - people within a row are ordered to minimize crossings;
   - horizontal positions are solved for together (partners close, children under
     parents, minimum spacing per row), so compactness is an objective rather than a side
     effect of rules.

   Check Microsoft's MSAGL (MIT-licensed C# graph layout with a layered layout) before
   writing this by hand; check how actively it's maintained first. Being C#, it fits
   ADR 001.
4. **Run both engines side by side** behind one interface. Compare them on the scores and
   in the gallery, and switch only when the new one wins on both.

Keep throughout: the fuzz harness (`FamilyTreeLayoutFuzzTests`), the transition pairs
(`FamilyTreeLayoutTransitionTests`) and the cross-tenant matrix. They're what make a
rewrite safe. Most invariants carry over; a few that encode current engine behavior (such
as a partner never leaving their parents' span) may need rethinking.

Don't:

- fix Ellen + Marc with another rule (it would likely work and break something else);
- refactor the 2,300 lines for readability first (a tidier version of the same approach
  has the same limits).

## Step 1 status

Added 2026-10-17 on `feat/layout-quality-metrics`, all in `tests/FamilyTree.Web.Tests/LayoutQuality/`:

- `LayoutQualityMetrics` computes the scores listed above from a `FamilyTreeLayout`.
- `LayoutFixture` loads a family as Person + Relationship rows (JSON) through
  `PersonMapper` and `CoupleHelper`, the same path the site uses.
  `Fixtures/two-bridges.json` is a checked-in reconstruction of the 2026-10-16 screenshot.
  Live exports go in `Fixtures/private/` (gitignored).
- `scripts/export-layout-fixture.sql` exports one family from the database in that format.
- `LayoutGalleryTests.WriteGallery` (skipped unless `FAMILYTREE_LAYOUT_GALLERY=1`) writes
  `artifacts/layout-gallery/index.html`. How to run it is in
  `docs/Testing/layout-quality-gallery.md`, along with the baseline scores.

First finding: on `master` (with PR #63), `two-bridges` has Ellen + Marc 200 apart, but
Ray sits 1000 units away from under his parents, Louis + Lillian, with Rebecca + Joseph's
family between them. Before PR #63 the same fixture had Ellen + Marc 360 apart. Fixing one
gap moved the cost to another family, which is the pattern this ADR is about.

Live export (2026-10-18): with Doug's own person as the anchor, as the site passes it, the
archived engine on `master` (deployed, PR #63 included) reproduces the live screenshot
exactly: Ellen + Marc 680 apart for the reason given under Context, and a sibling of Louis
drawn on top of him. The anchor matters: without it the same tree lays out mirrored, with
Ellen + Marc at 200, so fixtures now carry an optional `anchor`. The prototype (which
ignores the anchor so far) lays the tree out 1400 wide instead of 1900, every couple at
200, worst off-centre 300, no overlaps. Details: `docs/Testing/layout-quality-gallery.md`,
"The live tree".

## Step 2 decision (2026-10-17)

Doug keeps the birth-year timeline. Of the three ways considered to keep it:

1. **Exact timeline, generations used only behind the scenes** (chosen). Y stays the birth
   year. Generation layers decide left-to-right order only, and X is solved so two blocks
   must keep apart only if they share a layer or overlap in height.
2. Generation bands with a birth-year nudge inside each band (fallback if 1 doesn't look
   good).
3. Generation rows spaced by time; individual years shown only as labels.

How generation layers cope with families whose generations don't line up: layers aren't
counted from the top. They're solved from "partners share a layer" and "a child is at least
one layer below each parent", and a family with no recorded parents floats down to just
above its children. Bud + Florence (no parents on the tree) therefore sit one layer above
Marc, whatever depth Ellen's side reaches. A marriage across generations is handled by the
"at least": one side's child sits two layers down. Only a cycle (someone their own ancestor
through a marriage) can't be solved; that cluster's incoming edges are dropped.

## The archived engine (2026-10-17)

`FamilyTreeLayoutEngine` stays in place and stays the production default, but is frozen: no
new placement rules, fixes only if production breaks. Its connector builder and output
records are shared with the new engine. Both implement `IFamilyTreeLayoutEngine`;
`Layout:Engine` picks one (`Legacy`, the default, or `Timeline`). Its tests stay as they are
and keep running.

## Step 3 status: `TimelineLayoutEngine` prototype (2026-10-17)

`src/FamilyTree.Web/Services/TimelineLayoutEngine.cs`, about 650 lines. Generation layers
(partner clusters, longest path, then pulled down toward children, with childless families
placed last), one rigid block per set of partners, DFS order plus barycentre sweeps keeping
the order with the fewest crossings, birth years inferred from relatives, then a two-phase
X solve (layer neighbours only, then also blocks overlapping in height), each phase ending
in a pass that makes every separation constraint hold. Tests:
`TimelineLayoutEngineTests` (exact birth-year Y, every couple at partner spacing,
parentless in-laws float down, children centred, dateless inference, input-order
independence, parent cycles, and no overlaps over 200 generated families).

First comparison (500 generated families, seed 20261010):

| Score | Archived | Prototype |
|---|---|---|
| Families with a couple over 200 apart | 164 | 107 |
| Max partner gap (mean / worst) | 285 / 1690 | 218 / 1200 |
| Crossings (total / families with any) | 792 / 183 | 894 / 202 |
| Lines through nodes (total / families) | 674 / 212 | 672 / 230 |
| Node overlaps (total / families) | 15 / 13 | 0 / 0 |
| Family off-centre, mean of max | 263 | 215 |
| Width, mean | 1403 | 1201 |
| Connector length, mean | 3275 | 2893 |

`two-bridges` (the screenshot reconstruction): width 1620 → 1022, crossings 1 → 0, every
couple at 200, worst family off-centre 1000 → 127.

### Second round (2026-10-18)

- **Anchor:** the anchor's first parent's side goes on the left (the same rule as the
  archived engine), by mirroring the finished order, which keeps every crossing.
- **Orphan siblings** take their sibling's layer and stay beside them in every order tried,
  on the sibling's free side, or the quieter end of a block when the sibling stands between
  two partners. Their marriages then grow outward without moving the sibling's family.
- **Dateless years** are held between parents and children (at least 20 years either side,
  following chains of dateless relatives to the nearest recorded year), and dateless
  partners share one year unless they are also parent and child.
- **Connectors as obstacles, partly:** a family's line from the parents down to their
  children is kept clear of other families.
- **Block turning:** each child pulls their own parents' end of a block, and a partner with
  no other relatives who can't sit beside their spouse stays on the right end.

Scores, 500 generated families: crossings 894 → 683 (archived 792), lines through people
672 → 582 (archived 674), still no overlaps, 107 loose couples. Live tree: 1240 wide
(archived 1900), every couple at 200 (archived: Ellen + Marc 680 apart), no crossings, 4 lines
through people, all dashed sibling links (archived 1), worst off-centre 274 (archived 287).

**Step 4 done:** `TimelineEngineSuiteTests` reruns every fuzz invariant and transition pair
against the prototype. All pass except `Invariant4` on the full domain (a person with three
or more partners; a parent and child who are co-parents), and Kat landing past her uncle Sam.
One test is judged not applicable: the prototype turns a couple so newly linked brothers sit
side by side.

Known gaps, roughly in the order to tackle them:

- **Three or more partners in one block** sit in a line, so two partners who aren't each
  other's spouse can be 400+ apart (the 107 "loose couples"; worst 1600 in random data).
- **Dashed sibling links** (siblings with no shared parent) are straight lines, so one can
  cross a block (Libby and Lillian are sisters, with their husband Louis between them).
  Curving them in the canvas is the likely fix, not placement.
- **Ordering ignores free space:** it minimises crossings only, so a childless uncle isn't
  moved aside to make room for his brother's children (Kat past Sam).
- **Speed** was 41 ms at 100 people, 121 ms at 250, ~500 ms at 500 (archived 9 / 23 / 84 ms,
  Release build) before the second round; not re-measured since.
- **The X solver is coordinate descent**, which can stall when blocks press against each
  other. The VPSC algorithm (merging blocks that touch) is the standard fix if it shows up.
- **An undated person drawn above their dated parent** in messy undated families built one
  save at a time (found 2026-10-25 by the B7 write-path fuzz harness, about 1 session in
  3,000, never on the pinned CI seed). In each case the family's dates can be satisfied
  (parents 12+ years older, partners and linked siblings within 40 years, siblings in one
  generation), so it's placement, not data: e.g. two undated cousins married to each
  other, one drawn on a row above their own mother born 1981. Replay:
  `FAMILYTREE_WRITE_FUZZ_SEED=4 FAMILYTREE_WRITE_FUZZ_ITER=3000` (also seeds 1, 2, 6) on
  `WritePathFuzzTests.CasualUserSessions_...`, which shrinks and prints the session. The
  archived engine also does this on structurally odd data (a parent of one child who is
  the former spouse of that child's sibling), and is frozen, so the harness doesn't hold
  it to child-below-parent.

## Step 5: the common-practice baseline (2026-10-23)

The prototype is hand-written at every stage, so its scores only said it beat the archived
engine. To check it against the standard algorithm, `LayeredBaselineEngine` (tests only,
never shipped) lays the same families out with MSAGL, Microsoft's open-source layered
(Sugiyama) layout, which is the same family of algorithm as dagre and ELK. Partners are one
box, as in the prototype, and node sizes come from the prototype, so only placement differs.
It runs twice: with MSAGL's own generation rows, and with MSAGL's X but the birth-year Y.

500 generated families (seed 20261010):

| Score | Archived | Prototype | Baseline, generations | Baseline, birth years |
|---|---|---|---|---|
| Families with a couple over 200 | 164 | 107 | 107 | 107 |
| Max partner gap (mean / worst) | 285 / 1690 | 220 / 1600 | 218 / 1200 | 218 / 1200 |
| Crossings (total / families) | 792 / 183 | **683 / 168** | 1010 / 201 | 1094 / 229 |
| Lines through nodes (total / families) | 674 / 212 | 582 / 205 | **529 / 209** | 958 / 263 |
| Node overlaps (total) | 15 | **0** | **0** | 33 |
| Family off-centre (mean of max) | 263 | **207** | 219 | 219 |
| Width (mean) | 1403 | **1197** | 1472 | 1472 |
| Connector length (mean) | 3275 | **2780** | 3644 | 3403 |

The live tree (30 people, with the anchor):

| Score | Archived | Prototype | Baseline, generations | Baseline, birth years |
|---|---|---|---|---|
| Width x height | 1900 x 988 | **1240** x 994 | 2045 x 1490 | 2045 x 994 |
| Couples over 200 | 1 | 0 | 0 | 0 |
| Crossings | 1 | **0** | 9 | **0** |
| Lines through nodes | **1** | 4 | 3 | 7 |
| Family off-centre, worst | 287 | 274 | **100** | **100** |
| Connector length | 6727 | **5911** | 9154 | 8283 |

What it shows:

- **The prototype meets the common-practice bar.** It beats the standard algorithm on
  crossings, width, connector length and family centring over the generated families, and
  on the live tree. It is behind on lines through nodes (582 vs 529), most of them the
  dashed sibling links already listed as a gap.
- **The birth-year axis is what standard tools don't handle.** MSAGL's placement with
  birth-year Y has 33 overlaps and nearly twice the lines through nodes, because rows that
  were apart in generations collide once moved to their years. The prototype's second X
  phase (blocks in different layers keep apart only when they overlap in height) is the
  custom step that pays for keeping the timeline; it isn't reinventing something standard.
- **The 107 loose couples are the block model, not placement.** Two different X solvers
  give exactly the same count, because both draw three or more partners in a line. Better
  placement can't fix them; a different way of drawing multi-partner people would.
- **Where the baseline is better:** on the live tree it centres every family within 100
  (the prototype has Rebecca's nephews 274 off-centre). Over random families the prototype
  centres better, so this is one case to look at, not a general weakness.

Limits of the comparison: the baseline ignores the anchor and draws orphan siblings as
separate trees (a Sibling link isn't an edge), which makes it wider on the live tree. MSAGL
minimises crossings between boxes, not between drawn connector lines, and runs on its
default settings.

## Lines on top of each other (found 2026-10-23)

Looking at the live tree side by side, Doug saw relationships that aren't in the data: Ray
appeared to have brothers Morry and Isador. In the prototype, the line from their mother
("Unknown Polish Victim" Eisenberg) ran along Ray's line from Louis + Lillian at the same
height, so the two families read as one. None of the scores caught it; crossings and lines
through people don't count lines lying on top of each other. A new score, "lines on top of
another family's", does, and the ratchet now holds it:

| Engine | Live tree | 500 generated families |
|---|---|---|
| Archived (production) | 0 | 721, in 149 families |
| Prototype | 1 (Ray and the Eisenbergs) | 646 |
| Prototype with bracket-shaped sibling links (not merged) | 1 | 827 |

Consequences: the switch to the prototype waits until this is 0 on the live tree, because a
tree that states wrong relationships is worse than a loose one. This is now the first gap to
close, ahead of the list above. The bracket-shaped sibling links (tried the same day; fewer
lines through people, 582 to 309) also raised this score by 28%, so they weren't merged.

**Fixed on the live tree (2026-10-24).** The cause was the side the orphan sibling took.
"Unknown Polish Victim" Eisenberg has no parents on the tree and is glued beside her sister
Rebecca, on Rebecca's end of the Joseph + Rebecca block. `Orient` turned that block so
Rebecca faced her own parent, Gimpel, who is alone in his row and so always counts as the
middle of it. That put Rebecca, and her sister, on the inner side towards Louis + Lillian,
and the sister's sons ended up past Ray. Nothing in the sweeps turns a block against
`Orient`, so the order with no crossings (sister, Rebecca, Joseph, her sons at the edge) was
never tried. `OrderLayers` now tries each block with a glued orphan sibling the other way
round, re-sorts the rows by their parents, and keeps it if the order crosses less.

| | Before | After |
|---|---|---|
| Live tree: lines on top of another family's | 1 | 0 |
| Live tree: worst family off-centre | 274 | 92 |
| 500 generated: lines on top of another family's | 646 | 641 |
| 500 generated: crossings | 683 | 685 |
| 500 generated: connector length (mean) | 2780 | 2784 |

The turn is judged by crossings in row order, not in the drawn layout, so it helps 7 of the
500 generated families and hurts 4 (one from 10 to 19 crossings). Doug accepted the trade
because it removes a relationship the tree stated wrongly; the two ratchet limits were raised
by hand. Judging each turn after `SolveX` is the follow-up (`docs/TodoList.md`).

## Collapsing ancestors' siblings (decided 2026-10-18)

The live tree showed a conflict no placement can remove. Ray + Rose's daughter Ellen married
Marc, from Bud + Florence's family. Ray's siblings sit on one side of Ray + Rose and Rose's
siblings on the other, so whichever side Bud + Florence take, a set of siblings ends up
between the two sets of parents. A layout then has to give up one of three things:

1. children directly under their parents, letting the couple drift apart (the archived
   engine: Ellen + Marc 680 apart on the live tree);
2. the couple together, letting a child sit off-centre from their parents (the prototype:
   Ellen about 210 to one side of Ray + Rose);
3. drawing everyone at once.

Most genealogy apps take the third way (from general knowledge of these products, not
checked against their current versions). Ancestry's and FamilySearch's default views show a person's direct
ancestors and their children, and you open an ancestor to see their siblings. MyHeritage
and Geni draw a wider tree but let branches collapse.

Doug's call: collapsing older generations is the least-bad approach. The plan is that
ancestors' siblings (Fannie and Max beside Rose, William beside Ray) collapse by default
into a small "+2" marker beside the ancestor that opens on click. Until that's built, the
prototype uses option 2. The cost is losing the at-a-glance whole-family view the site
draws today. Not started; see `docs/TodoList.md`, "Layout engine direction".

## Trying the prototype on live data (2026-10-24)

The live tree finds problems generated families don't, but switching `Layout__Engine` would
show the prototype, with its known open bugs, to the whole family. So the engine is now
picked per viewer: `LayoutEngineSelector` (scoped) holds a list of named engines, each
marked `SuperUserOnly` or not, and `SelectedLayoutEngine` hands the canvas and SVG export
whichever one the viewer selected. Everyone starts on the site default; the super-user gets
a picker in the toolbar and sees the engine's name there while off the default, so a
screenshot says which engine drew it. The intended loop: fix on a branch, check the live
fixture in the gallery, merge and deploy (invisible to the family), then look on the live
site and bring findings back as fixtures or tests.

Built to grow into a choice for every viewer: clearing an engine's `SuperUserOnly` shows the
picker to everyone. Not done yet: a mobile picker (the toolbar is a mini pill there), and
remembering the choice per account rather than per browser.

## Sibling links as bars (2026-10-24)

On the live tree, through the picker, Doug found the old relatives around Louis unreadable:
his ended marriage to Lillian, Lillian and Libby's sister link and his own links to Tilly
and David were all grey dashed lines, the straight sibling links ran through people, and
Ray and William didn't read as half-brothers. Two changes:

1. **Line styles (both engines, every viewer, PR #72).** An ended marriage has long dashes
   and a 💔; a sibling link is light grey dots. Ray then visibly hangs from a marriage.
2. **Routing (prototype, PR #73).** Each set of siblings with no shared parent hangs from
   one bar over them, drawn as a chain left to right. A set's route is chosen first so no
   piece lies along another line within 10 (the merged-lines score uses 3, which left two
   bars 7 apart, still a double line), then by people passed through, crossings and length;
   a straight line stays when nothing is in its way (Rebecca and her sister). Where another
   line crosses a bar, the bar breaks (a line jump): Louis sits between the two sisters and
   his own siblings are beyond Libby, so one crossing is unavoidable, and without the break
   Louis read as hanging from the sisters' bar. The score still counts a jump as a crossing.

| | Before | After |
|---|---|---|
| Live: lines through people | 4 | 0 |
| Generated: lines through people | 579 | 405 |
| Generated: lines on top of another family's | 641 | 628 |
| Generated: crossings | 685 | 697 |
| Live: crossings | 0 | 1 (the Louis jump) |

The first bracket attempt (2026-10-23) raised merged lines to 827 because it never checked
for lying along a line and drew every recorded pair (Louis to Tilly and Louis to David) as
its own bracket. Doug accepted the crossings: lines through people and lines on top of each
other state relationships that aren't there, crossings only make a tree busier.

## Lines through names (2026-10-25)

On the live tree (Doug's screenshot, prototype) lines ran through people's names: a couple
line runs along the bottom of the lower partner's circle, so when partners were born a few
years apart it cut through the higher partner's name (Joseph, Louis, Marc, Stephanie,
Lauren), and a single parent's stem started at their circle, through their own name (David,
Gimpel). The scores counted lines through circles, not names, so the ratchet missed it.

Added a score, lines through names (`LayoutQualityMetrics.LabelBox`), and changed the
prototype's drawing only (`BuildConnectors(clearLabels: true)`; the archived engine draws as
before): a higher partner whose name the line would cut gets it at the bottom of their own
circle, stepping down 50 to the side of the name (`CoupleArc.StepX`), and a single parent's
stem starts 38 below their circle. A line that passes below the name is left as it was.

| | Before | After |
|---|---|---|
| Live: lines through names | 10 | 0 |
| Generated: lines through names | 2072 | 233 |
| Generated: crossings | 697 | 659 |
| Generated: lines on top of another family's | 628 | 683 |
| Live: crossings, lines on top of each other | 1, 0 | 1, 0 |

The merged lines are mostly a person with two marriages on the same side on a crowded
generated row: both lines leave them along the same short stub. Rejected on the generated
families: every couple line at circle height, rim to rim (crowded rows ran it through the
circles between partners: crossings 895, merged 931); the step at the midpoint (partners far
apart often have someone there: merged 876); and, for a line passing below the name, rising
to just under it rather than stopping short (merged 864). Still open: that line stops short
of the higher partner when their years are far apart.

## Adding a child reorders the tree (found 2026-10-28)

Doug asked how adding William Small's daughter, and then a third son of Louis and Libby,
would look. A trial on a copy of the live export (local only, `Fixtures/private/`) showed
the prototype rearranging almost the whole tree: adding the daughter moved 28 of 30 people,
swapped 12 neighbours on their rows, and put her 440 px from William (crossings 1 to 5).
The archived engine moved nobody.

Cause, in `AssignLayers`: only childless people were left out of the bottom-up pull that
lowers parents to just above their children. William with a childless daughter wasn't
childless any more, so his level stayed counted from the top, and Louis's family was pulled
down only to his row instead of Ray's. Louis jumped a generation and every row reordered.

Fix (branch `fix/timeline-new-child-reorders-tree`, uncommitted as of 2026-10-31): the
exclusion now covers a branch that hangs from one family (`hanging`: every child hangs too,
and the person has a single kept parent link), placed below its parents the way a childless
person was (`PlaceHanging`). A branch with parents on both sides (Marc and Ellen) still
takes its level from both; a first version without the single-parent condition broke
`ParentlessInLaws_FloatDownToJustAboveTheirChild` and
`OrphanSiblingsChildren_DoNotShareALineWithTheNextFamily`. Test:
`FamilyTreeLayoutTransitionTests.ChildlessHalfBrotherGainsAChild_NobodyIsRearranged` (the
live shape with made-up surnames; fails on the old code in both ID orders, passes under
both engines). Live copy after the fix: no row swaps, width unchanged at 1240, crossings 1
to 2, the daughter's father's line shifts about 107 px.

Ratchet: generated lines through names 233 to 240 (worse); crossings 659 to 642, lines
through nodes 403 to 400, merged lines 683 to 680, width and connector length slightly
better. Awaiting Doug's decision to loosen that one limit by hand.

Still open: adding the third son after the daughter still moves all 31 people. It isn't the
orientation mirror (judging it by the anchor's two parents changed nothing and was
reverted). The row-ordering search finds a different arrangement with fewer crossings (2 to
1) and takes it. A layout recomputed from scratch on every edit can't prevent that on its
own; the options are keeping the previous order as a preference (stability-aware ordering)
or accepting it. `docs/TodoList.md`.

Looked at again 2026-11-15: the anchor's parents (Ellen and Marc) and their two families stay
where they were. What turns is the generations above them: Louis's three-person block
flips (Libby and her sons to the left, Lillian towards Ray) and Isador and Morry move to the
other edge. It is not the final mirror: the old "lean" sum and a rule judged by the anchor's
two parents gave the same answer at every stage, so that change was tried and dropped. A
threshold ("move away from the start only if it saves N crossings") doesn't work either: the
depth-first start order has 21 to 28 crossings on the search's own count against about 8 for
the result, so it isn't a stable order to hold on to. The options left are remembering each
family's last order (stored, used as the starting order) or accepting the reorder.

## Family rules for a v3 (2026-12-17)

Doug compared the three layouts on the live tree (48 people) and wrote down what he saw.
`TimelineLayoutEngine` (and the frozen v2, which draws the same on his data) puts Ida between
Ray and his half-brothers William and Morton, and Mitchell and Bruce between sisters Sarah
and Ellen; the archived engine keeps those families together but draws a ~500 px line from
Ray to William. Both put a sibling's spouse between siblings (Michael between Eliza and
Jillian, Omar between Lauren and Douglas). `FamilyRuleMetrics` (tests only) now counts these
so a v3 can be judged on them, as scores beside the picture and not as pass/fail:

1. **Strangers between siblings**: someone outside the group, not a sibling's partner, whose
   X lies between the first and last child of one parent on those children's rows.
2. **Spouses between siblings**: the same, but a partner of one of the siblings.
3. **Widest half-sibling gap**: the largest X distance between two people who share one
   parent but not both (Ray and William).

The groups are every child of one parent, so half-siblings count. Where the rules clash the
priority is: siblings stay in one unbroken group, partners stay near each other, half-siblings
stay close, a spouse is not placed between siblings, overall width last. A sibling group with
three or more married members cannot keep every spouse outside (only the two ends have a free
side): the made-up `vanilla-four-generations` family has three such sets and every engine,
archived included, puts a spouse between. So rule 2 is scored, never a hard failure.

Eight made-up families (`Fixtures/rules-*.json`, no real data) cover the cases: three siblings
with one or all married, four siblings with two married, eight siblings, a man with two marriages
(children in both, or in one), both parents bringing a child from an earlier marriage, and
cousins marrying across two families. First scores: three siblings with only the middle one
married puts the spouse between siblings under every engine, though a layout could avoid it by
moving the married sibling to an end; that is the first thing a v3 should fix. Cousins marrying
across families scores 3 on the archived engine and 0 on the timeline engine.

## Judging the drawing itself (2026-12-18)

Seen on the live tree under v3: a husband looked like his wife's brother. The "keep siblings
together" pass had moved another couple in between her parents and her; her family's line then
stretched across his family, and the two families' child bars, at the same height, ran along
each other. 8 crossings, against 2 in v2. The engine couldn't notice: it chose between
arrangements by counting crossings of imaginary straight parent-child lines, then moved people
without counting again.

What changed in `TimelineLayoutEngine`:

- **It scores what it would draw** (`DrawingJudge`): real line positions, and crossings, lines on
  top of each other, lines through people and names, outsiders and spouses between siblings,
  half-sibling distance, off-centre families, length and width. Weights are in the code.
- **It searches** (`OrderLayers`): the old sweeps, with and without the sibling pass, are only
  starting points. Then it turns couples and moves blocks one at a time, re-sorting the rows
  above or below to follow, and keeps a change only if the drawing scores better.
- **Child bars choose their height** (`BarRouter`), clear of other families' bars and with the
  fewest crossings, instead of always 18 above the highest child.
- **Small kinks are closed** (`Straighten`) where there is room.
- **Couple lines reach both partners** (`AttachCoupleLines`). With partners far apart in age the
  line stopped in mid-air under the older one, unless attaching it would tangle other lines.
- **Rounded corners** (`ConnectorPaths`, `FamilyTreeLayout.SoftCorners`), only for this engine.
- **The arrangement is remembered and ignores focus.** The canvas asks for a layout on every
  render and the search is the slow part, so the result is kept by a hash of the family's data.

| 500 generated families | v2 | v3 as cut | now |
|---|---|---|---|
| crossings | 642 | 643 | 600 |
| lines on top of each other | 680 | 697 | 475 |
| lines through people | 400 | 396 | 180 |
| lines through names | 240 | 238 | 187 |
| strangers between siblings | 558 | 519 | 338 |

Live tree: crossings 8 to 1, nobody's spouse between siblings (was 1), widest half-sibling gap
440 to 240. The one crossing left is between two sibling links.

Tried and dropped: raising only the narrower of two overlapping bars (crossings 768), and always
attaching couple lines (crossings 797, merged lines 669).

Known gaps: someone with three or more partners still has one couple line running along another;
a child of two people not recorded as a couple gets two lines that meet above them.

## Drawing what was scored (2026-12-25, v5)

Seen on the live tree under v4 the day six people were added: lines crossing all over the middle.
The search had scored its arrangement at 2 crossings, but 9 were drawn. How many depended on who was
focused: 1 to 8 on the same 60 people. Three steps after the search didn't use what it had scored:

- **Bar heights** were chosen again with the real circle sizes, which depend on focus. A bar's
  usual place moved by 5, and that could swap which of two bars went on top. This was the whole of the
  live fault: fixing it alone takes that tree from 8 crossings to 1.
- **Spacing** was solved again with those sizes, so blocks could collide that hadn't in the search.
- **Mirroring** (the anchor's side on the left) reversed the rows and solved again, but the solver
  isn't symmetrical, so the mirror image was a different drawing.

Now everything but the circles themselves uses one size, and finished positions are mirrored. So
clicking someone moves nobody and no line, and two relatives see the same tree or its mirror image
(`DrawnAsScoredTests`; both fail on v4).

**Both starting orders are now improved**, not only the better one, since single moves can't always
get from one to the other. The second must win by 50 (`ClearlyBetter`): without that, adding one
child flipped a tree between two arrangements about as good
(`ChildlessHalfBrotherGainsAChild_NobodyIsRearranged`).

| | v4 | v5 |
|---|---|---|
| Live tree, crossings (over all 60 people as focus) | 1 to 8 | 1 |
| Live tree with each person left out in turn, mean crossings (measured just before the final tuning) | 5.1 | 1.2 |
| Live tree, worst family off-centre | 780 | 399 |
| 500 generated families, crossings | 600 | 573 |
| lines through people / names | 180 / 187 | 171 / 185 |

Cost: the search takes about twice as long, once per change to the family (Release build, 60 people:
about 0.2 s to 0.6 s warm, 1.4 s to 2.0 s in a fresh process). After that the arrangement is remembered.

Ratchet limits loosened by hand: v4's scores were for a drawing the search hadn't chosen, so some
fixtures came out better by luck. `extreme` has 5 crossings (was 2) but 5 merged lines (8), 2 lines
through people (3) and its worst family 600 off-centre (920); `realistic-ego-centred` has a family
254 off-centre (155). Most of the rest is bars sitting 5 higher.

Tried and dropped: shuffled starting orders (4 to 10 times the time, no fewer crossings on the live
tree) and moving whole branches at once (a 1% better score on the generated families, nothing on the live tree).

## Large trees (2026-12-27, v6)

A relative's document joined to the live tree makes 150 people, and v5 fell apart on it: its search
gives up after 1,500 drawings per starting order, long before it runs out of improvements. Moving one
couple at a time also can't bring two families past each other, since every step on the way scores worse.

Above 80 people (`LargeTree`) `OrderLayers` now runs a second search, `Rearrange`, from v5's result.
Most of its moves lift out a whole branch (everyone reached through one link that splits the tree) and
set it down beside another branch, elsewhere, or turned round. A slightly worse drawing is sometimes
kept, less and less often, over 4 rounds of 4,000 drawings. The best one replaces v5's only if it scores
at least 5% better. The random numbers have a fixed seed and the length is counted in drawings, not
seconds, so the same family always gets the same tree. At 80 people and under nothing changes:
checked on all 16 fixtures and live exports of that size with 12 or more people.

| | v5 | moving branches |
|---|---|---|
| Real tree joined with the document, 150 people: crossings | 8 | 5 |
| lines through people / names | 2 / 5 | 1 / 4 |
| strangers between siblings | 9 | 0 |
| `large-three-families` (made up, 156): crossings / names / strangers | 5 / 4 / 4 | 1 / 1 / 0 |
| Made up, 204 people: crossings / through people / names / strangers | 23 / 6 / 8 / 31 | 1 / 0 / 1 / 2 |
| Made up, 258 people | 33 / 19 / 13 / 37 | 11 / 0 / 2 / 7 |

One score is worse on the real tree: 1 line lies along another family's (v5: 0).

The solver, bar router and judge were made faster without changing any drawing (family centres
remembered, implied spacing rules skipped, lines sorted, a drawing dropped once it is sure to be worse).

Cost: with several runs going at once on a laptop, 150 people took about 16 s against 4 s, and 258 took
39 s against 12 s, once per change to the family. The live server is slower, and `LayoutGate` makes a
visitor wait for a search in progress. **Solve that before the family is switched to v6**, for example by
showing the previous drawing until the new one is ready.

Tried and dropped: unfolding the tree outwards from each couple as another starting order (scored far
worse to begin with and ended about the same), one long round instead of four, and a last pass of
single moves (under 1%).

## Looking for a better drawing overnight (2026-12-27)

A long search finds more than a visitor can wait for, so `LayoutImprover` runs it in the background:

- **When:** between 1 and 5 am Central (`Layout:NightStart`, `Layout:NightEnd`) if the tree has changed
  and nobody has touched the site for 15 minutes; it pauses if someone comes back. For about a minute
  and a half of work, at half speed, soon after five people have been added, so whoever added them may
  see the result, or when the super-user asks (Admin, Dashboard). It never polls the database.
- **What:** `TimelineLayoutEngine.FindBetter` starts from what people see now, in runs of 30 rounds (six
  before the search by parts, below), then afresh. A result counts only if it scores 5% better **and has no more tangled lines** (crossings, merged
  lines, lines through people or names): on the real 69-person tree one scored 6% better with 3 crossings
  instead of 1.
- **Then:** it is saved (`SavedLayouts`, places by person id, no names, the newest ten per tree) and offered
  in a dialog, once per browser. Saying yes adds an "Improved" choice to the layout picker and selects it.
- **Afterwards:** `ComputeKept` draws the chosen one without searching. People added later are fitted in
  beside their relatives and everyone else keeps their order.

Only the super-user is asked until `Layout:OfferBetter` is `Everyone`.

Measured from v5's drawing, 45 s per run, two runs each: 69 people 4783 to 4131 and 4765; 77 people 4801 to
4767 both times, so nothing would be offered; 150 people 19042 to 9744 and 10034 (crossings 8 to 3 and 4).

## Arranging a family a part at a time (2026-12-27, v6)

Asked for: fewer crossings, and children nearer to below their parents. Changing weights alone, longer runs
and more fresh starts all ended at about the same drawings, because moving branches changes a whole tree a little at a
time and never gets the big things right, such as which family stands left of which. So the search changed:

- **Parts.** Cut the family at one of the links that split it most evenly, arrange each part on its own
  (cutting it again above 45 people), then join the two either way round at whatever distance draws best.
- **Combining.** Keep the best eight different drawings and set a branch from one into another.
- **New moves:** two branches change places, a branch swings over to the other side of where it joins the
  rest, slides a little, or goes beside another branch of the same couple.
- **A glance first.** A rough solve, for a fifth of the time, throws out most changes before the full one.
- **An orphan sibling may stand on either side** of their sibling. The fixed side ruled out good drawings.
- **New weights** (`DrawingJudge.Closer`): a line through somebody or their name always costs more than a
  crossing, and a child costs more the further they are beyond 150 from under their parents.
- **Two faults that weren't counted:** a line just under a name (circles are drawn smaller than they are
  scored), and a crossing hidden in the small kink of an only child's line.

Where it runs: in the background search for every tree, and while a visitor waits only above 80 people and
only if the branch-moving search's drawing still has more than 3 faults (crossings, merged lines, lines through people or names).
Otherwise `ComputeLayout` is exactly as before: the same drawing for all 16 fixtures, so no ratchet limit moved.

Measured on a laptop. "Children" is how far a child stands from the line down from their parents, on average;
strangers are people standing between brothers and sisters.

| | crossings | through people / names | children | strangers | width | time |
|---|---|---|---|---|---|---|
| Real tree, 77 people: v5, and moving branches | 3 | 0 / 0 | 152 | 3 | 3428 | 2 s |
| v6 background search (4 of 4 runs) | 3 | 0 / 0 | 121 | 1 | 3566 | 31 s to 2.5 min |
| Joined with the document, 150 people: v5 | 8 | 2 / 5 | 339 | 9 | 6274 | 5 s |
| Moving branches only | 5 | 1 / 4 | 310 | 0 | 6360 | 15 s |
| v6 while waiting | 4 | 0 / 0 | 233 | 10 | 7249 | 25 s |
| v6 soon after an import, two runs | 6 and 3 | 0 / 0 | 241 and 245 | 10 and 8 | 7089 and 6931 | 1.5 min |
| v6 at night, two runs | 4 and 3 | 0 / 0 | 217 and 239 | 8 and 3 | 6917 and 7120 | 6 min |

What it costs: at 150 people the tree is about 10% wider, more strangers stand between siblings than when only branches move,
and whoever waits for the first drawing waits longer. The live server is slower than the laptop.

The 77-person tree can be drawn with 2 crossings, but then one child stands 1,150 from under her parents and
7 strangers stand between siblings, so the weights prefer 3. Drawing every large tree with the new search
was tried too: `large-three-families` came out with nearer children (about 155 against 218) but 6 strangers
between siblings and 23 wider than its ratchet limit, so the branch-moving drawing stays wherever it is already clean.

Tried and dropped: keeping every branch strictly together in one stretch (worse), a more exact solver (no
difference), and one long, hotter run (worse than many short ones).

### Children under their parents (2026-12-27, branch `feat/children-below-parents`)

Asked by the user after seeing v6 on the live tree: two daughters stood half a screen to the right of their
parents, and three brothers' children crossed each other. All of this is in `TimelineLayoutEngine` only.

- **Standing between brothers and sisters costs nothing in the background search** (`Closer`, was 800 a person).
  A couple has two sides. When his brothers, her family and a daughter's in-laws all want to be beside them, somebody
  has to stand between somebody, and the old cost pushed the daughters away from their parents instead.
- **`Regroup`:** the search sets the families round one crowded couple side by side in many orders, improves
  the best six different orders a little, and carries on with the best one it doesn't have yet. Without it, full searches kept ending
  on the same second-best drawing.
- **Sibling links go over people.** A raised bar was counted as lying on the sibling's own line up to
  their parents, so a straight dotted line through other people's circles won. It now also avoids names.
- **A crossing that wasn't counted:** circles are drawn up to 5 smaller than scored, so a couple's line down
  starts a little higher than the search thought (`DrawnSmaller`).

Measured on a laptop, on the code as committed:

| | crossings | through people / names | children |
|---|---|---|---|
| Real tree, 77 people: v5, also the first drawing | 3 | 0 / 0 | 152 |
| Background search at night (3 of 3 runs) | 2 | 0 / 0 | 106 to 114 |
| Background search soon after an import, two runs | 3 and 2 | 0 / 0 | 101 and 117 |
| Joined with the document, 150 people: v5 | 8 | 2 / 5 | 339 |
| First drawing, while waiting (busy laptop, 74 s) | 4 | 0 / 0 | 234 |
| Background search at night, one run | 3 | 0 / 0 | 229 |

Three trees of about 178 were also made by adding 100 invented people, about 42 of them without a birth date, with single
parents, second marriages, siblings with unknown parents and people linked to nobody. In 100 seconds each: 10, 11 and 14
crossings (v5: 22, 29 and 26), 2 to 4 lines through people (v5: 5 to 25) and 0 to 3 through names (v5: 5 to 14). The 150 with 100 invented people
added (252), 200 seconds, two runs the same: 13 crossings (v5: 40), 3 through people (20), 1 through names (18), 2 merged lines (2).

What it costs on the 500 generated families, which are drawn without the background search: crossings 573 to 612, merged
lines 469 to 475 and mean line length 2498 to 2544, against lines through people 171 to 114 and through names 185 to 171.
That is the sibling links going round people instead of through them.

### Older lines may be long (2026-12-28, branch `feat/fewer-crossings-closer-children`, v8)

The user looked at an offered "better" layout: lines still crossed and one daughter stood about 850 from under her
parents. The judge already preferred a drawing with 2 crossings and her close by (10,555 against 11,969). The
short search by day hardly ever found it: 1 run of 12 in 40 seconds.

- **Why it got stuck:** `Regroup` tried the right order of the families, then tidied it with steps free to swap whole
  families, which slid back to the order it already had. Each order is now tidied without changing the order
  (`Standing`), and then compared. More of the rounds regroup (65 of 100, was 30), mostly round the most crowded couple.
  Tried and dropped: keeping only a few drawings of each order in the pool, more orders with shorter tidying, and
  preferring orders not yet in the pool. None did better.
- **Something has to be long** where three large families meet at one couple. The user's idea: let it be the lines
  farther back. Distance from parents costs full price up to 50 years above the youngest person and a fifth from
  100 years on (`CostOfDistance`). It goes by age, not by who is in focus, or a click would move everyone.

| Real tree, 77 people, 35 to 45 seconds | runs with 2 crossings (others 3) | the daughter from under her parents |
|---|---|---|
| v7 | 1 of 12 | about 850 in the rest |
| tidying within each order | 7 of 12, then 9 of 12 on new seeds | 280 to 400 when found, else about 850 |
| and older lines at a fifth of the cost | 8 of 8 | 190 to 320 |

The price: her mother now stands about 1,100 from under her own parents. On the 150 people the result is the same
as before (3.7 crossings on average, six runs each). No public test shows the search getting stuck: made-up families of the same shape were
solved by v7 too, and the real one can't go in the repository. Two crossings may not be the fewest possible.

### The last crossing (2026-12-28, branch `feat/lines-that-explain-themselves`)

After v8 the real tree (77 people) has one solid crossing, plus one among the dotted sibling links. Can they be
searched away? With a crossing made ten times dearer, 8 of 8 searches still ended with the same two. That is strong
evidence, not proof: three large families meet at one couple, so one line has to pass another.

| Tried on the real tree | solid / dotted crossings | the price |
|---|---|---|
| v8 | 1 / 1 | none |
| Cut the grandmother's line to her parents, with a tag at each end | 0 / 0 | the tree falls into groups of 36 and 40; the user found it too separate |
| Fold the children of the grandfather's two half-brothers | 0 / 1 | 6 people hidden, and never the viewer's own branch, so relatives would see different trees |
| Fold other branches (only one of the two, or two on the other side) | no gain | |

Chosen: keep v8 and make the crossing harmless. The level line hops over the upright one (`LineCrossings`), with a note on hover or tap naming the two families, a long
line whose children are 50 or more years above the youngest person is drawn fainter, and tapping someone lights their close family's
lines (`FamilyLight`). All of it is drawn from the finished layout, so nobody moves, no score changes and one
arrangement still serves everyone. The archived engine's square lines get no hops.

## Consequences

- The scores give a baseline to beat. Since 2026-10-23 they are also a ratchet for the
  prototype: `LayoutRatchetTests` fails if any of `TimelineLayoutEngine`'s scores (500
  generated families and every fixture) is worse than its limit in
  `tests/FamilyTree.Web.Tests/LayoutQuality/ratchet.json`. Improvements are tightened with
  `FAMILYTREE_RATCHET_UPDATE=1`, which never loosens; loosening a limit is a hand edit with
  the reason in the commit message. Checked by widening the prototype's node spacing
  (120 to 130): 13 scores failed, while crossings and lines through nodes improved, the
  trade-off this is meant to surface. The archived engine isn't ratcheted; it's frozen.
- The live fixture never enters git. Anyone else working on layout needs their own export.
- Steps 3 and 4 are a real rewrite of placement. The connector-building code and the
  `FamilyTreeLayout` output records can likely stay as they are, so `FamilyTreeCanvas`
  doesn't change.

## Folding branches (2026-12-29)

Hiding a few descendants removes crossings the search can't. It is done above the engines: `BranchFolds` trims the
people and couples before `ComputeLayout`, so no engine or score changes. A branch is at most 12 people, never
holds anyone close to the viewer (ancestors, descendants, parents, partners, brothers and sisters) and nobody
tied to a family that stays. Single branches of the 14 smallest are tried first, then pairs, since two branches can help only
together. The signed-in person decides, not the focus, so a click moves nobody; asking for someone folded away
opens their branch. An answer that arrives after the page is showing waits for the next visit. Only layouts with
`SoftCorners` are folded (not the archived one). Cutting a line instead was rejected as "too separate".
Each person's choice is saved (`SavedFolds`, ids only), keyed by a hash of the tree, the layout and the build,
so it is worked out again only when one of those changes. A "Show everyone" switch opens all branches and is
remembered per browser. Accepted downside (asked 2026-12-29): two relatives may see people in different places.

## Showing close family only: the hourglass prototype (2026-12-30)

Every step above searched for a better way to fit everyone on one sheet. `HourglassLayoutEngine` instead decides
who to show. The user's rules, most important first: the direct line is clearest; no crossings in the default
view; close family always shows; each spouse stands on the side of their own children; everyone else waits behind
a count; nothing moves unless asked.

`CloseFamily` picks the people: ancestors, descendants, partners, brothers and sisters with their families, aunts
and uncles with their partners, and first cousins. Nothing is searched. One left-to-right order is read off the
family (first parent's side, the viewer's generation, second parent's side; everyone's brothers and sisters and
other marriages on the outside), then partners move as one block towards the middle of their children (over the
child the viewer descends from, higher up) as far as that order allows. Two heights: by birth year, or in even rows.

`HourglassLayoutTests` draws every fixture as seen by every person in it: everyone close is drawn, nobody on top
of another, a few tens of milliseconds a view (up to about 160). Still open: crossings remain where people married twice
or relatives married, and by birth year more often than in rows; lines through people or names in crowded
families. Opening every branch crosses more lines than the searched layouts do, so this suits looking at a few
branches, not everyone.

Chosen the same day: even rows. The canvas offers it as "Close family (trial)" (super-user; `Layout:Hourglass=Everyone`
for all). A "+N" opens one step round a person (parents, partners, children, brothers and sisters) and is saved for
that viewer. Only one of two parents can have relatives on the outside, so the side opened first keeps that place.
It
doesn't go through `LayoutGate`: it searches nothing and shares nothing, and would only wait behind searches.

What is open is limited instead of optimized (2027-01-01). Opened freely, wrong guesses piled up (59 crossings with
everyone open in one view), and arranging that well means searching again. So: (1) one branch stays open, meaning
the steps that led to it, plus what was opened round their brothers and sisters (`CloseFamily.Open`); (2) "Show me on
the tree" draws only the line and both parents of everyone on it, whatever was open; (3) "Focus tree here" draws
that person's own close family, with "Back to me", and what is opened there isn't saved. Tapping someone moves
nobody. Pressing "+N" at random then gave at most 2 crossings on the 77-person tree, and lines to people at most 1
(`HourglassLayoutTests.ReachingSomeoneHidden_...`, four viewers a family).
