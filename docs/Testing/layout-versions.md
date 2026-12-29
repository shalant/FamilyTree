# Timeline layout engine versions

Added 2026-10-25. `TimelineLayoutEngine` (the ADR 004 prototype) changes often, and a later
version can be worse than an earlier one in ways the scores miss. So each version that's worth
keeping is cut: it gets a number, a git tag, and a row in the history below. The best version
so far also stays live in the app as a frozen copy, so it can be compared with the newest code
on the real tree.

## What's live

The super-user's layout picker (toolbar, desktop) offers three engines. Everyone else sees
only the site default (`Layout:Engine`, archived unless set).

| Option | Key | Code |
|---|---|---|
| Current layout | `Legacy` | `FamilyTreeLayoutEngine`, archived, what the family sees |
| Best so far (vN) | `TimelineBest` | `BestTimelineLayoutEngine`, a frozen copy of the best version cut so far |
| Newest: vN (date) | `Timeline` | `TimelineLayoutEngine`, the current code: the last cut, labelled with its number and the day it was cut (`VersionDate`, set by the script's `-Date`, default today), plus anything changed since |

Only these three stay as live code; every other version lives in its git tag. Keeping more
live costs a build and both test suites per engine for little gain.

`BestTimelineLayoutEngine.cs` is never edited by hand; the script replaces it whole. It still
calls shared code that isn't frozen (`FamilyTreeLayoutEngine`'s connector builder and output
records), so change that code only by adding parameters, as `clearLabels` did, or the best
version's drawing changes with it.

## Cutting a version

On a feature branch, once a round of layout work is done:

1. Run the ratchet and the gallery, and look at the new drawings (`layout-quality-gallery.md`).
2. Cut it. PowerShell, from the repo root:
   ```
   ./scripts/cut-layout-version.ps1 -Version v2          # a new version
   ./scripts/cut-layout-version.ps1 -Version v2 -Best    # a new version that beats the best so far
   ```
   It sets `TimelineLayoutEngine.Version`, and with `-Best` copies the engine over
   `BestTimelineLayoutEngine.cs`.
3. Print the history rows and paste the newest one into the table below, filling in the date
   and what changed:
   ```
   dotnet test tests/FamilyTree.Web.Tests --filter "FullyQualifiedName~LayoutVersionHistory" --logger "console;verbosity=detailed"
   ```
   Say in "Better by eye" what this version does better or worse than the best, scores aside.
4. Run the full suite, open the PR. After it's merged, tag the merge commit:
   `git tag layout-v2 <merge sha>` and `git push origin layout-v2`.

To look at an old version: `git worktree add ../ft-v2 layout-v2`, then run the gallery there.
To make an old version the best again, check out its `TimelineLayoutEngine.cs` from the tag
into a branch (`git checkout layout-v2 -- src/FamilyTree.Web/Services/TimelineLayoutEngine.cs`),
run the script with `-Best` and that version's number, then restore the newest code
(`git checkout HEAD -- src/FamilyTree.Web/Services/TimelineLayoutEngine.cs`) and check
`TimelineLayoutEngine.Version` is unchanged.

"Best" is a judgement: scores plus the drawings. The ratchet still only lets the newest code's
scores get better (`ratchet.json`), so a version that wins by eye but loses a score needs a
hand-loosened limit with the reason in the commit message.

## History

Scores are lower-is-better. "Generated" is the 500 fuzz families (seed 20261010): families
with a couple over 200 apart, total crossings, lines through nodes, lines through names, lines
on top of another family's, mean worst family off-centre, mean width. "Fixtures" is the sum
over the checked-in fixtures (the six neutral families plus `two-bridges`): crossings, lines
through nodes or names, overlaps, couples over 200, worst family off-centre.

