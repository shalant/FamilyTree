# UX/UI review: good cop / bad cop (2026-11-14)

First pass at a good cop / bad cop review of ArborKin. The repo is public, so this names no family members and includes no screenshots of live data.

## Score and weights

Scored with the shared system in `career-development/docs/UX_UI_SCORING.md` (link, not copied). **The weights below are fixed for this repo; don't change them between re-scores.** The earlier severity list stays as the bad cop; the good cop is a number.

| Area | Pts |
|---|---|
| Invite to first-tree flow | 20 |
| Tree canvas readability | 20 |
| Identity and first impression | 15 |
| Mobile | 15 |
| Empty, error and loading states | 10 |
| Forms (Add/Edit person) | 10 |
| Craft and consistency | 10 |
| **Total** | **100** |

### Good cop, 2026-11-15: **70 / 100, provisional**

| Area | Score | Why |
|---|---|---|
| Invite to first-tree flow | 14 / 20 | One clear action per screen, good expired-invite copy, the dialog fits a phone, the whole journey passes in E2E on desktop and phone. Costs: the toast over the Create account button, the stacked toasts and the one-time hint are fixed in #96 but not live. |
| Tree canvas readability | 15 / 20 | A real birth-year timeline, photo nodes and distinct former marriages read well on desktop. Costs: known layout gaps (the third-son reorder, lines through names), and a phone first view that is zoomed too tight (P7, P8). |
| Identity and first impression | 11 / 15 | One consistent hand: Georgia italic headings, green palette, logo, the family facts banner. The signed-out login card is clean in light mode (one action, calm). Costs: in dark mode the wordmark nearly disappears (D2) and the facts banner is unreadable (D1). |
| Mobile | 10 / 15 | Touch gestures, drawers and stacked forms exist and the invite flow passes at 390px. Provisional: emulation only, no real phone, and the phone tree view was seen once on three people. |
| Empty, error and loading states | 7 / 10 | Friendly error pages and one continuous loading surface. Costs: the Stories empty state (two identical buttons, glass card) was read in code, not seen. |
| Forms (Add/Edit person) | 7 / 10 | The Add person form is clean, sectioned and plainly labelled, and warns instead of blocking on implausible dates. Costs: five relationship pickers before Notes, small labels (F1). Provisional: no photo upload or Edit with real data seen. |
| Craft and consistency | 6 / 10 | Costs: inline-style drift, mixed button colours, Admin content width that changes per tab (A1), always-visible delete icons in the Admin Stories table (A2). |

**Rows sum to 70** (14 + 15 + 11 + 10 + 7 + 7 + 6).

**What was and wasn't viewed.** Live arborkin.com after the 2026-11-15 deploy (#92 to #95, not #96), desktop 1519px, light theme, signed in as the super-user: Dashboard, FAQ, People, Add person, Admin (Dashboard, Data check, Users, Stories). Phone: E2E emulation at 390px touch only, three screens plus the tree. **Second pass, same day:** dark theme on the live site (tree, People, Dashboard, Stories, Add person), and the signed-out login and forgot-password pages from a local build at 1280px and 390px, light and dark. **Still not viewed:** Edit person with data, photo upload, the Audit log, Activity, Deleted and Messages tabs, and anything on a real phone. The rows that depend on those are provisional and could move about 4 points either way.

**Reviewer.** Claude (Sonnet 5.5) reviewed, and the same model fixed several of these findings, so allow about 3 points either way. Read the number as a consistency check, not a measurement.

**Deliberate decisions.** None in this repo's docs bear on UX, so nothing is excluded from the bad cop.

### Good cop re-score, 2026-11-15 (after the #96 and #98 deploy): **74 / 100, provisional**

Same fixed weights as above. Build scored: live arborkin.com after the deploy that carried #92 to #98 (confirmed by fetching the live stylesheet: it holds the persistent-hint, dark-wordmark and dark-banner rules).