| Version | Date | Change | Gen: loose | Gen: crossings | Gen: thru nodes | Gen: thru names | Gen: merged | Gen: off-centre | Gen: width | Fix: crossings | Fix: thru lines | Fix: overlaps | Fix: loose | Fix: off-centre | Better by eye |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| v1 | 2026-10-25 | First cut: the prototype as of PR #75 (lines kept out of names), scored on the neutral families in PR #78 | 107 | 659 | 403 | 233 | 683 | 205 | 1197 | 13 | 11 | 0 | 4 | 3815 | Baseline. Weak on many partners, three parents, two families joined twice (`layout-quality-gallery.md`, "Neutral test families") |
| v2 | 2026-11-15 | The #92 fix (a childless person gaining a child no longer reorders the tree): `AssignLayers` places a branch hanging from one family below its parents | 107 | 642 | 400 | 240 | 680 | 205 | 1196 | 13 | 11 | 0 | 4 | 3815 | On a private copy of the live tree, adding William's daughter moves 19 of 30 people with no row swaps (v1: 28 moved, 12 swaps, daughter 440px from her father). Lines through names 233 to 240, accepted for #92. Still reorders when Louis and Libby gain a third son (ADR 004, "Adding a child reorders the tree"). Made the family's layout (`Layout__Engine=TimelineBest`) on 2026-11-15 |
| v3 (17-dec-26) | 2026-12-17 | Family rules: a `Gather` pass in `OrderLayers` moves anyone standing between a parent's children to just outside the group (`FamilyRuleMetrics`, ADR 004 "Family rules for a v3"). Not cut with `-Best`, so v2 stays the frozen best | 107 | 643 | 396 | 238 | 697 | 211 | 1195 | 13 | 11 | 0 | 4 | 4095 | On Doug's real tree (48 people, 2026-12-17): strangers between siblings 3 to 1, spouses between siblings 2 to 0, widest half-sibling gap 360 to 240 (the archived engine: 5, 1, 1200). Ida no longer sits between Ray and his half-brothers, Mitchell and Bruce no longer between Sarah and Ellen, Omar no longer between Lauren and Douglas. Costs on the 500 generated families, accepted 2026-12-17 with the ratchet loosened by hand: crossings 642 to 643, lines on top of another's 680 to 697, mean worst family off-centre 205 to 211, mean connector length 2648 to 2655 (and 7808 to 7850 on `realistic-two-families`); lines through nodes 400 to 396, through names 240 to 238 and mean width 1196 to 1195 improved. On the same families spouses between siblings rose 226 to 247, which the next stage (married siblings to the group's ends) targets. Fixture columns are over 15 fixtures, the eight `rules-*` ones added the same day, so v2's fixture off-centre reads 4095 here, not 3815 |
| v4 | 2026-12-18 | The engine scores its own finished drawing and searches for the best one (`DrawingJudge`); child bars pick their own height, couple lines reach both partners, rounded corners, arrangement cached and independent of focus (ADR 004, "Judging the drawing itself", PR #157). Made the frozen best 2026-12-19, replacing v2 | 107 | 600 | 180 | 187 | 475 | 186 | 1181 | 3 | 6 | 0 | 4 | 2131 | On Doug's real tree: crossings 8 (v3) to 1 (v2: 2), and a husband no longer reads as his wife's brother. About 13% wider than v2 there (2033 against 1800), which Doug judged worth it on the live site (2026-12-19) |
| v5 (best) | 2026-12-25 | What is drawn is what the search scored: bars, spacing and mirroring no longer redone with focus-dependent sizes; both starting orders improved (ADR 004, "Drawing what was scored"). Made the frozen best the same day, after Doug looked at it on the live site | 107 | 573 | 171 | 185 | 469 | 188 | 1180 | 6 | 6 | 0 | 4 | 1896 | On Doug's real tree (60 people): crossings 8 to 1, worst family off-centre 780 to 399, same width; clicking people no longer changes any line. Fixture crossings rose 3 to 6, all on `extreme`, which has fewer merged lines and is narrower |
| v6 | 2026-12-27 | Large trees: branches are moved whole, and a family still tangled is arranged a part at a time; better drawings are looked for in the background (ADR 004, "Large trees" and "Arranging a family a part at a time"). Not the best: the family stays on v5 until it has been looked at live | 107 | 573 | 171 | 185 | 469 | 188 | 1180 | 7 | 7 | 0 | 4 | 3076 | Against v5 on today's fixtures (11, 10, 0, 4, 3376). Real tree joined with a relative's document (150): 8 crossings to 3 or 4 after a night, no lines through people or names, children nearer their parents; but more strangers between siblings than moving branches alone, and about 10% wider |
| v7 | 2026-12-27 | Children under their parents: standing between siblings costs nothing in the background search, a step that reorders the families round a crowded couple, sibling links go over people (ADR 004, "Children under their parents"). Not the best: the family stays on v5 until it has been looked at live | 107 | 612 | 114 | 171 | 475 | 188 | 1180 | 8 | 6 | 0 | 4 | 3076 | Real tree (77 people): background search 3 crossings to 2, children about 110 from under their parents instead of 152. Trade on the generated families, accepted 2026-12-27: 39 more crossings, 57 fewer lines through people |
| v8 | 2026-12-28 | Long lines go to older generations, and the background search leaves a poor order of families far more often (ADR 004, "Older lines may be long"). Not the best: the family stays on v5 until it has been looked at live | 107 | 612 | 114 | 171 | 475 | 188 | 1180 | 8 | 6 | 0 | 4 | 3076 | Same scores as v7, since these families are drawn without the background search. Real tree (77 people), about 45 seconds of searching: 2 crossings instead of 3 in 8 of 8 runs (v7: 1 of 12), the daughter who stood about 850 from her parents now 190 to 320 |

v5 was copied to the frozen best again on 2026-12-25 to make it faster to load: the same drawing, with one search now
shared by everyone signed in. The `layout-v5` tag is the first copy.