| Area | Was | Now | Why it moved |
|---|---|---|---|
| Invite to first-tree flow | 14 | **17** | The toast over the Create account button, the stacked toasts and the one-time hint are gone (#96). Seen in the local E2E build at 390px with screenshots, **not walked on the live site** (that needs a real invite). |
| Tree canvas readability | 15 | 15 | The dark facts banner is readable live (text now rgb(200, 235, 218)), but it still runs under the top connector ticks, and the phone default zoom (P7) and the line through a name (P8) are open. |
| Identity and first impression | 11 | **12** | The dark wordmark is fixed (#98), seen live on the 404 card, which uses the same rule; the dark login card was seen in a local render, not live. |
| Mobile | 10 | 10 | Unchanged. Emulation only; the persistent hint is seen at 390px locally. |
| Empty, error and loading states | 7 | 7 | Unchanged. |
| Forms (Add/Edit person) | 7 | 7 | Unchanged. |
| Craft and consistency | 6 | 6 | Unchanged. |
| **Total** | 70 | **74** | 17 + 15 + 12 + 10 + 7 + 7 + 6 |

**Bad cop, open now:** 0 High, **6 Medium** (P7, #8 Stories empty-state styling, #9 inline-style drift, #10 blank space under short pages, A1 Admin width, A2 Admin Stories table), **13 Low** (unchanged). P1 to P3, D1 and D2 are fixed and deployed.

**Still not viewed:** Edit person with data, photo upload, the Audit log, Activity, Deleted and Messages tabs, a real phone, and the invite flow on the live site. The rows that depend on them stay provisional, about 4 points either way.

**Reviewer:** the same model that fixed these findings, so allow about 3 points either way. Of the +4, the invite-flow +3 rests on the least direct evidence (a local build, not the live site).

### Good cop re-score, 2026-11-15 (after the #100 and #101 deploys and the TimelineBest switch): **78 / 100, provisional**

Same fixed weights. Build scored: live arborkin.com with `Layout__Engine=TimelineBest` set on the App Service, plus the phone default zoom (#100) and the readable nav drawer (#101).

| Area | Was | Now | Why it moved |
|---|---|---|---|
| Invite to first-tree flow | 17 | 17 | Unchanged. |
| Tree canvas readability | 15 | **17** | The first view now frames the family on a phone (P7) and the family's tree draws with Timeline, which keeps lines out of names and couples together (P8, A5). Doug confirmed both on desktop and a real phone. Costs that remain: the third-son reorder, 240 generated-family lines through names, the dark banner running under the top ticks. |
| Identity and first impression | 12 | 12 | Unchanged. |
| Mobile | 10 | **12** | The first look on a real phone: the tree's first view and the nav drawer (18px text, 56px rows, more translucent) both read well. Still not seen on a real phone: the invite flow, forms, Admin. |
| Empty, error and loading states | 7 | 7 | Unchanged. |
| Forms (Add/Edit person) | 7 | 7 | Unchanged. |
| Craft and consistency | 6 | 6 | Unchanged. |
| **Total** | 74 | **78** | 17 + 17 + 12 + 12 + 7 + 7 + 6 |

**Bad cop, open now:** 0 High, **5 Medium** (#8 Stories empty-state styling, #9 inline-style drift, #10 blank space under short pages, A1 Admin width, A2 Admin Stories table), **12 Low**. P7, P8 and P9 are fixed and deployed.

**What was and wasn't viewed.** Not by me: I did not open the live site this time. Doug looked at his own tree on desktop and on his phone, and at the nav drawer, and described them as looking great; that is the evidence for the +4. **Still not viewed:** Edit person with data, photo upload, the Audit log, Activity, Deleted and Messages tabs, the invite flow live and on a real phone. The rows that depend on them stay provisional, about 4 points either way.

**Reviewer:** the same model that made these fixes, and the +4 rests on the person who asked for them saying they look good, so allow about 3 points either way.

### Good cop re-score, 2026-11-17 (after the #105 and #106 deploys): **79 / 100, provisional**

| Area | Was | Now | Why it moved |
|---|---|---|---|
| Invite to first-tree flow | 17 | 17 | Unchanged. |
| Tree canvas readability | 17 | 17 | Unchanged. |
| Identity and first impression | 12 | 12 | Unchanged. |
| Mobile | 12 | 12 | Unchanged. |
| Empty, error and loading states | 7 | 7 | Unchanged. |
| Forms (Add/Edit person) | 7 | 7 | Unchanged. |
| Craft and consistency | 6 | **7** | A1 and A2 are gone, seen by me on the live site at 1536px: all eight Admin tabs hold a 1152px panel, the Stories table fits with Status, approve/hide and edit visible, no trash icons, and the Edit story dialog offers "Delete story" in red at the left of its buttons (opened on a published story, cancelled, nothing deleted). Costs that remain: inline-style drift (#9), mixed button colours, Admin tables with raw user ids and faint 11px text (A5 to A8). |
| **Total** | 78 | **79** | 17 + 17 + 12 + 12 + 7 + 7 + 7 |

**Bad cop, open now:** 0 High, **3 Medium** (#8 Stories empty-state styling, #9 inline-style drift, #10 blank space under short pages), **17 Low** (the earlier 12 plus A5 to A8 and E1, found when the other Admin tabs and Edit person were viewed). A1 and A2 are fixed and deployed.

**Not checked:** the Admin at a laptop width near 1280px (the Stories table should scroll about 100px inside its panel), the Delete story confirmation on live data (covered by `AdminStoryEditDialogTests`, not clicked live on purpose), and everything listed as unviewed above. **Reviewer:** the same model that made the fixes; the one point is small enough to sit inside the plus or minus 3.

### Addendum 2026-11-17: #8 Stories empty state fixed (`fix/stories-empty-state`)

With no stories, /stories showed an "Add story" button in the header and an identical one in the empty card, inside a frosted-glass card (`backdrop-filter`), unlike every other card in the app. The header button now hides while the list is empty; the card is the app's plain card (`--ft-surface-card`, hairline border, `--ft-radius-card`) with a book icon, a Georgia italic heading, copy that says what a story can be ("a memory, a saying, or how two people met") and one button, "Write the first story". Pinned by `StoriesPageTests` (one add action when empty, header button returns once stories exist, no `backdrop-filter`). Not yet seen live; the score moves only after it is deployed and viewed.

### Addendum 2026-11-17: Admin tables, A3 and A5 to A8 (`fix/admin-tables`)

- **A8 (and the real cause of the ragged widths):** the panels area is a flex row and the active panel its only child, with no flex basis, so it shrank to its content (Activity's table 519px, Audit log 574, Deleted 721, Messages 787, Users 970 in a 1152px panel). The old CSS rule named `.mud-tabs-panel`, a class MudBlazor doesn't render. Now `.ft-admin-tabs .mud-tab-panel { flex: 1 1 100%; min-width: 0 }`. Checked by injecting it on the live page: every table is 1152px on all eight tabs, no scroll.
- **A5:** Audit log and Activity show the user's display name (else email, else the short id), with the full id as a tooltip; `AdminUserNames` (`AdminUserNamesTests`). If the lookup fails they fall back to the short ids they always showed. The Activity detail dialog's title uses the name too.
- **A6:** the Audit log's Action and Entity filters are both 180px wide (they were a max-width, so they sized to their contents).
- **A7:** secondary text in Deleted, Messages and the Audit log's timestamp and id is 13px `--ft-gray-600` (`.ft-admin-secondary`), the message preview 12px `--ft-gray-500`; they were 11 to 12px in `--ft-gray-300` or `-400`.
- **A3:** the Users table's "Last login" column is removed. `AppUser.LastLoginAt` is never written anywhere (only read), so it showed a dash for everyone; a column that can't be filled looks broken. Recording it on sign-in is a separate, small change if Doug wants to see who has visited; a long-lived cookie means it would be the last sign-in, not the last visit.
- Not yet seen live (needs a deploy). The score moves only after it is deployed and viewed.

### Addendum 2026-11-17: the main canvas, seven changes (`feature/canvas-polish`)

Doug asked whether the main canvas is beautiful and can be improved. Looked at the live tree on desktop (1280px). Verdict: calm and cohesive (green gradient, tan lines, Georgia italic title, photo nodes, focus ring), not yet beautiful. Changes, one branch so they stay coherent:

- **UI 1, placeholders:** a person with no photo was white at 45% on a pale green canvas, nearly invisible beside photo circles. Now a solid `--ft-green-200` disc, `--ft-green-400` edge and `--ft-green-800` initials at every distance. (Previewed on the live page by injecting the CSS: the discs read as intentional.)
- **UI 2, text contrast:** birth years were `--ft-text-muted` (gray-300, about 2:1 on the canvas) at 10px, names 11px, year-axis labels 10px at 65% opacity, the facts banner 12.5px. Now years 12px gray-500 (#495057 light, #adb5bd dark), names 13px, axis labels 12px semi-bold green-800, banner 14px.
- **UI 3, toolbar over the tree:** not changed. The toolbar's position is the one Doug dragged it to and the app remembers (`ft-toolbar` in local storage); there is no default to move. A line passing behind a glass toolbar is what a draggable toolbar over a pannable canvas does. Left as a known trade-off.
- **UI 4, line weight:** the parent-to-child spine (stem, bar, drops) is 2px with round caps; couple arcs, the former-marriage dash and sibling dots stay 1.5px, so the structure reads before the annotations.
- **UX 1, living or not:** the year under a name is now "1948–2019" for someone who has died, "d. 2019" when only the death year is known, and just the birth year for the living. (A cross was rejected: the family is not all Christian.) The banner already said "26 of 30 are living"; now the tree shows who.
- **UX 2, photo invitation:** a node with no photo shows a small camera-plus badge linking to that person's photo page, on hover and always on the focus person (a phone has no hover). A family member's feature request, "make primary photo easy", is the origin.
- **UX 3, preview and keyboard:** every node has a tooltip with the full name and years (the label is the first name only, so two relatives called Sarah were indistinguishable), and is now a keyboard-reachable button (Tab, then Enter or Space) with an accessible name.
- `PersonNodeCanvasPolishTests` (14 cases with the existing broken-photo tests). Not yet seen live (needs a deploy); the score moves only after it is deployed and viewed.

### Addendum 2026-11-17: F1, the Add person form (`fix/add-person-form`)

- The five relationship pickers (Parents, Spouses/partners, Former partners, Siblings, Children) sat open between the name and the notes, so adding someone by name alone meant scrolling past all of them. They are now folded behind an outlined "Add relationships" button with the line "Optional. You can link parents, partners, siblings and children now or later." A person who already has relationships (Edit) opens with them shown; once the user toggles, their choice stands. Folded with connections it reads "3 connections added" and the button says "Show relationships". The pickers' selections are kept while folded and saved as before.
- Labels in this form are 14px (were 12px), scoped to the person form because `.ft-field-label` is shared with the sign-in and story dialogs; the photo-area captions (11px gray-300) are 12px gray-500.
- On a phone (600px and under) the pickers stack in one column instead of two.
- `PersonFormRelationshipsFoldTests` (4 cases). `FakeMediumServiceForPersonForm.GetByPersonIdAsync` returns no photos instead of throwing, so Edit mode can render in a test. Not yet seen live (needs a deploy); the score moves only after it is deployed and viewed.

### Good cop re-score, 2026-11-18 (after the #108 to #111 deploy): **82 / 100, provisional**

Seen by me on the live site (desktop, 1280px, light theme, signed in as the super-user): the tree, hover on a node with no photo, all eight Admin tabs, the Audit log rows, and /people/add (nothing saved).

| Area | Was | Now | Why it moved |
|---|---|---|---|
| Invite to first-tree flow | 17 | 17 | Unchanged. |
| Tree canvas readability | 17 | **18** | Years, names and the year axis are readable; 23 of the 30 people have no photo and now read as solid green discs, not ghosts; life spans show who has died ("1902–1983", 4 on screen); the parent-child spine is heavier. Costs that remain: the third-son reorder, many people with no birth year show no label at all, the hover state washes a placeholder disc almost white, and I have not seen it on a phone. |
| Identity and first impression | 12 | 12 | Unchanged. |
| Mobile | 12 | 12 | Unchanged: nothing of this round was seen on a phone. |
| Empty, error and loading states | 7 | 7 | The Stories empty state is fixed (one action, plain card), but live data has stories, so it is covered by a test and not seen. Moves when it is. |
| Forms (Add/Edit person) | 7 | **8** | The relationship pickers are folded behind "Add relationships" (seen live: the form is now Identity, Photos, a one-line Relationships card, Notes), labels are 14px. Costs: photo upload and Edit with real data still not exercised. |
| Craft and consistency | 7 | **8** | Admin tables fill the panel on every tab with names, not ids, and readable text; the empty "Last login" column is gone; form labels and captions are readable. Costs: inline-style drift (#9), mixed button colours, blank space under short pages (#10). |
| **Total** | 79 | **82** | 17 + 18 + 12 + 12 + 7 + 8 + 8 |

**Bad cop, open now:** 0 High, **2 Medium** (#9 inline-style drift, #10 blank space under short pages), **13 Low**. Fixed and live: #8, A3, A5, A6, A7, A8, F1. New Low findings from this look: **N1**, hovering a node with no photo turns its disc nearly white (the old hover fill), lighter than at rest; **N2**, people with no birth date show no label under the name, and someone who has died with no death date looks living.

**Not checked:** the canvas, the add-photo badge on the focus person, and the folded form on a real phone; the Stories empty state live; a second family member's view. **Reviewer:** the same model that made the changes, so allow about 3 points either way; the +3 is mostly craft and legibility, which I could measure (font sizes, widths), not taste.

### Addendum 2026-11-18: N1 and N2 (`fix/canvas-hover-and-undated`)

- **N1:** hovering a node with no photo applied the glass hover fill (white-green at 65%), so the disc went from solid green to nearly white under the pointer. A no-photo disc now deepens to `--ft-green-300` on hover; photo nodes keep the glass fill.
- **N2:** a person with no birth date and no death date had an empty label (12 of 30 on the live tree), which made the node look cut off. The label is now a quiet em dash in gray-400 and the tooltip reads "Name (dates unknown)". Not solvable in the renderer: someone who has died but has no death date recorded still looks living, because the app has no way to know. A Data check rule for "born long ago, no death date" is the place for that, if wanted.
- Four more cases in `PersonNodeCanvasPolishTests`. Not yet seen live (needs a deploy).

### Addendum 2026-11-18: #113 seen live, and #10 fixed (`fix/page-blank-space`)

- **#113 live (desktop):** hovering a no-photo disc deepens it; the 15 of 30 people with no dates show a quiet dash and "(dates unknown)" in the tooltip. 15, not the 12 first counted: the live tree has more undated people than the first look found, so filling in dates is a data job for the family, not a rendering one.
- **#10:** /people and /stories left the rest of the screen blank under short content, and the only way back to the tree was the icon row at the top. Every page on `MainLayout` (People, Stories, Admin, About, FAQ, the person forms) now ends with a quiet footer, "← Back to the family tree" and "ArborKin · your family's story", pinned to the bottom of the screen on a short page and after the content on a long one (`.ft-main--page` is a flex column with `min-height: 100dvh`; `PageFooter`). The back link is 44px tall for a thumb. The tree (`TreeLayout`) and the sign-in pages (`AuthLayout`) don't get it. Previewed on the live /people page by injecting the same markup and CSS: the document height equals the viewport, so no extra scroll appears. `PageFooterTests` (the link, and that only `MainLayout` renders it). Not yet seen live (needs a deploy).

### Addendum 2026-11-18: the sign-in card, #11, #12 and L1 (`fix/login-card`)

The look of the card is unchanged (Doug likes it, and the review had scored it clean). Three functional fixes:

- **#11:** "New here? Create an account" is replaced by a plain note in the same place and size: "New to ArborKin? Joining is by invitation. Open the link in your invitation email, or ask the family member who set up this tree to send you one." Registration is invite-only in production, so the link sent anyone without an invitation to an error. An invitation email's link still goes straight to /register; Google sign-in and "Forgot password?" are unchanged, so the card has three exits, not five.
- **#12:** the password placeholder is "Your password", not ten bullets that read as an already-filled field. Three E2E tests located the field by the bullet placeholder (`GetByPlaceholder`); updated.
- **L1:** `TreeLayout` renders the app bar only inside an `AuthorizeView`, so signed out, the sign-in card sits alone on the green instead of over a blurred ghost of the logo, search and avatar. Signed-in users are unchanged.
- `LoginCardTests` (3) and `TreePageAppBar*Tests` (signed out has no `#ft-appbar`, signed in does). Not yet seen live.

### Good cop re-score, 2026-11-18 (after the #113 and #114 deploys): **84 / 100, provisional**

Seen by me on the live site (desktop, 1280px, light theme, super-user): the tree (hover on a no-photo disc, undated labels), /stories (the empty state), /admin, and the tree again for the absence of the footer.

| Area | Was | Now | Why it moved |
|---|---|---|---|
| Invite to first-tree flow | 17 | 17 | Unchanged. |
| Tree canvas readability | 18 | 18 | N1 and N2 are fixed and live, but they were Low findings; the score already allowed for them. |
| Identity and first impression | 12 | 12 | Unchanged. |
| Mobile | 12 | 12 | Unchanged: none of this round was seen on a phone. |
| Empty, error and loading states | 7 | **8** | The Stories empty state is live and seen: one clear card with an icon, a plain-language line and one button ("Write the first story"), no duplicate button, no glass. (It shows to the super-user because that account has no family, so no stories; a family member sees their stories.) |
| Forms (Add/Edit person) | 8 | 8 | Unchanged. |
| Craft and consistency | 8 | **9** | #10 is fixed and live: /stories and /admin end with the footer at the bottom of the screen (document height equals the viewport, so no extra scroll), a 44px "Back to the family tree" link, the tree has none. Costs that remain: inline-style drift (#9), mixed button colours. |
| **Total** | 82 | **84** | 17 + 18 + 12 + 12 + 8 + 8 + 9 |

**Bad cop, open now:** 0 High, **1 Medium** (#9 inline-style drift), **11 Low**. Fixed and live this round: #10, N1, N2.

**Not checked:** anything on a phone (the footer, the add-photo badge, the folded form, the canvas); a family member's own view; the invite flow live. **Reviewer:** the same model that made the changes; the +2 is a legibility and consistency gain I could measure, so allow about 3 points either way. Further points now mostly need a real phone, real family data, or the #9 clean-up, not more small fixes.

### Good cop re-score, 2026-11-24 (after the #124 to #126 deploys): **83 / 100, provisional**

Seen by me on the live site at 1536px, signed in as the super-user, read only: the tree (dark and light), the loading screen, a person drawer (light), People (dark and light), Stories, Dashboard and Add person (dark), Admin Dashboard and Data check. The drop from 85 is not a regression: this pass looked at light and dark more closely and found rough edges that were already there.

| Area | Was | Now | Why |
|---|---|---|---|
| Invite to first-tree flow | 17 | 17 | Not walked. |
| Tree canvas readability | 18 | 18 | Calm and legible in both themes. |
| Identity and first impression | 12 | 12 | The signed-out card is still not seen live. |
| Mobile | 12 | 12 | Nothing seen on a phone. |
| Empty, error and loading states | 8 | 8 | The loading sketch reads well; its caption sits off to the left (T1). |
| Forms (Add/Edit person) | 8 | 8 | Add person only, nothing saved. |
| Craft and consistency | 10 | **8** | #9 is confirmed live (dark primary buttons now have dark text), but 10/10 was too generous: T1, T2, T4, T5 and T6. |
| **Total** | 85 | **83** | 17 + 18 + 12 + 12 + 8 + 8 + 8 |

**Bad cop, new findings:**

- **B1 (Medium):** anyone with no death date counts as living (`PersonDto.IsDeceased => DeathDate.HasValue`), so undated ancestors get a green "living" dot on People and are counted in the Dashboard and banner totals. Needs a way to record "deceased, date unknown" or an "unknown" state.
- **B2 (Medium):** the tree's facts banner quotes people's notes, picked at random and cut at 85 characters. A sensitive family history note can appear as a rotating header, cut mid-sentence.
- **T1 (Low):** the loading caption is left-aligned in its 340px box (`.ft-loading-art`), so it doesn't sit under the sketch.
- **T2 (Low):** light-mode muted text is faint: the hero card's "Born ..." line is rgb(173,181,189) on near-white, about 2.1:1. The drawer's section headings look similarly faint (not measured).
- **T3 (Low):** story text runs the full page width, about 1,500px per line at this size.
- **T4 (Low):** the Admin subtitle reads "Arborkin", not "ArborKin".
- **T5 (Low):** People shows 10 rows by default, so 30 people take three pages.
- **T6 (Low):** in dark mode Add person has a dark green page background; the other pages are near-black.

**Bad cop, open now:** 0 High, **2 Medium** (B1, B2), **14 Low** (the 8 from 2026-11-19 plus T1 to T6; the older 8 were not re-checked one by one).

**Suggested order:** T1, T4, T2, T3 and T5 together (small CSS and markup changes), then B2, then B1 (needs a data model decision).

**Not checked:** anything on a phone, the signed-out card, the invite flow, Stories in light mode, Photos pages, Edit person, and the Users, Stories, Audit log, Activity, Deleted and Messages tabs. **Reviewer:** the same model that built much of this, so allow about 3 points either way.

### Addendum 2026-11-24: B2 and T1 to T6 fixed (`fix/ux-touchups`)

- **B2:** the facts banner no longer quotes anyone's notes.
- **T1:** the loading caption is centred under the sketch.
- **T2:** `--ft-text-muted` is now #5c636a in light and #9aa2ab in dark (both pass 4.5:1), and the person drawer's labels use it at 11px. This also darkens every other muted caption.
- **T3:** the Stories page is a centred 760px column.
- **T4:** the Admin subtitle reads "ArborKin".
- **T5:** People starts at 25 rows a page.
- **T6:** in dark mode the person form pages use the same background as the others.
- `UiTouchUpTests` covers these. **Not seen** in a browser or on a phone, so the score doesn't move until they are seen live. **B1 is still open:** it needs a way to record "died, date unknown".

### Bad cop (severity list, no number)

The numbered findings below stay as written. Open after the 2026-11-15 deploy:

- **High:** none open. The three High findings (stale FAQ, dead guest link, dummy Settings) are live-fixed.
- **Medium:** P1, P2, P3 (fixed in #96, not yet merged or deployed); P7 (phone default zoom); the Stories empty-state styling (#8); inline-style drift (#9); blank space under short pages (#10); A1, A2, D1 and D2 below.
- **Low:** P4, P5, P6, P8, #11 to #15, A3, A4, F1, L1 below.

New from the Admin and Add person pass (2026-11-15):

- **A1 (Medium):** the Admin content width changes per tab (Data check is narrow, Users and Stories are wide), so the page's right edge jumps as you switch tabs.
- **A2 (Medium):** in the Stories tab each row has a red trash icon next to the green approve check, always visible: the same loud destructive control removed from People rows. Dates wrap to three lines and "About" and "Submitted by" wrap too.
- **A3 (Low):** Users shows "Last login" as a dash for everyone, which looks broken. Fill it or drop the column.
- **A4 (Low, data hygiene):** the Stories list still holds leftover test stories.
- **F1 (Low):** Add person asks for Identity, Photos, then five relationship pickers (Parents, Spouses/partners, Former partners, Siblings, Children) before Notes, with labels near 12px. A name-only add scrolls past all of it; consider folding relationships behind an "Add relationships" step.
- **D1 (Medium):** in dark mode the facts banner at the top of the tree is unreadable. `[data-theme="dark"] .facts-banner-text` uses `var(--ft-green-200)`, which in the inverted dark palette is `#1e4d33`, a dark green, on a dark green banner: 1.8:1 contrast, measured in a browser (my first by-hand estimate was 1.5:1). **Fixed 2026-11-15** (`fix/dark-mode-banner-and-logo`): the text uses `--ft-green-800`. It also runs under the tree's top connector ticks (not fixed).
- **D2 (Medium):** in dark mode the "ArborKin" wordmark on the login card is dark letters on a dark card, so only the leaves and roots show. The logo is a single PNG (`arborkin-logo__transparent.png`) with no dark variant. **Fixed 2026-11-15:** in dark mode the large logos (sign-in, register, reset, story response, error page, reconnect card) get `filter: invert(1) hue-rotate(180deg)`, which lightens the wordmark and keeps the leaves green. Compared against a white silhouette (what the small app-bar logo uses, but it drops the green at this size) and a more saturated variant. The app-bar logo is unchanged.
- **L1 (Low):** a signed-out visitor sees a blurred ghost of the app bar (logo, a green avatar circle) behind the login card. That is the "am I already in?" false signal `AuthLayout` exists to prevent on the other auth pages.
- **Dark mode otherwise holds together:** People, Dashboard, Stories and Add person are consistent and readable. The app bar is a mid-grey band lighter than the page, and the People search box is a filled light-grey field, both a little off, not broken. The theme toggle's first click on the tree page did not take once (unconfirmed, not reproduced).
- **Keep:** the Data check tab explains itself ("Nothing is changed for you: open a person to check and fix them") and offers a Check link per person; the Dashboard is calmer now that only the working export shows.
- **Verified live:** after the deploy the Dashboard "Generations" tile reads 6 (it read 3), and the FAQ is the rewritten one.

### Good cop re-score, 2026-11-19 (after the #116 and #117 deploys): **85 / 100, provisional**

Seen by me on the live site (desktop, signed in as the super-user): page titles on /about, /dashboard, /people and /stories all end "— ArborKin"; the signed-in app bar and tree are unchanged. Not seen: the signed-out sign-in card (invitation note, "Your password" placeholder, no ghost app bar), because the browser available to me is signed in; and anything on a phone.

| Area | Was | Now | Why it moved |
|---|---|---|---|
| Invite to first-tree flow | 17 | 17 | Unchanged. |
| Tree canvas readability | 18 | 18 | Unchanged. |
| Identity and first impression | 12 | 12 | The card fixes are likely worth a point once seen. |
| Mobile | 12 | 12 | Unchanged: nothing from the last rounds seen on a phone. |
| Empty, error and loading states | 8 | 8 | Unchanged. |
| Forms (Add/Edit person) | 8 | 8 | Unchanged. |
| Craft and consistency | 9 | **10** | Page titles are uniform and correctly spelled, live. |
| **Total** | 84 | **85** | 17 + 18 + 12 + 12 + 8 + 8 + 10 |

### Good cop re-score, 2026-12-22 (live, after #178): **86 / 100, provisional**

Same fixed weights. **Correction:** the 2026-12-21 addendum says the last full pass was 2026-11-15 (78), giving a running 79. That missed the re-scores up to 2026-11-24 (83). The comparison here is with 83.

| Area | Was | Now | Why |
|---|---|---|---|
| Invite to first-tree flow | 17 | 17 | Not walked. |
| Tree canvas readability | 18 | 18 | Clear in both themes: rounded connectors, readable names and years. The facts banner still sits over the top connectors. |
| Identity and first impression | 12 | **13** | Leaves and their palette seen on the live family tree. |
| Mobile | 12 | 12 | Not viewed. Doug's 2026-12-21 phone look (the breeze reads well) is not a full mobile pass. |
| Empty, error and loading states | 8 | **9** | The leaf loading sketch seen live, caption centred. The empty-tree welcome is still unseen. |
| Forms (Add/Edit person) | 8 | 8 | Add person only, nothing saved. No way to enter a year alone. |
| Craft and consistency | 8 | **9** | T1 to T4 and T6 seen fixed; dark-mode primary buttons readable; Settings is a gear and in the avatar menu. |
| **Total** | 83 | **86** | 17 + 18 + 13 + 12 + 9 + 8 + 9 |

**Viewed:** live site, desktop, super-user, nothing saved. Light: tree, People, Stories, Dashboard, Add person, Admin Dashboard and Data check, FAQ, About, Settings. Dark: tree, People, Add person, About. **Not viewed:** a phone, the signed-out card, the invite flow, the empty tree, Edit person, photo pages, the person drawer, other Admin tabs. **Reviewer:** Claude, which built much of this, so allow about 3 points either way.

**Bad cop, open now: 1 High, 1 Medium, 14 Low.**

- **B1, raised from Medium to High:** anyone with no death date shows as living. On the live People list, undated ancestors who are plainly long dead carry the living dot and are counted as living on the Dashboard. It misleads, and with this family's history it can hurt.
- **N3 (Medium):** several people's dates read as 1 January, which looks like a year entered as a full date. The app shows them as exact days. Year-only dates (`docs/TodoList.md`) is the fix.
- **N4 (Low):** About says .NET 10 and C# 13 (the project is on .NET 11 and C# 15), in a wall of many-coloured chips, the one stock-looking block seen.
- **N5 (Low):** in dark mode the app bar is a grey band lighter than the page, and the People search box is a pale filled field.
- **N6 (Low):** the sticky Save bar on a long form sits over whatever is under it.
- **N7 (Low):** the facts banner and the app bar cover the top of the tree, with names blurred and cut behind the bar.
- Fixed since 2026-11-24 and seen live: B2, T1 to T4, T6. T5 was not checked. L1 to L3 (2026-12-21) are deployed; L4 is open.
- **Keep:** the tree itself, the leaves, the Data check's plain-language findings, the Stories column.

### Score log

| Date | Lens | Build scored | Score | What changed or cost points |
|---|---|---|---|---|
| 2026-11-15 | good cop | live arborkin.com, deployed #92 to #95 (not #96) | 70 (provisional) | First score. Unviewed: dark theme, login card, Edit person, photo upload, real phone. Costs: P1 to P3 live until #96, P7, A1, A2, style drift. |
| 2026-11-15 | bad cop | same | 0 High, 9 Medium, 12 Low open (before the dark and login pass) | Severity list above; a number would claim more precision than a flow review has. |
| 2026-11-15 | good cop | same, plus dark theme and the signed-out login (local build) | 70 (provisional) | Unchanged: the clean login card (+1 identity) offsets the dark-mode wordmark and banner (-1). Unviewed now: Edit person, photo upload, four Admin tabs, a real phone. |
| 2026-11-15 | bad cop | same | 0 High, 11 Medium, 13 Low open | Adds D1 and D2 (Medium), L1 (Low). |
| 2026-11-15 | good cop | live arborkin.com after the #96 and #98 deploy | 74 (provisional) | +3 invite flow (P1-P3 fixed, seen in a local E2E build, not walked live), +1 identity (dark wordmark fixed). |
| 2026-11-15 | bad cop | same | 0 High, 6 Medium, 13 Low open | P1-P3, D1, D2 fixed and deployed. |
| 2026-11-15 | good cop | live arborkin.com after the #100 and #101 deploys, `Layout__Engine=TimelineBest`, seen by Doug on a real phone and on desktop | 78 (provisional) | +2 tree canvas (P7 and P8 fixed), +2 mobile (first real-phone look: tree first view and nav drawer fine). Evidence is Doug's report, not my own look at the live site. |
| 2026-11-15 | bad cop | same | 0 High, 5 Medium, 12 Low open | P7, P8 and P9 fixed and deployed. |
| 2026-11-17 | good cop | live arborkin.com after the #105 and #106 deploys, seen by me at 1536px | 79 (provisional) | +1 craft (A1 and A2 fixed, seen live). |
| 2026-11-17 | bad cop | same | 0 High, 3 Medium, 17 Low open | A1 and A2 fixed and deployed; A5 to A8 and E1 counted as Low. |
| 2026-11-18 | good cop | live arborkin.com after the #108 to #111 deploy, seen by me on desktop | 82 (provisional) | +1 tree canvas (readable text, solid placeholders, life spans), +1 forms (relationships folded, 14px labels), +1 craft (Admin tables, names). Stories empty state and anything on a phone not seen. |
| 2026-11-18 | bad cop | same | 0 High, 2 Medium, 13 Low open | #8, A3, A5 to A8, F1 fixed and live; N1 (hover washes a no-photo disc) and N2 (undated people have no label) added. |
| 2026-11-18 | good cop | live arborkin.com after the #113 and #114 deploys, seen by me on desktop | 84 (provisional) | +1 empty states (Stories empty state seen live), +1 craft (#10 footer live). |
| 2026-11-18 | bad cop | same | 0 High, 1 Medium, 11 Low open | #10, N1 and N2 fixed and live; only #9 (inline-style drift) remains Medium. |
| 2026-11-19 | good cop | live arborkin.com after the #116 and #117 deploys, seen by me on desktop (signed in) | 85 (provisional) | +1 craft (every page title ends "ArborKin", seen live on /about, /dashboard, /people, /stories). Identity stays 12: the signed-out sign-in card changes are not yet seen live. |
| 2026-11-19 | bad cop | same | 0 High, 1 Medium, 8 Low open (+3 fixed, awaiting a live look) | #13 to #15 fixed and live; #11, #12 and L1 merged and deployed but unseen. |
| 2026-11-24 | good cop | live arborkin.com after the #124 to #126 deploys, seen by me on desktop, dark and light | 83 (provisional) | -2 craft: 10/10 was too generous (off-centre loading caption, faint light-mode text, "Arborkin", unlike page backgrounds). #9 confirmed live. |
| 2026-11-24 | bad cop | same | 0 High, 2 Medium, 14 Low open | Adds B1 (undated people count as living), B2 (banner quotes notes) and T1 to T6. |
| 2026-12-22 | good cop | live arborkin.com after #178, seen by Claude on desktop, light and dark | 86 (provisional) | +1 identity (leaves seen live), +1 loading, +1 craft. Phone and invite flow not viewed. |
| 2026-12-22 | bad cop | same | 1 High, 1 Medium, 14 Low open | B1 raised to High; adds N3 (dates shown as 1 January) and N4 to N7. |

## Scope and method

**Looked at, live (arborkin.com, signed in as the super-user, read-only, desktop width):** the tree canvas, `/people`, `/stories`, `/settings`, `/dashboard`.

**Read in code only, not seen rendered:** `LoginOverlay`, `Faq`, `About`, `Home` empty states, `Stories` empty state.

**Not covered:**
- Phone widths. The automation can't shrink the real viewport (see `CLAUDE.md`, "Testing mobile CSS...").
- The invitee journey (invite → `/register` → `LinkToTreeModal` → first tree view), `StoryRespond`, the Add/Edit person form, photo upload, and the Admin tabs. These are the highest-value next pass, because a first-time relative meets them first.
- A logged-out view of the login page. I didn't sign out of the live session.

Severity: **High** (misleads or blocks a new user), **Medium** (rough edge a relative will notice), **Low** (polish).

## Good cop: keep these

- **The tree canvas.** A real birth-year timeline with the year ruler down the left edge, photo nodes, and former marriages drawn differently from current ones. It's the product, and nothing in the template-site tell list applies to it.
- **The family facts banner** ("the youngest family member is …") adds warmth with no extra chrome.
- **Typography and palette.** The italic Georgia headings in dark green against pale green surfaces are consistent across Stories, People, Settings, Dashboard and the empty states. It reads as one hand-made product, not a default Material kit.
- **Stories feed.** Title, "About <person> · by <author> · date", body: simple and readable. Names link to people.
- **People table.** Living / Deceased / All filter, search, and a live/deceased dot beside each name. Born, Birthplace, Died and Age columns give the useful facts at a glance.
- **Dashboard.** The stat tiles, "Recently added", "Request a feature" and "Contact the admin" give a family member somewhere to go with a question, and a working GEDCOM download backs the "you own your data" promise.
- **Error pages** (`NotFoundPage`, `Error`) use one shared `ErrorStateCard`, are friendly, and carry the right status codes.
- **Login error copy.** Each failure has its own specific, kind message (locked, too many attempts, no invite for that Google account).
- **Loading.** The tree's loading surface and splash read as one wait (2026-10-25).

## Bad cop: what a skeptical first-time relative hits

### High

1. **The FAQ describes a product that no longer exists.** `Faq.razor` says:
   - "Authentication is coming soon… you can use it fully without logging in"
   - "Currently only you… can view" the tree
   - account deletion "is coming when authentication launches"
   - exports to GEDCOM, Excel, CSV and PDF are "on the roadmap"

   The app is invite-only with real accounts, and GEDCOM export works on the Dashboard. A relative who opens the FAQ before sending a first story gets told something false about who can see their words. It also says "What is FamilyTree?" while every other surface says ArborKin. The FAQ also makes specific security and retention claims (TLS 1.3, "backups retained for 7 days", East US, "no analytics") that nobody has checked against the current deployment; verify each or soften it. **Fix:** rewrite the FAQ against reality; every claim gets checked or removed.

2. **"Browse public trees without signing in →" on the login card goes nowhere real.** `LoginOverlay` offers it, and `HideIntro` just removes the overlay. There are no public trees, and a guest is scoped to nothing, so they land on the empty-tree state: "Your family tree… Add first person" (`Home.razor`). A stranger sees a call to add people to a tree they can't have. **Fix:** remove the link, since the product is private and invite-only. If a demo is wanted, `TreeDemoOverlay` already exists.

3. **Settings is a page of dummy controls.** `Settings.razor` has three switches ("Show profile photos", "Compact layout", "Show birth/death years") bound to local fields that nothing reads, and two permanently disabled GEDCOM buttons. The GEDCOM export is live on the Dashboard, so Settings contradicts it. A relative who flips "Show profile photos" sees nothing change. **Fix:** hide Settings from the menu until something real is in it, or wire the switches to the canvas.

### Medium

4. **A delete button on every People row.** Bright red trash icons sit next to the edit pencils on all rows, always visible, at a small hit size. One mis-tap while scrolling on a phone sends a person to the deleted list. Restore exists and a confirm dialog presumably guards it, but the destructive control should not be the loudest thing in the table. **Fix:** move delete into the edit page or a row menu, and keep the icon neutral until hovered.

5. ~~**Small, low-contrast type throughout.**~~ **Retracted 2026-11-14.** I judged this from screenshots scaled to 60%. Measured on the live People table: header and cell text are 14px, `#424242`. That is fine. Only the Birthplace cell (13px, `--ft-gray-500`) and the Stories meta line are smaller and paler; worth a contrast check, not a rewrite.

6. **Dashboard: three disabled "Coming soon" rows.** Excel, CSV and PDF export sit dimmed beside the one that works. Half the export card is things you can't do. **Fix:** show only what works; mention the roadmap in the FAQ if at all.

7. **Dashboard "Generations 3" looks wrong for a tree that visibly spans four or five.** `ComputeGenerations` does a breadth-first walk with a `visited` set, so a person reached first by a shallower path keeps the shallower depth; with marriages joining families it undercounts. **Confirmed and fixed 2026-11-14** (`TreeStats.ComputeGenerations` now takes the longest parent chain; a test reproduced the undercount first).

8. **Stories empty state has two identical "Add story" buttons** (header and card) and uses a different card style from the rest of the page (a translucent blurred card, `rgba(245,245,245,0.4)` with `backdrop-filter`) — one of the glassmorphism tells in the baseline. It also uses a hard-coded hex white on a button. **Fix:** one button; use the standard card tokens.

9. **Mixed styling approaches.** Many pages carry inline `style="…"` blocks instead of the design-token classes the Style Guide asks for (`Home.razor` empty states, `Settings`, `Stories`). It shows as small differences in radius, border and button colour between pages (`Color.Success` button on Stories, a token-green button in the empty state, `Color.Primary` on login). **Fix:** one button treatment per intent (primary / secondary / destructive).

10. **Tables and pages end abruptly.** `/people` and `/stories` leave the rest of the viewport blank under short content, and there's no footer or "back to tree" path other than the icon row. Minor on desktop; check on phones.

### Low

11. **Login card:** two "or" paths plus "Forgot password?", "Create an account" and the browse link make five exits from a card meant for one action. With invite-only registration, "New here? Create an account" leads to an error for anyone without a link (`noinvite` / `closed`). Say "Have an invite? Open the link in your email" instead.
12. **Placeholder text on the password field** is ten bullet characters (`••••••••••`), which reads as an already-filled field.
13. **The toolbar's layout picker** ("Newest (since v1)") is super-user only, so family never sees it. Fine; keep it out of everyone else's UI.
14. **`/settings` and `/dashboard` have different title treatments** (Settings: bare "Settings" heading, Dashboard: "Your Family Tree" with subtitle). Align the page headers.
15. **Page titles:** `Stories` and `Settings` say just that; others say "— ArborKin". Make them uniform.

## Suggested order

1. Rewrite the FAQ (1) and remove the guest link (2). Both are small, both are the first thing a new relative reads.
2. Hide or finish Settings (3); trim the Dashboard export card (6).
3. Move the delete control off People rows (4); raise body type size (5).
4. ~~Verify the Generations count (7).~~ Done 2026-11-14.
5. Then do the pass I couldn't do here: the invitee journey on a real phone, Add/Edit person, and the Admin tabs.

Findings 1, 3 and 6 are plainly checkable in the code; 4, 5, 8 and 9 are visible in the screenshots taken; 7 was a hypothesis, since confirmed.

## Addendum 2026-11-15: invitee journey on a 390px touch phone

**Method:** `InviteeJourneyTests` (story invite → thank-you → register → link to tree → first tree view), run locally against LocalDB with `FAMILYTREE_E2E_SCREENSHOTS` set, desktop and a 390px touch phone. The screenshots are not committed (repo is public; they stay local). All 20 E2E tests pass locally without screenshots. I looked at the phone screenshots for the thank-you page, register, the link-to-tree dialog and the expired-invite page. **I did not see the phone tree view**: see finding P3.

**Good cop**
- The thank-you page has one clear primary action ("Create a free account") and a quiet way out.
- The expired-invite page says why, what to do if the account already exists, and who to ask. It has the right tone for a relative who clicked an old link.
- The link-to-tree dialog fits the phone viewport (the test asserts it), and "Who do you know?" is a plain question, not a form.
- The whole journey completes on a phone; the invited email is pre-filled.

**Bad cop**
- **P1 (Medium): a toast sits on the Create account button.** On the register screen the fixed-bottom toast ("Your memory of … has been saved!") covers the lower half of the one action the page exists for. It clears on its own, but a relative reading the form is looking at it right then. **Fix:** don't show the carried-over "saved" toast on the register page, or show it once on the thank-you page only.
- **P2 (Medium): two stacked toasts over the link-to-tree dialog.** "Account created — let's link you to your tree!" and the earlier "memory saved" toast stack at the bottom and take about a fifth of the phone screen while the user is choosing who they are. The first repeats the dialog's own heading; the second is about the previous page. **Fix:** one toast at most, and none that repeats what is on screen.
- **P3 (Medium): the only touch hint is a one-time toast, and the test that checks it is flaky.** "Tip: Drag to explore the tree. Pinch to zoom." appears once per browser (`ft-treehint` in localStorage) and then disappears. A first-time phone user who looks away misses it for good. The E2E assertion on it (`StoryInvite_ToFirstTreeView(phone)`) failed 2 of 2 runs with screenshots on and passed 2 of 2 without: it races the toast's disappearance. The CI run is not affected today, but it can flake. **Fix:** make the hint persist until the first drag or pinch (or until dismissed), which fixes both the experience and the race. Until then the phone tree screenshot can't be taken by that test.
- **P4 (Low): thank-you subtitle looks low-contrast.** The grey-blue "Want to see the full family tree…" line on white looks below AA. Not measured; measure before changing.
- **P5 (Low): the open dropdown covers "Skip for now / Continue"** in the link dialog while a list is open, as expected for a dropdown, but on a phone the buttons are out of reach until a choice is made.
- **P6 (Low): the long pre-filled email is printed twice** (the Google hint and the field) and wraps awkwardly at 390px.

**Still not covered:** the phone tree view, Add/Edit person, photo upload, and the Admin tabs.

### Fixed 2026-11-15 (`fix/phone-toasts`)

- **P1, P2:** the "memory saved" toast on the story page and the "Account created" toast are removed (each repeated text already on screen). The register page's story-follow-up welcome moved from a toast into the invite box on the page. `RegisterToastTests` now assert the inline message and that no toast is raised.
- **P3:** the touch/scroll hint is a persistent pill (`.ft-tree-hint`) with a 44px "Got it" button. It goes away on the first touch on the tree or "Got it", and is remembered then (`ft-treehint`), not when merely shown. The E2E journey now checks it is still visible after six seconds and that "Got it" dismisses it.
- **Correction to P3's diagnosis:** the flaky phone assertion was not a race with the toast. With screenshots on, the hint was shown but said "Scroll to zoom": the emulated phone reported no touch screen after the full-page captures. Likely a Playwright full-page-capture side effect; unproven. The test now accepts either wording only when `FAMILYTREE_E2E_SCREENSHOTS` is set.
- A first draft of the pill wrapped to four lines because a fixed element with `left: 50%` can only grow to the screen edge; `width: max-content` fixes it.

### New observations from the first phone tree screenshot (not fixed)

- **P7 (Medium, needs real data to judge):** on a phone the first view of a three-person tree is zoomed in so far that only two people fit, with the parent cut off under the app bar. The default zoom may be too tight for a first-time visitor.
- **P8 (Low):** the connector line runs through the parent's name label ("Rose") in that view. The quality score "lines through names" is meant to catch this; check it on the phone layout.
- The Playwright full-page phone screenshot comes out 2x wide with the right half blank: a capture artifact, not the app.

### Fixed 2026-11-15: D1 and D2 (`fix/dark-mode-banner-and-logo`)

- Guarded by `DarkModeLegibilityTests` (E2E, real browser): the dark facts banner must reach 4.5:1 (it measured 1.8:1 before) and the dark login logo must be recoloured while the light one is not. Both tests failed on the old stylesheet and pass on the fix.
- Not re-scored at the time: the scoring rules say to re-score after a merge and deploy, not to add planned gains. Re-scored after the deploy: see "Good cop re-score" above (74).

### Fixed 2026-11-15: P7, the phone's default zoom (`fix/phone-initial-zoom`)

- **Cause.** The first view fitted only the *height* of the family (one generation up to one down), capped at 2.5x, and centred it on the full-screen canvas, so on a tall narrow phone the zoom was set by height, the fixed app bar covered the top 57px, and in the invitee tree the parent's node started 71px above the visible area. The "row above" was also found by generation depth, and in that tree (no dates) the parent was not in it, so only the focus person was framed.
- **Fix.** `CanvasDefaultView` now also frames the focus person's actual parents, partners and children (a union with the old rule, so views that worked are unchanged), passes their horizontal extent to `canvas-interaction.js`, which fits width as well as height, centres the family when width is the limit, and on phones and tablets (768px and under) frames the area below the app bar. The invitee tree now opens at about 1.7x with both people fully on screen (was 2.5x with the parent cut off).
- **Guards.** `CanvasDefaultViewTests` (4 unit tests, one tagged Regression) and a phone assertion in `InviteeJourneyTests` that the focus person and parent are fully on screen and below the app bar. The browser test failed on the old code (parent's top at -71 against an app bar bottom of 57) and passes now. Note the E2E project runs the already-built web app: rebuild `FamilyTree.Web` between states when checking before and after.
- **Not re-scored** until deployed and viewed live. P8 (the connector running through the parent's name label) is still open and is visible in the new screenshot.

### Addendum 2026-11-15: P7 confirmed on a real phone, and P9 (nav drawer text) fixed (`fix/mobile-nav-sizes`)

- **P7 confirmed.** Doug opened the deployed site on his own phone and said the default tree view "looks fantastic". This is the first real-device look at the first view; it is not yet a re-score.
- **P9 (Low, found by Doug).** The mobile nav drawer used 14px item text, 18px icons, a 13px name and an 11px light-grey role label, on 44px rows that were mostly empty to the right. For an older relative that is hard to read. Fixed: 18px text, 24px icons, 56px rows, 17px name, 13px darker role label. The drawer's own close button stays (the existing close test and a clear tap target). Guard: `MobileDrawer_TextIsLargeEnoughToReadComfortably` failed at 14px before, passes after.
- **Not re-scored** until deployed and viewed on the phone.
- **Drawer 10% more translucent (Doug's call, 2026-11-15).** Background opacity 0.72 to 0.62 (light) and 0.66 to 0.56 (dark); the blur is unchanged. Check on the phone that the bigger text is still easy to read over a busy tree.

### Addendum 2026-11-15: P8 fixed by making `TimelineBest` the family's layout

- **Cause.** P8 was not a canvas bug: the archived engine, the site default, draws straight connectors through name labels; the Timeline engines route around them (ADR 004, "Lines through names").
- **Fix.** Doug set `Layout__Engine=TimelineBest` on the App Service (no code change, no deploy; delete the setting to roll back). On the 30-person live-data fixture: lines through names 10 to 0, loose couples 1 to 0, overlaps 1 to 0, width 1900 to 1240.
- **Seen.** Doug looked at his own tree on desktop and on his phone after the switch and said it looks great. Reviewer: the same model that made the fixes; not viewed by me on the live site.
- **Open.** The third-son reorder (a third child can reorder the live tree) and the 240 generated-family lines through names. Re-score after the nav drawer (#101) is deployed and viewed.

### Addendum 2026-11-15: A1 and A2 fixed (`fix/admin-polish`)

- **A1 (Medium).** Measured on the live Admin page at 1626px: the tab panel area was 852px on six tabs, 940px on Users and 976px on Stories, because a wide table pushed past the page's 1100px container. The panel area now keeps its width and a wide table scrolls inside it. Checked by injecting the rule into the live page: 852px on all eight tabs, Users and Stories scrolling at 940 and 976.
- **A2 (Medium).** The Stories table lost the red trash icon on every row; Delete is in the Edit story dialog behind the existing confirmation. Dates, "About" and "Submitted by" stay on one line. The table itself now scrolls inside the panel when it is wider than it.
- **Not re-scored** until deployed and viewed. Not viewed: the dialog's Delete button on the live site.

### Seen 2026-11-15: the four Admin tabs not viewed before (Audit log, Activity, Deleted, Messages)

Live arborkin.com, desktop 1626px, light theme, signed in as the super-user, read only (nothing clicked beyond switching tabs). Reviewer: the same model that made the fixes.

- **A5 (Low):** Audit log and Activity show the User as a truncated raw id (`f9b335bf…`), not a name, so "who did this" needs a lookup. Show the display name (or email) with the id as a tooltip.
- **A6 (Low):** the Audit log's Action and Entity filters are different widths and don't line up with the table below them.
- **A7 (Low):** secondary text and dates in the Admin tables are 11px light grey (Deleted date, Messages date and sender, Activity user), the same readability problem the nav drawer had (P9).
- **A8 (Low):** each table is only as wide as its content (Activity is narrow, Messages wide), so the panel looks ragged from tab to tab even with A1 fixed. Give the tables the full panel width.
- **Fine:** Deleted reads clearly (name, deleted date, born year, one Restore button), and its Data integrity card explains itself.
- **Worth a look by Doug:** Messages holds one real entry, a feature request ("make primary photo easy", category Tree visualization), with the sender shown as a dash. Find out whether it came from a family member and whether the sender is lost.
- **Edit person with data (viewed, nothing saved):** a real person with a middle name, birth date and place, a profile photo and two parents. The form reads clearly: Identity, Photos, Relationships, then Notes, with the person's name in the heading. The parent chips show birth years and a clear remove control.
- **E1 (Low):** the uploaded photo's remove control is a small unlabelled ✕ on the thumbnail's corner, always visible: the same destructive-control pattern as A2 and the People rows. Move it behind the photo's own menu or a labelled "Remove photo", with a confirmation.
- **Effect on the score:** these screens are no longer unviewed, and they cost nothing in the numbers above (all Low). **Still not viewed:** the photo upload itself (a write to live data, so not exercised) and anything on a real phone beyond the tree and the nav drawer.

### Seen live 2026-11-15, after the #105 deploy: A1 and A2 worked, but the Stories table scrolled

- **A1 and A2 confirmed live.** Dates, names and "Submitted by" stay on one line and the red trash icons are gone from the rows.
- **Side effect, found by looking.** With the page container still at 1100px, the one-line Stories table is 1124px wide against an 852px panel, so Status and the action icons sat off to the right behind a scrollbar. A fix that hides the approve button isn't one.
- **Fix (`fix/admin-width`).** The Admin container is now 1400px wide, so every tab keeps one panel width (1152px at a 1626px screen, measured live by injecting the change) and Stories and Users fit without scrolling. On a screen narrower than the table, the panel still scrolls inside itself. Not checked: a laptop-width screen (1280px), where Stories will scroll by about 100px.

### Addendum 2026-11-19: page titles, #13 to #15 (`fix/page-headers`)

Browser tabs and history read "Stories", "People", "Admin", "Create account — Arborkin" and "Not found", with and without the product name, and one misspelled it. Every page title now ends "— ArborKin" (the tree's own title stays "ArborKin"). `PageTitleTests` scans every `.razor` file and fails on a title without it; it failed on the old titles and passes now. Not yet seen live.

### Addendum 2026-11-22: phone walkthrough leftovers (`fix/ux-round-phone`)

These are the three Low items left from Doug's 2026-11-19 phone walkthrough (`docs/TodoList.md`, "Phone walkthrough fixes"):

- **Touch wording.** The photo upload boxes now say "Tap to choose photos" on a touch screen, not "Drop photos here or click to browse". The choice is made by primary pointer, so a touch laptop with a mouse keeps the mouse wording.
- **Decade labels over names.** The phone's default view leaves a 52px gutter for the labels, and the labels have a soft backdrop.
- **Email button arrow.** "Share your memory →" and "Create your account →" no longer break before the arrow.

**Effect on the score:** Mobile stays at 12 until these are seen on a real phone. They were found after the last bad-cop count, so they don't change it; #9 (inline-style drift) is still the one Medium.

### Addendum 2026-11-22: E1 and P6 (`fix/ux-round-2`)

- **E1 fixed.** The Add/Edit Person form's photos had a 22px unlabelled ✕ on the corner. The Photos page was worse than recorded: Edit and Delete appeared only on mouse hover, so a phone couldn't reliably reach them at all. Both pages now show a labelled row under each photo: "Use as profile", "Add caption"/"Edit caption" (Photos page), and "Remove". Each button is named for a screen reader ("Remove photo: …") and is 44px tall on touch screens. Remove still asks first for an uploaded photo. A photo that won't load can still be removed. The caption now shows under the photo instead of in the hover overlay. The tiles' inline styles became `.ft-photo-tile*` classes in `app.css`, which is a small part of #9.
- **P6 fixed.** The Google hint on the register page no longer repeats the invited address that the Email field shows.
- **Not seen.** Neither change has been rendered in a browser (the local dev database wasn't running) or on a phone. Look at a person's Photos page after the deploy.

### Addendum 2026-11-24: #9 button drift, and dark-mode button contrast (`fix/inline-style-drift`)

- **#9 fixed for buttons.** An inventory of all 97 `MudButton`s found primary actions coloured four ways, cancel links in three greys, and outlined buttons with hand-set borders. Twenty-nine buttons on 13 pages changed to one treatment per intent:
  - Primary: Filled + `Color.Primary`.
  - Secondary: Outlined + `Color.Primary`.
  - Neutral answer: Outlined + `Color.Default`.
  - Dismiss: Text in the default colour.
  - Destructive: `Color.Error`.

  `ButtonTreatmentTests` fails on any inline button colour or `Color.Success`, and three of its tests failed against the old markup. Venmo and the share-target buttons keep their brand colours.
- **New finding, Medium, fixed: dark-mode buttons were unreadable.** Read on the live site in Doug's browser (dark theme), the tree's "Add Person" button was white on #4faa78, 2.86:1 (AA asks 4.5:1). Every filled primary button in dark mode was the same. The inline-styled ones were worse: white on dark-mode `--ft-green-700` (#9dd6ba) is 1.65:1, on the Home empty states, People's "Add person" and the Add/Edit Person Save button. The theme now gives dark-mode primary buttons dark text (#0b1f14, 6.0:1), and the hover goes lighter (7.2:1) instead of darker (2.7:1).
- **Cancel links.** These were `--ft-gray-400` (3.3:1 on white) and now use the default text colour.
- **Theme copies.** The three identical theme copies in MainLayout, TreeLayout and AuthLayout became one, `ArborKinTheme`. The `--mud-palette-*` lines in `app.css` turned out to lose to the theme provider on the live page.
- **Not seen.** Not rendered in a browser after the change. After the deploy, look at the tree in dark mode ("Add Person") and at Add person's Save button.
- **Effect on the score:** none until it's seen live. "Craft and consistency" was held back mostly by this drift.

### Addendum 2026-12-21: leaf motifs and the breeze (#169, #170, deployed 2026-12-21)

Same fixed weights. This is a delta, not a full re-score: the last full pass was 2026-11-15 (78), and the 2026-11-22 and 2026-11-24 fixes were never re-seen live, so their points are still unclaimed. Reviewer: Claude (Sonnet 5.5), which also built the motion, so allow about 3 points either way.

**What changed.** People without a photo are leaves in five colours (deep green, yellow-green, gold, teal, burnt orange, chosen by Doug from a mock-up) with a matching initials ink, about half leaning the other way. Once a day the real tree grows in (4s, focus person first). Every 20s a gust crosses one generation: each leaf leans slightly in 3D and brightens, two blurred ribbons cross with it. A living person's birthday puts a small bird on their leaf. The empty tree shows a trunk and one dashed leaf.

**What was viewed.** The local dev tree (about 70 made-up people), desktop 1372px, light and then dark (the theme attribute forced on the page), signed in as the dev super-user. Measured in the browser: the five colours spread 10/13/18/13/14 after a hash fix (the first version put 53 of 68 leaves on gold); initials readable on every tint in both themes; one generation sways per pass; the blur peaks at about 1.2px. **Not viewed:** a real phone, a tree of hundreds, the live site, the empty-tree welcome (seen only as injected markup), the loading leaves animating.

| Area | Was | Now | Why |
|---|---|---|---|
| Identity and first impression | 12 | **13** | The tree now has its own shape and palette instead of identical green discs, which is what the bad cop's "forgettable" and "stock" lines were about. Seen on the dev tree, not on the live family tree. |
| Others | | unchanged | Nothing here moves the invite flow, forms, mobile or the error pages. The empty-tree welcome and loading leaves belong to "Empty, error and loading states" but are not seen, so they earn nothing yet. |

**Running total: 79 / 100, provisional** (78 + 1). The breeze itself earns no points: it is decoration, not a task or readability gain.

**New bad-cop findings (all Low, open):**
1. **L1 Motion with no in-app off switch.** The breeze runs every 20s for everyone; only the OS "reduce motion" setting stops it. A small "Calm" toggle would let a relative who finds it distracting turn it off. **Addressed 2026-12-21 (`docs/faq-leaf-colours`):** Settings has a Gentle motion switch; not yet live.
2. **L2 Colour can read as a code.** Gold and orange beside the red hearts and the orange bird invite "what does this colour mean?" It is by id and means nothing; the About or FAQ page could say so in a line. **Addressed 2026-12-21 (`docs/faq-leaf-colours`):** the FAQ now has "Why are some people leaves, in different colours?", saying the colour means nothing; not yet live.
3. **L3 Export mismatch.** `SvgExportService` still draws photoless people as circles, so a downloaded tree doesn't match the screen. **Addressed 2026-12-21 (`feat/svg-export-leaves`):** the export draws leaves; not yet live.
4. **L4 First-view zoom is lower.** The cap dropped from 2.5 to 1.5 for tiny families (so the leaves aren't huge). A one- or two-person tree now looks small on a big screen; unseen on the live site.

**Still needed for a real re-score:** a walk of the live site on a real phone (colours, breeze, grow-in), the empty-tree welcome on a new account, and the 2026-11-22 and 2026-11-24 fixes.
