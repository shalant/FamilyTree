# Family App — Todo List

---

## Hourglass layout prototype (2026-12-30)

Shows close family only, everyone else behind a "+N". ADR 004, "Showing close family only".

- [x] `HourglassLayoutEngine` and `CloseFamily`, tested from every person's view in every fixture.
- [x] `scripts/compare-layouts.py`: one page with every saved version, experiments and the prototype.
- [x] Heights: even rows, chosen 2026-12-30 (the birth-year axis was an early, arbitrary choice). The years stay under the names.
- [ ] Maybe a faint "born about 1920-1935" label on each row, if the sense of time is missed.
- [x] The engine can open people one step at a time (`opened`); drawn for a second marriage's children, no crossings.
- [x] The side opened first keeps the outside place, so two parents swap at most once.
- [x] "+N" is a button; what each person opened is saved (`SavedFolds`, layout "Opened"). "Show me on the tree" draws the line to someone hidden.
- [x] In the super-user's picker as "Close family (trial)"; `Layout__Hourglass=Everyone` opens it to all.
- [ ] Try it on a phone.
- [ ] SVG export under this layout holds only close family: export everyone, or say so.
- [ ] Opening everything gives far more crossings than the current layout (59 in one view of the 77-person tree): fine for opening a few branches, not a "show everyone".
- [x] Limited what can be open (2027-01-01): one branch and its brothers and sisters; a line to someone shows only that line; focusing draws that person's close family.
- [ ] Remaining crossings: second marriages and relatives who married.

## Folding branches (2026-12-29, branch `feat/fold-branches`)

Small branches far from the viewer start folded when that removes a crossing. ADR 004, "Folding branches".

- [x] `BranchFolds` picks one or two branches; `FoldAdvisor` works it out in the background.
- [x] A small "+3" / "−" leaf on each chosen branch; a toast if opening it makes lines cross.
- [ ] Look at it in a browser and on a phone.
- [x] Reaches 0 crossings on the 2026-12-27 export: half-siblings' sibling links and unmarried parents no longer
      keep a branch open, and a branch may be 12 people (was 8).
- [x] Toolbar tooltips wait 0.7s and no longer stay after a click.
- [x] Each person's choice is saved (table `SavedFolds`) until the tree or the app changes.
- [x] A "Show everyone" switch on the tree, remembered in that browser.
- [ ] After a tree change or a deploy, the first visit is still unfolded (choosing took 74 s here). Have
      `LayoutWarmer` ask ahead for linked users if that shows.

---

## Lines that explain themselves (2026-12-28, branch `feat/lines-that-explain-themselves`)

The last crossing on the real tree can't be searched away, so it is made easy to read instead. Reasons and the
alternatives tried: ADR 004, "The last crossing". Nobody moves and no score changes.

- [x] A family's line hops over another family's where they cross, on the tree and in the exported picture.
- [x] A long line far back in the family is drawn fainter.
- [x] Tapping someone makes the lines to their parents, partners, children, brothers and sisters bold. Everyone else fades while
      their panel is open; a tap on an empty part of the tree ends it.
- [x] Fixed: names stayed dark when the people they belong to faded ("Show me on the tree" too).
- [x] A crossing explains itself: point at the hop, or tap it, and a note says the lines cross but don't join, and whose
      each one is (asked by the user).
- [ ] Look at it on a real phone.
- [ ] After the father's import: if the tree is crowded, fold the children of aunts and uncles where a line needs to
      get through, never the viewer's own branch.
- [ ] The "Improved 28 Dec" label uses the UTC date, so one made in the evening says tomorrow.

---

## Fewer crossings, daughters near their parents (2026-12-28, branch `feat/fewer-crossings-closer-children`)

Details and scores: ADR 004, "Older lines may be long". Cut as v8, not as the best (family still sees v5).

- [x] The background search finds the drawing with 2 crossings (was 3) in under a minute, and long lines go to the
      oldest generations instead of a daughter's.
- [x] The offer of a better layout says what improved, and says so when the crossed lines haven't gone down.
- [x] A better layout stays in the picker after switching back and reloading.
- [ ] After deploying: press "Look for a better layout now", accept it on the computer and judge it. Tag `layout-v8`
      on the merge commit.
- [x] If the last crossings still bother: draw a small bridge where two lines cross. Done, see "Lines that explain
      themselves".

---

## Low, Medium and High look (asked 2026-12-27, shelved the same day)

Shelved: every later page change would need checking in three looks, for little gain to the family. An untested
draft is on the branch `feat/look-levels`; don't delete it or `feat/hills-that-open`.

- [ ] Only if asked again: one choice in Settings that sets how rich the app looks. Low: plain page headers, plain circles instead of
      leaves, no animation. Medium (default): today's look. High: "hills that open" (look 21, on
      `feat/hills-that-open`). It sets the existing Leaves and Gentle motion switches, which can still be changed.

---

## Stories page: new look and a list view (asked 2026-12-27, branch `feat/stories-hill-list`)

- [x] The Stories page has the "page is the hill" look that Add, Edit and Admin got (#242), with a leaf for
      each person the stories are about.
- [x] Stories are a list, one row each, instead of one card each.

---

## Children under their parents (2026-12-27, branch `feat/children-below-parents`)

Details and scores: ADR 004, "Children under their parents".

- [x] Background search: children under their parents matter more than who stands between siblings; new step that
      reorders the families round a crowded couple. Live tree: 3 crossings to 2, children 152 to about 110 from under their parents.
- [x] Dotted sibling links go over people and names instead of through them.
- [x] Tried on 150 people, and on three trees with 100 invented people added, many without dates.
- [x] Ratchet loosened by hand, agreed 2026-12-27: 39 more crossings against 57 fewer lines through people on the generated families.
- [x] Cut as v7, not as the best (family still sees v5). Tag `layout-v7` on the merge commit.
- [x] Fixed 2026-12-27 (branch `fix/phone-years-and-sideways`): on a phone, faint decade labels show only while
      the tree is being moved, then fade. A phone held sideways gets the phone layout.
- [ ] Check both on a real phone.

---

## Fewer crossings, children nearer their parents (2026-12-27, branch `feat/fewer-crossings`)

Details and scores: ADR 004, "Arranging a family a part at a time".

- [x] New search that arranges a family a part at a time. 150 people: 5 crossings (branch moves alone) to 4 while waiting and 3 or 4
      after a night, no lines through people or names, children 310 to about 230 from under their parents.
- [x] 80 people and under are drawn as before until a background search is accepted. All fixtures unchanged.
- [ ] After importing the document, time the first drawing and "Look for a better layout now" on the live site.
- [ ] More strangers stand between siblings at 150 people than when only branches move (3 to 10, was 0). Look at it and decide.
- [x] Cut as v6, not as the best (family still sees v5). Tag `layout-v6` on the merge commit.

---

## Importing a relative's family document (2026-12-27, branch `feat/family-file-import`)

- [x] One-time file import, super-user only, with preview, trial family and undo.
- [x] Tried on the local database: 16 of 89 matched the live tree, 73 added, nothing refused. The joined
      150 people: v5 draws 9 crossings, v6 7 before any background search.
- [ ] Answer the open questions the preview lists under "To check", then import on the live site.
- [ ] After importing, press "Look for a better layout now".

---

## Layout v6 for large trees, first part (2026-12-27, branch `feat/layout-v6-large-trees`)

Goal: a relative's 89-person document joined to the live tree (150 people) drawn as well as possible.
Details and scores: ADR 004, "Large trees".

- [x] Private test files built from the document (gitignored), alone and joined to the live tree.
- [x] Second search above 80 people that moves whole branches. 150 people: 8 crossings to 5, strangers
      between siblings 9 to 0. 80 people and under: unchanged.
- [x] Scoring one drawing made faster, with identical results.
- [x] Made-up 156-person family in the repo (`large-three-families`), with ratchet limits and a regression test.
- [ ] Look at it as "Newest" in the super-user's picker once the tree has more than 80 people (cut as v6, 2026-12-27).
- [x] Better drawings are looked for in the background and offered, so nobody waits for the long search
      (branch `feat/overnight-layout`, ADR 004, "Looking for a better drawing overnight").
- [ ] Try it as the super-user on the live site: time the search there and check that pages stay quick
      (Admin, Dashboard, "Look for a better layout now"). Check that "Always On" is set on the App
      Service, or the site sleeps at night and never looks.
- [ ] Then offer it to the family: `Layout__OfferBetter=Everyone`.
- [x] Fixed 2026-12-27 (branch `fix/admin-rows-and-phone-layout-picker`): the phone panel has the layout choice
      too, for anyone with more than one, so someone who said yes there can switch back.
- [ ] After switching back and reloading, the improved layout is no longer in the picker, on any screen.
- [ ] Confirm the unclear entries in the document before any import.

---

## Export the tree from Admin (2026-12-27, branch `feat/export-tree-for-layout`, asked by the user)

- [x] Admin > Dashboard has "Export tree for layout testing" for the super-user: their own family as a
      layout fixture, focus and anchor already set, instead of pasting SQL into the Azure portal.
- [ ] Export before adding 10-15 relatives and after the layout jumbles, then fix the jumble in
      `TimelineLayoutEngine` as a new version.

---

## The page is the hill (2026-12-27, #242, deployed, chosen by the user)

- [x] Add person, Edit person and Admin use look 17: a tree hill at the top, the family on the curve, plain
      page below, in light and dark, checked by screenshot at desktop and 390px widths.
- [x] Admin lists what is waiting (stories, people to place, data check findings), and its section names
      wrap instead of hiding behind arrows.
- [x] Fixed on the way: the Admin counts ran off a phone screen.
- [ ] After deploying: try adding and editing someone on a phone.
- [ ] Later, maybe: a "heavy graphics" setting using look 21, built and pushed on `feat/hills-that-open`
      (not merged; keep the branch).
- [ ] Decide whether People, Dashboard, Photos, Stories and Settings get the same look.
- [x] Fixed 2026-12-27 (branch `fix/admin-rows-and-phone-layout-picker`): Admin Overview's "Deleted people" and
      "Users" rows open their tabs. Users shows only for the super-user, who alone has that tab.

---

## Brand fonts never loaded (2026-12-26, branch `fix/load-brand-fonts`)

- [x] Fixed: the page loads Lora and Inter (it loaded only Roboto, so headings showed as Georgia and text as
      the system font). Headings that named Georgia use `--ft-font-display`. Checked in a local browser.
- [ ] Look at it on a phone after deploying: the new fonts are a little wider, so long names may wrap differently.
- [ ] Decide whether to keep Lora and Inter.

---

## Who made this (2026-12-25, branch `feat/maker-credit`, asked by the user)

- [x] "Made by Doug Rosenberg" in the page footer, the sign-in card and the phone menu, leading to a "Who made
      this" section on About (portfolio, custom software, album app). Deliberately not on the tree or the story
      reply page.
- [x] The Photos page says a separate photo album app is coming soon.
- [ ] Link the album app from both places once it can be visited.

---

## Phone menu stayed open (2026-12-25, branch `fix/drawer-closes-on-theme`)

- [x] Choosing Light or Dark mode in the phone menu now closes it, like its other choices.

---

## Slow loading: full-size photos (2026-12-25, branch `fix/small-tree-photos`)

- [x] The tree, the top bar and the person panel now load the 480px small copies. Measured on the live site:
      12 photos came to 12.3 MB for small circles; one was 828 KB full and 37 KB small. The large photo viewer
      still shows the full picture.
- [x] Missing small copies are made in the background (`PhotoThumbnailer`) when the site starts and after a
      photo is saved, each under 100 KB.
- [ ] After deploying: time a first visit on a phone.

---

## Form boxes and story people (2026-12-25, branch `feat/field-titles-story-people`)

- [x] Fixed (2026-12-25, branch `fix/cursor-jumps-back`): on a slow connection, clicking a box and moving to
      the next one quickly pulled the cursor back, so part of a last name landed in First name. MudBlazor asks
      for focus when a box is clicked, and the request arrived late; `ftUtils.js` now ignores a request to
      return to a box just left.
- [ ] `ANewMothersChildren_...` (desktop) failed once on GitHub (2026-12-25, PR #235): the pop-up's "Last name"
      was empty. That test fills boxes without clicking, so the fix above may not cover it. Not reproduced.
      Seen again 2026-12-27 (phone, local, six browser suites at once); 8 of 8 passed when repeated.
- [x] A Photos page (branch `feat/photos-page`, 2026-12-25, asked by the user): every family photo in one place,
      who is in each, tap a name to see only theirs, and add one saying who is in it. "Who's in it" now searches by
      typing instead of one long list.
- [x] Photos page for thousands of photos (branch `feat/photos-views`, 2026-12-25, chosen from five mock-ups): a
      Gallery / List switch (the choice is remembered), one menu per photo, 48 to a page, search by name or caption,
      order by date added, "Without a caption", and small copies of pictures, made the first time each is shown.
- [ ] Photo search and filters are not indexed. Revisit if the page feels slow with a large collection.
- [ ] Photos with nobody named yet, so relatives can help work out who is in old pictures. Needs rules for who
      may see them.
- [x] Edit a photo (branch `feat/photo-editing`, 2026-12-25, after an old photo went in upside down): "Rotate or crop"
      on each photo turns, mirrors, crops, sets brightness and contrast, or makes it black and white. The upload is
      kept and "Back to original" returns to it. For the uploader or an admin.
- [x] Fixed on the way: the security header blocked `blob:` images, so photos were never shrunk in the browser
      before upload (the server still cut them to 2000px).
- [x] Every box, dropdowns too, is a complete rectangle with its title above it and an example inside. None
      uses MudBlazor's `Label`, which sits in a gap cut in the border. `FieldTitleTests` keeps it so, and every
      box now has a name for screen readers.
- [x] Edit story can say who a story about a typed name is about, and tag others in the same save. "Tag people"
      on the story's page does it too. A story already about someone can't be moved to someone else.
- [x] Fixed on the way: the "Drag to explore the tree" hint sat on top of dialogs, and on a phone covered the
      life event form's Save.
- [x] Fixed on the way: the Records tab listed the document groups ("Vital records", "Immigration"…) on the page
      under the dropdown.

---

## Has died, date not known (2026-12-25, branch `feat/died-date-unknown`)

- [x] A tick box on Add and Edit person marks someone as died without a date (migration `AddPersonHasDied`).
      They stop counting as living and no age is shown. This was the review's last High finding (B1).
- [ ] After deploying: tick it for the undated ancestors. Nothing is ticked automatically.

---

## Loading screen jitter (2026-12-25, branch `fix/loading-screen-continuity`)

- [x] Fixed leaves and hills jumping when the second loading screen replaced the first: it restarted the
      animations, and now carries on from where the first had got to.
- [x] Faster loads (measured by eye on the live site under v5: 10 s the first time after a deploy, 3 s after).
      Done 2026-12-25 (branch `perf/share-layout-search`): one search is shared by everyone signed in.
- [x] Done 2026-12-25 (branch `perf/background-layout-search`): the site works the layout out when it starts
      and 3 seconds after people or relationships are saved (`LayoutWarmer`). The search took 1.9 s for the
      live tree on the dev machine against 8 ms remembered; the live server is slower.
- [ ] After deploying: time the first load again, and look for "Tree layout worked out ahead of time" in the logs.

---

## Crossing lines after new people were added (2026-12-24, branch `feat/layout-search`)

- [x] Fixed the tangle in the newest layout (v5): the lines drawn weren't the ones the engine had scored,
      and changed with who was clicked. The live tree goes from 8 crossings to 1 (ADR 004, "Drawing what
      was scored").
- [x] Made v5 the frozen best, the family's layout (branch `feat/layout-v5-best`, 2026-12-25).

---

## Writing a story, and adding people as you go (2026-12-24, branch `fix/story-form-and-detail`)

Found live 2026-12-24 while a story was being written.

- [x] Fixed the "who is it about?" box: a name typed quickly lost its first letters, leaving the box with Tab
      cleared the name without a word, and the list could open by itself over the form. Every person box in
      a form is now one component, `PersonPicker`: what you type stays, and it says when nobody is chosen yet.
- [x] "Anyone else in this story?" can be searched. It was one long list, seen once with its outline drawn
      over the box below. That drawing fault was never reproduced; the control it happened in is gone.
- [x] "Add someone new" is in every person box on the person form, stories, story invites and life events.
      It asks for a name and optionally a birth date, plus how they are related where the box doesn't say.
      They join the tree only when the form is saved. A name like one already on the tree asks first.
- [x] Each story has its own page, `/stories/{id}`; the Stories page shows the start of each. The author or an
      admin can edit or delete it there.
- [x] A child added from a parent's form can be linked to the parent's partner in the same save: tick
      "… is also …'s child" (branch `feat/also-their-child`). Not ticked unless you tick it, and only offered
      for a newly added child with no other parent.
- [x] On a story's page, its author or an admin can tag people without opening Edit ("Tag people"), and
      tagged people's names in the text are links. Full and maiden names, and a first name only one tagged
      person has (branch `feat/also-their-child`).
- [x] Admin › Stories and Admin › Users add someone new in the same small box as everywhere else, without
      leaving Admin (branch `feat/admin-quick-add`). On Stories they are then chosen, ready to link.

---

## Approximate dates (asked 2026-12-24)

- [x] Births and deaths (branch `feat/approximate-dates`): type "1920", "about 1920", "March 1920" or a
      full date, or pick one from the calendar. How exact it is is stored beside the date, so no screen or
      export shows an invented day. Ages worked out from such a date say "about".
- Decided 2026-12-24: dates saved before this are not converted. 1 January still reads as "only the year"
  until someone types the date again; a birthday really on 1 January is recorded by typing it in full.
- Saves are refused only when no day the dates could mean would work. "About" allows 5 years either way
  after a mother's death; elsewhere it counts as that year, since a parent "about" their child's age is wrong.
- [x] Fixed on the way: a refused save no longer clears what had been typed into the person form, and a baby
      who was born and died in the same year can be saved with the years alone.
- [x] A baby who died on the day they were born can be saved with both exact dates (branch
      `fix/born-and-died-same-day`, 2026-12-24). Only a death before the birth is refused. Someone who died
      before their first birthday reads "Lived less than a year" (or "a day") rather than "Lived 0".
- [x] Flaky test `DeletedTabTests.RestoringOneRow_...` (branch `fix/flaky-tests`, 2026-12-25): it clicked
      without waiting for the click to finish. It now waits, and still fails if a restored row is removed.
- [x] Flaky browser test `ANewMothersChildren_...` (same branch): a real bug, not the test. After picking
      someone, the person box went on writing empty text into itself, so on a slow connection the next
      name lost its first letters ("Ida" became "a") or vanished. Each pick now gets a new box, which
      takes the cursor. `SlowConnectionTypingTests` delays the server by 250 ms and fails without the fix.
      Letters typed in the moment before the new box arrives are still lost.
- [x] Marriages (branch `feat/marriage-dates`): each spouse and former partner on the person form has a
      "When did they marry?" box. The person panel says when, and the GEDCOM export carries it.
- [x] Life events (branch `feat/life-events`): see below.

---

## Life events (2026-12-24, branch `feat/life-events`)

- [x] The person panel has a "Life" list in date order: birth, marriages and death from where they are
      already stored, plus moves, military service, graduations, bar and bat mitzvahs, work and "something
      else". One event can name several people, so a family's move is entered once.
- Decided 2026-12-24: permissions follow photos. Any member may add one and change or delete their own; an
  Editor or Admin may change any. Births, deaths and marriages are never stored as events.
- [x] "On this day" marks graduations and bar and bat mitzvahs of living people, when known to the day. The
      other kinds never come up unasked.
- [x] The Data check reports an event dated before someone in it was born, or after they died.
- [x] Life events are in the GEDCOM export (2026-12-24, branch `feat/gedcom-life-events`), on each person in
      them, with the others named in the note. Graduations and bar and bat mitzvahs have their own tags; the
      rest are general events, since GEDCOM's nearest tags would claim more than was recorded.
- [x] Fixed on the way: a long note no longer gets a line break every 200 characters in the export.
- [ ] Maybe: attach a story to an event. `Story.EventId` exists but nothing uses it or checks it.

---

## Stories with several people (2026-12-24, branch `feat/story-people`)

- [x] A story can name others besides the person it is about. It shows on each one's panel, marks each on
      the tree and lists them on the Stories page. Set when writing it, or by an admin editing it.
- The new `StoryPeople` table holds only the others, so no existing story changed and who may see a story
  is decided as before. A deleted main person still hides the story.
- [x] A story invite can ask about several people (branch `fix/story-tags-and-invites`, 2026-12-24). The
      email and reply page name them all, and the story written in reply has them tagged. New table
      `StoryInvitePeople`.
- [x] Fixed: in "Add a story", the people tagged so far vanished when the main person was taken off or "not in
      the tree yet" was ticked. They stay now, and it says when they can't be kept.

---

## On this day (2026-12-24, branch `feat/on-this-day`)

- [x] Today's birthdays, and who died on this date, take over the line above the tree, on phones too;
      pressing one opens the person.
- [x] Graduations and bar and bat mitzvahs (2026-12-24, `feat/life-events`).
- [x] Wedding anniversaries (2026-12-24, `feat/marriage-dates`): shown for couples still married and both
      living, when the date is known to the day.
- [ ] Maybe: "coming up this week", so the line has something most weeks.
---

## To think through: inviting someone who isn't a direct relative (2026-12-24)

- [x] Sign-up has "Another relative, or not sure" (2026-12-24, branch `feat/finding-your-place`): they say how
      in their own words, nothing is added, and the owner places them from Admin > Users. Meanwhile they see
      the tree. Close family still joins at once (decided 2026-12-24); the owner gets an email.
- [x] Fixed on the way: sign-up could give a married person a second current spouse.
- [x] Admin fits a phone (its tab list pushed every panel off the screen).
- [x] Sign-up saves the new person, their link and the account in one go, so a failure partway adds
      nobody, and records it in the audit log (branch `fix/signup-saves-together`, 2026-12-25).
- Still the quickest for a distant relative: add them and the people in between first, then invite with
  "Who is this?" filled in, which skips every question.

---

## Warmer invite email (2026-12-24, branch `feat/warm-invite-email`)

- [x] The account invite opens with the welcome screen's greeting, leaves, hills and pill button.
      The story invite email is unchanged.
- [x] 2026-12-24, `feat/long-loading-bar`: the bar is now one long fill that carries on between the two
      loading screens, not a sliding segment.
- [x] Loading screen: the hills bob softly and, after 1.5 seconds, a moving bar shows. Both stop with
      gentle motion off or reduced motion.

## Later, from the UX/UI overhaul (2026-12-24)

- [ ] Once the look is decided: write down the visual standards and move colours, type, corners and
      buttons into one shared CSS tokens file. Deliberately not now.
- [x] Tabs already open now say "ArborKin is updating" during a restart and reload by themselves when
      it is back, without the yellow error banner (branch `feat/updating-screen`, 2026-12-25).
- [ ] Still open: a page of our own for someone who arrives during the restart after a deploy (visitors see "502" for up to a minute or so).
      Azure's custom error pages need a Premium plan; a service worker could cover returning visitors
      for free.

---

## Easier "who are you?" after sign-up (2026-12-24, branch `fix/welcome-questions`)

- [x] The questions open by themselves. People with the newcomer's name are offered as buttons, there
      is an "I'm not sure", and the dialog has the welcome screen's hills and type.
- [x] Nobody can claim someone who has died (hidden from the list and refused on save).
- [x] Removed the pointer to a Settings control that doesn't exist and the promise of automatic story
      linking. Fixed the sign-up page's privacy link and the box around page titles.

---

## Diagrams on the invite paths page (2026-12-24, branch `feat/invite-diagrams`)

- [x] A map of every way in, and a flowchart of the "who are you?" questions, drawn in HTML and CSS.

---

## Hills rise on the loading screen (2026-12-24, branch `feat/loading-hills`)

- [x] The three ridges rise into place behind the growing leaves and end where the tree's hills are.
      Still for a return to the tree, with gentle motion off, and under reduced motion.

---

## Tests run once per pull request (2026-12-24, branch `chore/ci-once`)

- [x] CI runs for pull requests and for pushes to master, no longer for every branch push as well. A
      branch without a pull request is not tested until one is opened.

---

## IP address and town on the Users tab (2026-12-24, branch `feat/device-location`)

- [x] Admin › Users (super-user only) shows each device's latest internet address and town, kept 90
      days. Town from ipwho.is, asked only when an address changes. The privacy page says so. This
      reverses the earlier "never the network address" rule, on the owner's decision.

---

## The front door (2026-12-24, branch `feat/front-door`)

- [x] An account invite sent from Admin › Users now opens on a welcome ("Hello, …. … saved you a
      place.", how many people are on the tree, one button) before the sign-up form. No relative's
      name or photo appears until they are in. Invites sent before this have no sender recorded and
      open on the form as before, as do story contributors.
- [ ] Local weather on the canvas, off until chosen: use the US National Weather Service (chosen
      2026-12-24; free, no key, US only). See "seasons" below.

---

## Invite paths page (2026-12-24, branch `feat/invite-paths`)

- [x] `/invite-paths`, for Admins, Editors and the super-user (avatar menu and phone menu): every way
      in, the "who are you?" questions, and where they go wrong.

Found while mapping them; each needs a decision:

- [x] The "No / not sure" message no longer points to Settings.
- [x] The older story-subject path no longer promises the story links automatically.
- [x] "Who are you?" leaves out people who have died, and the server refuses them.
- [x] A newcomer can say "another relative" and is placed by the owner (2026-12-24, `feat/finding-your-place`).
- [ ] Any member can send a story invite, which leads to an account without the super-user.

---

## Phone check after the immersion deploy (2026-12-24, branch `fix/phone-zoomed-out`)

- [x] "Back to me" also appears when the tree is zoomed too small to read.
- [x] The years down the left step aside instead of running through a person or their name.
- [x] A 1 January birth or death date shows as just the year, in the person panel and on the People
      page, since that is how year-only dates were typed in. Display only. A real 1 January birthday
      loses its day until "just the year" dates exist. (2026-12-24, `fix/first-of-january`: such a date
      no longer brings the birthday bird on 1 January or a "Born this month" fact through January.)

---

## Assumed lifespan (2026-12-23, branch `feat/assumed-lifespan`)

- [x] Someone with no death date, born more than 100 years ago, shows as having died with an age of
      100, and the person panel and People page say so. Display only: nothing is stored, and the CSV
      export keeps what was recorded.

---

## The tree's edges (2026-12-23, branch `fix/pan-limits`)

- [x] The tree can no longer be dragged to a blank screen: someone always stays in view.
- [x] The facts banner is a pill; its full-width blur cut a strip through people behind it.
- [x] Soft glow round the night moon.
- [x] A "Back to me" button appears when your own leaf is off screen or the tree is centred on
      someone else (branch `feat/back-to-me`). The opening view also sits a little farther out (at most
      1.1x, more room above and below).

---

## Immersion ideas, first two (2026-12-23)

From the "ArborKin immersion ideas" mock-up: the aim is that a relative who is bad with computers
finds their own family within one tap.

- [x] Story marks (branch `feat/story-marks`): a gold bookmark on anyone with an approved story;
      tapping it opens the drawer at the stories. Also fixed: the add-photo badge on the tree never
      worked, because the canvas captured the click to pan.
- [x] Story text in the drawer is 16px, was 12px (branch `feat/back-to-me`).
- [x] "How am I related?", words (branch `feat/how-related`): the person panel says it under the
      name ("Your mother's cousin"). Rules and cases in `Kinship` and `KinshipTests`.
- [x] A drag that starts on a person now moves the tree; a tap still opens them (branch
      `fix/drag-from-people`).
- [x] "How am I related?", picture (branch `feat/show-path`): "Show me on the tree" in the person
      panel fades the others and draws a gold line from you to them, until Done.

---

## UX/UI tidy-up from the 2026-12-22 re-score (branch `fix/uxui-86-to-88`)

- [x] N4: About and FAQ say .NET 11 and C# 15; About's chips share one quiet style.
- [x] N5 (app bar half): dark mode gets a dark glass bar. The pale People search box is unchanged.
- [ ] Look at both live in light and dark, then re-score.

---

## Night on the tree, and seasons later (2026-12-22, branch `fix/dark-mode-night-moon`)

- [x] Dark mode's tree is a navy night with pale warm leaves and a small moon (idea 5 of the
      small-upgrade list). The People search box is no longer pale in dark mode.
- [ ] Seasons on the canvas (idea 4), Doug's wish: **off until chosen in Settings**. Maybe later,
      follow local weather and daylight. Decide first: sunrise and sunset can be worked out in the
      browser from a rough location, but weather means sending a location to an outside service,
      which needs the viewer's consent and a line on the privacy page.

---

## Settings is a gear, and in the avatar menu (2026-12-22, branch `fix/settings-gear`)

- [x] The sliders icon read as something else and matched the phone button that opens the tree
      controls. The app bar and phone menu now use a gear, and the avatar menu lists Settings.

---

## Leaf motifs (2026-12-21, #169, deployed)

Inspired by the cut-paper board book in the design-inspiration note (principles only, none of its art; photos stay out of the repo). Four of the eight ideas in the "ArborKin: small upgrade ideas" artifact:

- **1. Leaves for people without photos.** `.person-node--leaf`, five `--ft-leaf-tint-0…4` colours picked by id. The user chose the palette on 2026-12-21 from the mock-up header: deep green `#3F6F3A`, yellow-green `#8DB26B`, gold `#E0A93B`, teal `#2F6B5A`, burnt orange `#C97B3A` (so it is no longer greens only; the colours are by id and carry no meaning), each with an initials ink token. The pick hashes all 16 id bytes, because the first version read one byte and gave one colour to 53 of 68 leaves on the dev tree (`PersonNodeLeafAndBirdTests.LeafColours_SpreadEvenly_EvenWhenIdsShareTheirLastByte`). About half the leaves lean the other way (`person-node--leaf-flip`, by id) so a canopy doesn't read as one stamp.
- **2. The tree grows in, once a day.** The loading splash is now leaf-shaped but still. The first time the tree page loads each local day (`localStorage` key `ft-leaf-intro`, `leaf-intro.js` sets `.ft-leaf-intro` on `<html>`), the real tree draws its lines and then each person and their labels grow in, focus person first, then outward (`GrowIn.Delays`, spaced so the last has landed within 4 seconds; `--d` on each node). `FamilyTreeCanvas` calls `ftLeafIntroSettle`, which removes the class 4.5s later. Skipped under reduced motion and in automated browsers (`navigator.webdriver`, so the E2E suite is unaffected). The glass blur on nodes is off while it plays. Not tested on a phone with hundreds of people; if it janks, animate only the ~40 nearest the focus person.
- **First-load zoom capped at 1.5x** (was 2.5x, `canvas-interaction.js`): a family of three or four filled the whole window. This affects the live site for small trees too.
- **3. A welcome for the empty tree.** Bare trunk and one dashed leaf on the "Your family tree" empty state.
- **7. A bird on birthdays.** `Birthday.IsToday` plus `.person-bird`, living people only, on the viewer's own date.
- Checked in a real browser on the local dev tree (leaf shape, bird perch, empty-tree sketch). The loading leaves were checked in tests only, not seen animating. The SVG export got leaves later (#177).
- **Light breeze (2026-12-21, #170, deployed).** Every 20 seconds one generation's photoless leaves sway (`ftBreezeStart` in `ftUtils.js` adds `.ft-breeze-go` to one row, the next row the next time, round and round, so only one row ever moves). A gust crosses the row left to right over 6 seconds (`Breeze.Delays` sets `--b`); each leaf swings a few degrees on its stem (pivot at its bottom pointed corner), past rest and back, settling over 5s with a faint blur at the peaks (slowed and softened at the user's request, 2026-12-21; the ribbons are blurred 3.5px), with a soft brightening (the leaf's own green, `--ft-breeze-lift` toward white) that fades with it; each leaf's swing is 0.7 to 1.3 times the base angle by id (`--amp`). The leaf also leans slightly toward and away from the viewer (3D, `perspective(500px)`), and two faint twin ribbons (chosen by the user from five swoosh mock-ups) cross the row with the gust (`ftBreezeRibbons`, a short-lived overlay appended to the node container). A first try turned each leaf a quarter turn (z-axis flip); it read as a flip, not a breeze, so it was replaced. Never the focus person, off while the grow-in plays, when the tab is hidden and under reduced motion. Brightness only, no hue change, so it can't be read as meaning something. A first version ran every row on a staggered 20s CSS loop and, on a 12-row tree, had up to 14 leaves turning at once across several rows; the JS timer fixes that. Open questions: does it distract from reading the tree, and does an always-on animation cost battery or smoothness on a phone with a big tree? Decide after living with it; to remove, delete the `ft-breeze` block in `app.css` (the `--b` and `--tint` styles are harmless).
- Left for later from the same list: 4 seasons on the canvas, 5 night mode with a moon, 6 a tree that fills in, 8 hills behind the canvas.

## SVG export draws leaves (2026-12-21, branch `feat/svg-export-leaves`)

- [x] `SvgExportService` draws a person with no photo as a leaf (same shape and `LeafColorIndex`/`LeafLeansTheOtherWay` as the tree) in the five leaf colours (hex copies of the app.css tokens, a test keeps them equal); a person with a photo is still a circle (UX/UI review L3). The focus person keeps the theme's focus fill but takes the leaf shape. The export shows no photos at all, only initials. Looked at one export in a browser.

## FAQ: what the leaf colours mean (2026-12-21, branch `docs/faq-leaf-colours`)

- [x] **Gentle motion setting** (UX/UI review L1, same branch because the FAQ mentions it): a third Settings switch, default on. Off stops the breeze, the daily grow-in, the loading animation and the bird's hop (`data-motion="off"`, key `ft-motion`, applied before first paint by `leaf-intro.js`); it works on top of the OS reduced-motion setting, which was the only off switch before.
- [x] Added "Why are some people leaves, in different colours?" to the FAQ's Getting started section (UX/UI review L2): the colour is picked from five by id, means nothing, a photo turns the leaf into a circle, and Settings can turn leaves and motion off. `FaqLeafTests`.

## Loading and reconnect screens get motion (2026-12-21, branch `feat/loading-motion`)

- [x] **"Opening your tree"** (`TreeLoadingSurface`): the sketch is bigger (up to 440px), its leaves wear the five app leaf colours, grow in one at a time, the lines draw themselves, then the leaves sway slowly and the caption breathes. Home's copy (`Resumed`) skips the grow-in so the swap from the splash isn't replayed. Reduced motion shows it still.
- [x] **Reconnect card** (Doug's screenshot of "Connection lost"): the spinner is three bobbing leaves, the satellite and hourglass emoji are a drooping leaf, the buttons are readable pills (`--ft-reconnect-btn-bg/ink`, light and dark) with no stray gap.
- Seen in a real browser on the dev site (injected shell markup, so the timing against a real connect wasn't). Not seen on a phone.

## Settings: the viewer's look (2026-12-21, branch `feat/settings-experience`)

- [x] **Settings page** (`/settings`, in the nav drawer and as a tune icon in the desktop app bar). `ViewPreferences` keeps two choices in this browser's `localStorage` (like dark mode, not per account) and puts them on `<html>` as `data-leaves` and `data-years`; `leaf-intro.js` sets both before first paint.
  - **Leaves** (default on). Off is the plain look, the app as it was before the leaf motifs: photoless people are tinted discs again, and the breeze, daily grow-in and birthday bird are off.
  - **Years down the side** (Hidden / Faint / Clear, default Faint). Faint is 10px at 40% opacity with no backing; Clear is the old size and colour. Why: on a phone at a wide zoom-out the decade labels keep their size while the tree shrinks and pile into names (seen on the live site 2026-12-21).
- Phone look, 2026-12-21 (Doug's Galaxy screenshots): the breeze reads well on mobile; cut-off nodes at the edges and the collapsed toolbar are liked as they are. Still open: the Save bar on a long form can sit over the next field.
- Not done: the settings are per browser, not per account; the loading sketch and SVG export stay leaf-shaped/circles regardless.

## Layout warning and quieter local runs (2026-12-21, branch `feat/layout-warning`)

- [x] **Extra warning when the layout is janky.** `LayoutHealth.Check` (overlaps, a person between a couple's partners; the same two rules the layout tests call "sound") runs in `FamilyTreeCanvas.OnParametersSet`. `LayoutWatch` queues one Problem (Admin > Problems, names the people) plus an email per distinct problem per 24h; the email says only that the tree looks wrong. Own throttle window, so an error mail doesn't swallow it. Not checked: crossings, long lines, children above parents (quality scores, not faults).
- [x] **Local runs no longer email.** About ten "something broke" mails over a few days were most likely from local runs: a Development run has the developer's real SMTP in user secrets and logs an Error when Azurite lacks a photo blob (seen in this session's dev log). `ProblemWriter` now skips the email when the host is Development; reports are still stored. Not confirmed against the inbox.
- Not done: the same check for the Development-only upload-failure mail (`UploadFailureReporter`).

## Layout check: a woman with three husbands who gain parents (2026-12-21)

- [x] Doug's worry: does every added node land in a sound place when a woman's several husbands each gain parents? Test `FamilyTreeLayoutTransitionTests.WomanWithThreeHusbands_WhoGainParentsOneByOne_...` (made-up family; the real one is private): Sarah with three husbands (two ended, one current), a child by each, then each husband gains two parents and a brother in turn, checked after every step under ascending and descending ids. **`TimelineLayoutEngine` (what the family sees, `TimelineBest` v4) passes:** nothing overlaps and her children stay under her. A husband can sit more than a spouse-width from his own parents because he is anchored beside his wife; that is not asserted.
- [ ] **Archived engine only (frozen, not the family's):** once a husband's parents have a second child, the brother is drawn on top of his father or mother. Skipped in the archived run with this pointer; still runs against the prototype.
- Not covered: the real family's exact shape, and a husband whose parents are themselves already placed elsewhere (a cross-root marriage).

## Resume here (2026-12-19)

- [x] Record which devices family members use (2026-12-19, `feat/track-devices`). Each signed-in
      page load notes a label such as "iPhone · Safari" with first and last seen, shown in Admin ›
      Users; the privacy page says so. An iPad in its default desktop mode reads as a Mac. Nothing
      is recorded before the deploy. `AppUser.LastLoginAt` was never written by anything; it is no
      longer read (drop the column with a later migration).
- [x] v4 made the best version and released (2026-12-19; #158, #159). The family's site is on
      `TimelineBest`, so the deploy moves them from v2 to v4. Doug still to check it on a phone.
- [ ] Growth test (2026-12-19): invented descendants under two half-brothers took the live tree
      from 54 to 104 people. Branches stayed together (crossings 1, v2 had 4), but the sibling
      bar ran through their half-brother, existing people changed sides as generations were
      added, and a layout took about 1 s on the dev machine (v2 0.1 s). Fix the bar first.

  **Looked at 2026-12-22, not fixed: needs a decision.** The router ranks "lies along another
  line" above "passes through a person". Across the fixtures and 400 generated families,
  sibling lines pass through people 65 times. Ranking people first cuts that to 1, but lines
  on top of each other rise sharply (generated merged lines 475 to 631, realistic-ego-centred
  0 to 2). Three middle rankings leave 19 to 54 and worsen crossings and merged lines. Adding
  higher bar heights alone changed nothing. Nothing was changed, since each option fails the
  ratchet. Worth trying next: choose all sets' heights together, not one set at a time. The
  growth-test family wasn't saved, so this was measured on other families. Any fix lands in
  `Timeline`; the family sees the frozen `TimelineBest` until a new version is cut.

---

## From a family call (2026-12-23)

Questions a relative raised in a first hour-long call. They are worth answering for anyone invited.

- [ ] **How does it compare with Ancestry?** Write a short, honest answer (FAQ or About): a private,
      invite-only family tree with stories, not a records search or DNA service.
- [ ] **Will it still be here in years?** The GEDCOM export (Dashboard) carries people, relationships
      and biography notes, but **not stories or photos**, so a family can't yet take everything with
      them. Add a full export (GEDCOM plus stories and photo files), and say in the FAQ what happens to
      the data if the app is ever shut down. Database backups are still 7 days only (see the backups item).
- [ ] **Mass GEDCOM import (the eventual goal).** Still off on purpose
      (`docs/FutureFeatures/bulk-import-deactivated.md`, written before `TimelineLayoutEngine`; re-check
      its reasons against that engine). The read-only "GEDCOM comparison tool" below is a safe first step.

---

## Test the layout on other families' data (2026-12-23)

Entering people by hand finds edge cases, but only the shapes our own family has.

- [ ] A converter from a GEDCOM file to a layout test fixture (`LayoutFixture` JSON), so a relative's
      file can be drawn locally and checked **without importing it into the live tree**. Real files list
      living people: output goes only in the gitignored `LayoutQuality/Fixtures/private/`, never into a
      commit, chat or artifact. The next step toward mass import.

---

## Look and feel: a better default, room to play, then posters (2026-12-23)

The bar: a sceptical older relative starts using it because it is beautiful and easy.

- [ ] **A slightly better default look.** Easy first: nobody should need Settings to get it.
- [ ] **One place in Settings to play with the look** (off until chosen): motion and activity, weather and
      seasons, extra flair, backgrounds, and layout choices. Builds on the leaves, Gentle motion and
      decade-label switches, and respects reduced motion. Local weather would send a location to an
      outside service, so it needs consent and a privacy-page line.
- [ ] **Rolling hills background**, the direction Doug likes for these options (idea #8 in the artifact
      "ArborKin: small upgrade ideas", https://claude.ai/artifact/d89a30bc-cb94-40cd-ae99-7e5722283402).
      First background to offer in Settings; needs a dark-mode version and should print on a poster.
- [ ] **Poster export**, using the same choices: what someone designs on screen is what prints.
- [x] Returning to the tree from another page no longer flashes the loading sketch: the page
      cross-fades, only the green shows unless the wait passes 0.6s, and the tree fades in
      (2026-12-23, branch `feat/smooth-return-to-tree`).

---

- [x] Night theme, after seeing it on the live tree (2026-12-23): the moon moved to the top left, and the
      teal leaf, which read as blue on navy, is olive in dark mode (branch `fix/night-moon-leaves`).

- [x] Faint layered hills are the default background, day and night (2026-12-23, branch
      `feat/hills-background`). Deliberately no sun, clouds, birds or cartoon trees: the mock-ups with them
      read as a children's book. Keep scenery quiet; photos and lettering carry the character.

- [x] Removed the faint stripes behind each generation (2026-12-23): they were only as wide as the tree,
      so their edges showed against the hills. Decade labels stay.

## Enter just a year (asked by Jillian, 2026-12-19)

- [x] (Done 2026-12-24, "Approximate dates" at the top of this file.)
      Let someone enter a year alone for a birth or death date, when they don't know the day.
      Dates are `DateOnly`, so this needs a stored "year only" flag: saving 1 January would invent
      a date, which the app must never do. Then check everything that reads a date: the form, the
      drawer, ages, `PlausibilityRules` (compare by year only), the Data check and the export
      script. The tree already places people by year.

---

## Editor role, for a trusted researcher (asked for 2026-12-16)

A cousin testing the app couldn't edit relationships or birth dates (Members edit only their own
record), which blocks any bulk correction. Plan approved 2026-12-16: an Editor may edit anyone in
the family and add, end or remove relationships; may not delete people, moderate or see Admin.

- [x] Step 1: edits record old and new values, shown in Admin › Audit log (branch `feat/edit-history`).
- [x] Step 2: the Editor role (`AppUser.Role` enum replacing `IsAdmin`), granted by the super-user in
      Admin › Users (branch `feat/editor-role`). Migration checked on SQL Server: Admins stay Admin.
- [x] The person drawer showed Delete to everyone, though only an Admin may delete (the server refuses).
      Fixed 2026-12-17: hidden unless the viewer is an Admin or the super-user
      (`PersonDetailDrawerTests.DeleteButton_ShownOnlyToAdminAndSuperUser`). Found 2026-12-16.
- [ ] The write-path fuzz harness still runs only as an Admin: its sessions delete and restore, which an
      Editor may not. An Editor variant would need those steps to expect a refusal.
- [ ] Make the cousin an Editor once both are deployed.

---

## Living without a death date (found 2026-12-16)

- [x] The tree banner called a man born 159 years ago the oldest living member. It now treats anyone
      born more than `PlausibilityRules.MaxLifespan` (110) years ago as not living (branch
      `fix/banner-oldest-living`).
- [ ] The same assumption is still in the Dashboard's living count, the People page's "living" filter
      and age column, and the person drawer's "Age". Undated ancestors also still count as living.

---

## Edit person: photos and Save (found 2026-12-14)

- [x] The chosen profile photo saves at once, like the upload itself. Before, the card said it was set
      but it was lost unless "Save changes" was pressed (2026-12-14, branch `fix/edit-page-photo-save`).
- [x] Cancel and Save are pinned to the bottom of the window on Add and Edit person.
- [x] Restyled the buttons: pills, lit bevel on the main action, turning ring on Invite (Delete is a quiet red outline, decided 2026-12-15), a green wash on the nav and toolbar icon buttons, and a glassier person panel
      (2026-12-14, branch `feat/button-style`; choice: https://claude.ai/artifact/MHrKp7TisMcRPtuEFqKSGK).
- [ ] Look at the date picker, dialogs, dark mode and the phone layout by hand with the new buttons.
- [ ] Maybe: two columns on desktop, to shorten the page.

## Ideas from 2026-12-15 (not started)

- [ ] **GEDCOM comparison tool.** A distant cousin (41, reached out to Doug's mother about Ancestry.com,
      befriended on Facebook) could be a first outside tester and may share her Ancestry export. Build a
      read-only "compare a GEDCOM file to our tree" that lists people and relationships she has that we
      don't, and conflicts, without importing anything (bulk import stays off on purpose, see CLAUDE.md,
      "Bulk Import: Deactivated"). Her file lists living people: never commit it (the repo is public) and
      don't paste it into chats or artifacts. Treat Ancestry trees as leads, not facts. Don't copy DNA
      match data or record images (their terms).
- [ ] **A person's stories from their detail page**, with a clickable link in the Edit person page.
      The side panel already lists a person's stories under "Stories"; decide what is missing (a page
      of all their stories? a link from Edit to it?) before building.
- [x] **A photo can show more than one person** (2026-12-15, branch `feat/photo-multiple-people`). `MediaPeople`
      join table (migration `AddMediumPeople` backfills one row per photo), "Who's in it" on each photo tile, and
      the design note `docs/FutureFeatures/photo-multiple-people.md`. Since merged: `MediaPeople` is on `master`.
- [ ] Offer the "who's in it" picker on the upload screen itself, not only after upload.

---

## Next up (2026-12-12)

In order. Details are in the sections below.

**Ship the privacy page**
- [x] Merged #143 (privacy page) and #144 (zoom and toolbar), deployed 2026-12-12.
- [ ] Set `Privacy__ContactEmail` on App Service (Gmail is fine for now).

**Turn on Google sign-in for relatives**
- [ ] Google Auth Platform (project `arborkin`) > Branding: home page, privacy link,
      authorized domain. Then Audience > Publish app.
- [ ] Try a second Google account with no invite: it should be refused.

**Check what was deployed 2026-12-11**
- [ ] Six wrong logins from one network are refused; another network still gets in.
- [ ] App Service runs .NET 10.0.16 or later.
- [ ] Photo viewer: Photos page and person drawer, on a phone in both orientations.

**Before inviting one relative**
- [ ] Remove the test accounts, invites and test people from production.
- [ ] Add some photos.
- [ ] Invite one person with "Who is this?", at the address they will sign in with.

**Then: the story invite, tested on Sarah** (see "Story invite for Sarah")
- [ ] Phases 1-4, before sending her anything.

**Later**
- [ ] Strip location data from uploaded photos (then update `/privacy`).
- [ ] Azure phase 1 in Bicep: budget with an email alert first.
- [ ] Find which service made the refunded charge.
- [ ] Dismiss the six ImageSharp alerts as accepted risk.
- [ ] README: reset-email cap, `/health`, HSTS.
- [ ] Decide on `feat/photo-thumbnails` (pushed, no PR).
- [x] Upgrade to .NET 11 (the projects target `net11.0` and are deployed; checked 2026-12-22).

---

## Security and Azure Well-Architected plan (2026-12-10)

From a review of the code and live settings on 2026-12-09 (OWASP Top 10:2025 and the Azure
Well-Architected Framework). Not a penetration test; app setting names and the database login
could not be read.

**1. Code (branch `fix/security-hardening`)**

- [x] Fixed: the login limit was one counter for the whole site, so five requests blocked every
      password sign-in. Now five per 15 minutes per client address (`LoginRateLimit`). Check
      after deploy: a sixth attempt from one network is refused while another still gets in.
- [x] Updated .NET packages to 10.0.16 (ASP.NET Core Identity denial of service,
      CVE-2026-136581). After deploy, check that App Service runs the 10.0.16 runtime or later.
      Still flagged: ImageSharp (see Decisions), and two in test projects only (AngleSharp,
      Microsoft.Extensions.Validation).
- [x] Fixed: password reset requests are capped at three an hour per address (the answer on
      screen is unchanged).
- [x] Added `/health` ("Healthy" when the database answers). Still to do after deploy: set it as
      the App Service health check path and point an availability test at it.
- [x] Fixed: GEDCOM export turns line breaks in names and places into spaces (S9).
- [x] HSTS is sent for a year (was 30 days), without `includeSubDomains`. Check the header
      after deploy.

**2. GitHub settings**

- [x] Branch protection on `master` required a check called `ci`, which never reported. It now
      requires `build-and-test` and `e2e-test`, and a pull request with no approval needed.
- [x] Turned on Dependabot alerts and security updates.
- [ ] Deploy with OpenID Connect instead of the stored `AZURE_CREDENTIALS` secret; delete the
      unused `AZURE_WEB_PUBLISH_PROFILE`.

**3. Azure (Doug's go-ahead needed; each changes the live subscription)**

- [ ] Alerts: availability test, HTTP 5xx and response time. The three that `CLAUDE.md` and
      `docs/MONITORING.md` describe do not exist; correct those docs in the same change.
- [ ] Turn on App Service logs (off), and decide on Application Insights (none for ArborKin).
- [ ] Budget with an email alert (none).
- [ ] Database backups: add weekly and monthly retention (only 7 days now).
- [ ] Photos: LRS to GRS.
- [ ] Remove the leftover Query Editor firewall rule on `arborkin-sql`.
- [ ] Managed identity, then Key Vault and password-less storage and SQL.
- [ ] Check which SQL login ArborKin uses; the server also holds other apps' databases.
- [ ] SQL auditing on; decide on Defender for SQL (paid), and correct `docs/security.md`.

**4. Decisions**

- [ ] Two-factor sign-in, at least for the super-user.
- [x] Six Labors license key for ImageSharp: **decided 2026-12-11, not buying one; staying on
      3.1.12.** Dependabot PR #140 (3.2.0) was closed because 3.2.0 also fails the Release
      build without a license (`error: No Six Labors license found`), so CI and deploy cannot
      build it. Accepted risk: the six open ImageSharp alerts. Five are TIFF/histogram bugs
      that cannot be reached (uploads are checked by their bytes and only JPEG, PNG, WebP and
      GIF are decoded; `HistogramEqualization` is never called). One is reachable: the ICC
      profile allocation bug, through a JPEG or PNG upload by a signed-in family member.
      Revisit if uploads open to people we don't know, or if a license or another image
      library becomes worth it. Details: `docs/security.md`, A03.
- [ ] Approval before an unlinked account can claim a person (see 2026-11-26 findings).
- [ ] Separate App Service plan from `customer-intake-backend`, or accept sharing one B1.

---

## Learn from real use: browser and device on problems (added 2026-12-18, not started)

Context: the first real user gave a lot of useful feedback, and Doug wants to keep collecting
it. On 2026-12-18 a failed Google sign-in ("oauth state missing or invalid") emailed "something
broke" and nothing recorded who or what browser it was (App Service logs were off, and
Application Insights collected nothing usable). The Google failure now stores address and
browser in Admin > Problems (`AuthSetup.HandleRemoteFailure`); this extends the idea.

- [ ] Record a browser and device summary on every red-toast problem (`ToastProblemRecorder`)
      and server error: phone or desktop, browser name and version, screen width. Prefer a
      coarse summary over the raw user agent string, so it answers "which phones have trouble"
      without storing more than needed. Needs a `Problem` column and migration, and an Admin >
      Problems filter or count by browser.
- [ ] Decide what to store about the address: none, the full address (as the Google failure
      does now), or only a country or network. Whatever is chosen, say it on `Privacy.razor`
      and keep to the 90-day clean-up in `ProblemWriter.KeepFor`.
- [ ] Show a small "problems by browser" summary in Admin > Problems, so patterns (one
      in-app browser, one old phone) stand out without reading each row.
- [ ] Consider a "send feedback" link for members, so what they notice but that never raises
      a toast (confusing screens, slow pages) reaches Doug too.

---

## Footer and About page (2026-12-12)

- [x] Changed (`feat/footer-and-about`): the page footer is a soft green band with a "Back to
      the family tree" button, links to Stories, About, Questions and Privacy, and the tag line.
- [x] Fixed on About: it called the app "FamilyTree", advertised genealogy import (switched
      off), listed finished work as coming, and promised that deleting an account removes all
      data within 30 days, which nothing does. Its privacy list is now a short paragraph
      pointing at `/privacy`, the one place that states the facts.
- [ ] Decide whether the Venmo "Support this project" box should stay for invited relatives.

---

## Application Insights (found 2026-12-12)

The App Service has Application Insights attached (no code in the app for it), which the
privacy page didn't say. Fixed the wording (`fix/privacy-monitoring`).

- [ ] In the Azure phase 1 work: check what it collects and how long it keeps it. Request
      addresses can include story-invite and account-invite tokens.

---

## Trackpad zoom and lost toolbar (2026-12-12)

- [x] Fixed (`fix/zoom-and-toolbar`), both seen live on a laptop. (1) Every wheel event was a
      10% zoom step down to 5%, so one trackpad swipe shrank the tree to almost nothing. Zoom now
      follows the distance scrolled and stops at 30% (lower only for a tree too big to fit).
      (2) A dragged toolbar or focus card could sit off screen after the window shrank or the
      toolbar grew: its position was only clamped at load and while dragging. Test:
      `CanvasZoomAndToolbarTests` (real browser; failed before the fix).
- [ ] After deploy: swipe to zoom on a laptop trackpad and pinch, check the speed feels right,
      and resize the window with the toolbar dragged near the bottom.

---

## Story invite for Sarah (planned 2026-12-12)

Goal: Sarah, who finds technology hard, writes one memory with no help, on her phone, and
wants to see more. Start after `feat/privacy-page` and `fix/zoom-and-toolbar` are merged and
deployed and Google sign-in is published. Story first, account invite only after she writes.

**Phase 1: walk it as Sarah (change nothing yet)**
- [ ] Send a story invite to a `+test` address. On a phone, screenshot every step: inbox row
      and subject, email, page load, typing, submit, thank-you, account sign-up, first tree view.
- [ ] Repeat with large system text, and by leaving for another app halfway through typing.
- [ ] List every place she could stop or be unsure. Fix in that order.

**Phase 2: fix the page and email** (from reading the code 2026-12-12; confirm in phase 1)
- [x] Don't lose her words: the page is Blazor Server, so a dropped connection or app switch
      may wipe the text. Draft kept in the browser's localStorage as she types (`ftDraft` in
      `ftUtils.js`, keyed by invite token), restored on reload, cleared only after a saved
      submit (2026-12-15, branch `feat/story-draft-saving`). Not yet tried on a real phone:
      confirm in phase 1 by leaving the app mid-sentence and coming back.
- [ ] One box and one button: fill in her name from the invite, drop or hide "Title", larger
      text and controls.
- [ ] Show the question (the personal note) and the photo above the box, not only in the email.
- [ ] Remove dead ends: "No thanks, I'm done" goes to the sign-in card; "See ...'s tree" on a
      used link needs an account she doesn't have.
- [ ] Email: one question, one large button, subject naming Doug and the person.

**Phase 3: close the loop**
- [ ] Email Doug when a story arrives (check whether anything does today), approve it, and
      send her a link that shows it in place.
- [ ] Decide what her first tree view shows: her story and the people she knows, not the
      whole tree. Check where sign-up lands her.

**Phase 4: the six steps, for Sarah**
- [ ] 1. Tell her first: draft the text message; say it may be in spam.
- [ ] 2. One person, one question: pick someone she has feelings about.
- [ ] 3. Something worth opening: a photo of that person she may not have seen.
- [ ] 4. Ask for little: "two sentences is plenty".
- [ ] 5. Reward fast: approve the same day and send the link.
- [ ] 6. One follow-up after a week, with a different question or photo.

**Done when:** a second test person who finds technology hard gets from the text message to a
submitted story without help. Then send Sarah's. Note where she stops, if she does.

---

## Missing photo files in Admin > Problems (asked 2026-12-20)

- [x] A photo row pointing at a file Azure Storage no longer has (`BlobNotFound`) logged two Error
      entries per view with a stack trace and no owner. Now one Warning that names the owner, the
      person id and whether it is a profile photo or a gallery photo (`MediaEvents.FileMissing`),
      listed in Problems, never emailed. Branch `feat/missing-photo-problems`. Tests:
      `MediaAccessServiceTests` (missing profile and gallery file, other failures still Error) and
      `ProblemRecordingTests`. Not checked: the new tests failing against the old code (they
      reference the new event, so they don't compile there).
- [ ] The missing file seen 2026-12-20 (`photo-c5db87cf-...jpg`): after deploy, open Problems to see
      whose it is, then re-upload or clear it.

---

## .NET 11 upgrade rehearsal (planned 2026-12-12)

**Done:** .NET 11 is live (noted 2026-12-22). The unticked steps below are the plan as written.

Practice for the same upgrade at work. Little gain for ArborKin itself: .NET 11 is STS, .NET 10
is LTS, and both are supported until 2028-11-14. Do it after the privacy page and Google
publishing. Branch `chore/dotnet-11` from `master`; **no deploy** until decided at the end.
Write every snag under "Notes for work" as it happens. The risks below come partly from
third-party write-ups: confirm each against Microsoft Learn's .NET 11 breaking-changes pages.

- [ ] 0. Baseline on .NET 10: Release build and all tests, E2E included. Record test counts,
      warning count and `dotnet list package --vulnerable`.
- [ ] 1. Read the breaking changes (runtime, ASP.NET Core, EF Core) against this code:
      `DateOnly` parsing (dates, GEDCOM import), removed Blazor APIs, rate limiting, EF's SQL
      Server compatibility level (assumed 160: check SQL Express, the CI container and Azure
      SQL), `MigrateAsync` on startup.
- [ ] 2. Check that MudBlazor, bUnit, Playwright, Blazored.LocalStorage and ImageSharp 3.1.12
      work on .NET 11. Check whether App Service offers the .NET 11 runtime.
- [ ] 3. Install the .NET 11 SDK (this laptop has up to 10.0.402). Change `TargetFramework`
      in the six `.csproj` files and build before touching any package.
- [ ] 4. Update the Microsoft packages to 11.x, then third-party ones only where needed.
      Regenerate the `packages.lock.json` files.
- [ ] 5. Change `10.0.x` to `11.0.x` in `ci.yml` (two places) and `deploy-web.yml`.
- [ ] 6. Run everything from step 0 and compare. Run the app and try sign-in, the tree, a
      photo upload and the Data check. `dotnet ef migrations has-pending-model-changes`.
- [ ] 7. Update `CLAUDE.md` and `README.md` version lines. Open the PR.
- [ ] 8. Decide: merge and deploy (only if App Service has the runtime), or close the branch
      and keep the notes. Roll back by redeploying the last .NET 10 commit.

Done 2026-12-20 on `feat/dotnet-11` (steps 3-7; steps 0-2 skipped, step 8 below). SDK 11.0.101;
`net11.0` in the six projects, EF Core / Google / Pkcs packages 11.0.1, CI and deploy on `11.0.x`.
Results: Release build 0 errors; Core 479, Web 491 (7 skipped), E2E 32 passed on SQL Server;
`has-pending-model-changes` reports none.
- [x] Deployed 2026-12-20, after one failed attempt (see "Runtime lesson"). arborkin.com now runs
      .NET 11 (STS): `dotnet|11` in the portal, `/health` 200.
- [ ] Not done: the baseline counts (step 0) and the breaking-changes read (step 1).

Runtime lesson (2026-12-20), the one that mattered most:
- Merging does not deploy, but the first deploy of the .NET 11 build to an App Service still on the
  .NET 10 stack took arborkin.com down: `/health` 502 then 503 and stayed down. There is no slot,
  swap or health gate, so the failure was live for about 10 minutes.
- I had not confirmed the runtime first because `az webapp config show` kept resetting the
  connection, and `az webapp list-runtimes --os-type linux` (CLI with updates pending) listed only
  `DOTNETCORE|10.0`. That list was stale: the portal (Configuration > Stack settings) offered
  ".NET 11 (STS)". For work, check the host in the portal, not only the CLI, before the first deploy.
- Rollback needed a deploy from a branch at the last .NET 10 commit (`gh workflow run ... --ref`
  takes a branch or tag, not a SHA), so a `rollback/net10` branch was created. Now that the stack is
  switched, rolling back is two steps: redeploy the .NET 10 commit and set the stack back to .NET 10.
- Order that worked: set the stack to .NET 11 in the portal, deploy `master` straight away, watch
  `/health`. The app restarts on the new runtime first, so expect a short gap (502 for ~15 s).
- Wrong order = outage. Pick a quiet moment and have the rollback branch ready first.

Notes for work:
- The `dotnet-ef` global tool must match: 10.0.12 only warns on EF 11 (`dotnet tool update --global dotnet-ef`).
- `dotnet ef ... --startup-project` with no value crashes the tool with IndexOutOfRange: a typo, not an upgrade bug.
- NU1510: .NET 11 warns that `Microsoft.Extensions.Configuration.Abstractions` and
  `Logging.Abstractions` references are redundant. Removed them from Core.
- The .NET 11 SDK adds Blazor analyzer warnings BL0012, BL0013, BL0016 (about 114 here). Not fixed.
- `packages.lock.json` files change with the package bump and are committed.
- No code changes were needed for the build or any test.
- `ci.yml` hard-coded `bin/Release/net10.0/playwright.ps1`, so the CI E2E job failed at "Install Playwright" (exit 64) until it
  said `net11.0`. Search workflows for the framework folder name, not only `dotnet-version`.
- `E2eAppFixture` also hard-coded `net10.0` when finding `FamilyTree.Web.dll`. Locally the old .NET 10 build was
  still in `bin`, so the first "32 E2E passed" ran the .NET 10 app. CI had no stale build and failed
  ("E2E fixture unavailable"). Fixed: the fixture uses the test assembly's own framework folder.
  After the fix, with the old output deleted, E2E passes 32/32 on a real net11.0 web app.
  Lesson: after a framework bump, delete `bin`/`obj` before trusting a green run.

---

## Privacy page and Google sign-in for relatives (2026-12-12)

Found 2026-12-12: the Google OAuth app (project `arborkin`) is in **Testing** with no test
users, so only the owner can use "Continue with Google". Publishing it is free.

- [x] Added (`feat/privacy-page`): public `/privacy` page, linked from the sign-in card and
      the page footer. Every statement describes what the code does, so change the page in
      the same PR as any change to stored data, visibility or outside services. Contact
      address: config `Privacy:ContactEmail` (`Privacy__ContactEmail` on App Service);
      without it the page says to ask the inviter or use "Contact the admin". Tests:
      `PrivacyPageTests`, `PageAuthorizationTests`. Not yet seen in a browser.
- [x] Doug read the wording and approved it (2026-12-12).
- [ ] Merge and deploy.
- [ ] Choose a contact address and set `Privacy__ContactEmail`.
- [ ] Google Auth Platform > Branding: home page `https://arborkin.com`, privacy link
      `https://arborkin.com/privacy`, authorized domain `arborkin.com`. Then Audience >
      Publish app.
- [ ] Then try Google sign-in with a second account that has no invite: it should be refused.
- [ ] Found while writing the page: uploaded photos keep EXIF data, including location,
      unless the browser's resize happens to drop it. Consider stripping it on the server.

---

## Photo viewer (2026-12-11)

- [x] Added (`feat/photo-viewer`): clicking a photo opens a larger, uncropped view
      (`PhotoViewerDialog`). The tiles on a person's Photos page and the thumbnails in the
      person drawer are now buttons ("View larger: ..."). The viewer shows the caption,
      steps through that person's photos with Previous/Next or the arrow keys (wrapping at
      the ends), and closes with Close or Escape. A photo that won't load is left out of
      the set. Tests: `PhotoViewerTests` (5). Not yet seen in a browser or on a phone.
- [ ] Not done: the drawer's round profile photo isn't clickable; no pinch-zoom; the
      viewer loads the full-size file (the thumbnail branch `feat/photo-thumbnails` is
      separate and unmerged).
- [ ] After deploy: click a photo on the Photos page and in the drawer, step with the
      arrows and the buttons, and check it fits a phone in both orientations.

---

## Lighthouse basics (2026-12-04)

Lighthouse on arborkin.com: mobile 81 / desktop 95 performance, accessibility 88/89, SEO 91.

- [x] Fixed (`fix/lighthouse-basics`): names on every icon-only button, a `<main>` landmark on the
      tree and sign-in layouts, a meta description, and cache headers (`?v=` URLs a year, images a
      week). Not yet deployed or re-measured.
- [ ] Thumbnails for tree circles and photo grids (about 8.5 MB page weight; probably full-size
      photos on a signed-in tree, not confirmed).
- [ ] Allow pinch-zoom (`user-scalable=no`); check on a phone against the tree's own pinch.

## Tree view jumped after a delete (found live 2026-11-29)

- Fixed (checked live 2026-12-04 by deleting a relative who was not the focus person): after deleting a relative from the side panel the tree redrew but the view stayed put, leaving the focus person and most of the family off screen. The canvas now keeps the focus person (or, if they were deleted, the nearest person left) at the same spot and zoom after any redraw. `TreeViewAfterDeleteTests` failed without the fix (moved 186px) and passes with it; the deleted-focus fallback has no test.
- Open: a sibling link drawn as a slanted line passed behind two other people (a test person linked to two siblings with no parents), seen on a Timeline engine. Cosmetic; try reproducing with a made-up family.

- [x] Fixed (`fix/delete-confirm-wording`, 2026-12-04): the confirm box for deleting a person said
      "This cannot be undone", but Admin > Deleted restores them. It now says an admin can restore
      them later. Not checked live.

## "Who is this?" invite walkthrough (2026-11-27)

- [x] Fixed (`fix/invite-prefill-name`): sign-up from an invite that named a person still showed
      empty First/Last name boxes. They are now filled from that person and stay editable. A used,
      expired or claimed invite gives no name. Google sign-up unchanged. Since 2026-11-29 the whole
      journey runs in a real browser on desktop and phone sizes against a local app
      (`InviteForAPerson_PreFillsTheirName_AndOpensTheirTree`); it fails with the pre-fill removed.
      Not covered: the Admin invite form, the email itself, Google sign-up. Not checked live.
- [x] Checked live (phone, before the fix above): the invite skipped "Who are you?" and opened
      the tree centred on the invited person; as that Member, editing their own record was allowed
      and editing someone else's was refused. The used invite left Pending invites.
- [x] Fixed (`fix/invite-prefill-name`): the relationship pickers on Add/Edit Person listed only
      the first 25 names with nothing to say there were more, so a later name looked missing. The
      list now ends with "Type to find more". Checked live 2026-11-28 on the Parents picker.
- [x] Added (`fix/invite-prefill-name`): a Refresh button on Admin that reloads the showing tab;
      the tabs otherwise load once (`AdminRefreshTests`). Checked live 2026-11-28: a new Activity row
      appeared.

## Smoke test findings (2026-11-26)

- [x] Fixed (`fix/member-photos`): a photo the phone couldn't read showed "Upload failed: ...
      NotReadableError ..." on the person form (private browser window; the same photo uploaded in
      a normal Firefox window, cause not confirmed). The form and the Photos page now show a plain
      message and a toast, and email `Ops:AlertEmail` (else `SuperUser:Email`), at most once per
      person per 15 minutes; a too-big file gets its own message and no email
      (`UploadFailureReporter`). A failed record upload is now caught too.
- [x] Fixed (`fix/member-photos`): a Member couldn't choose a profile photo. Any family member now
      can (`SetProfilePhotoAsync`), and deleting a profile photo clears it on the person. The
      rest of a person stays Admin-only. Not yet checked live.
- [x] Fixed (`fix/member-edit-rules`): a Member can now edit their own record (name, dates,
      places, notes, email, gender, profile photo). Family links and deleting stay Admin-only,
      and someone else's Edit page says so instead of refusing on Save. An account that is
      already linked can no longer re-link itself. Not yet checked live.
- [x] Fixed (`fix/member-edit-rules`): any member could delete any family photo or record. A
      Member now deletes only what they uploaded; Admins delete anything. Captions are still
      editable by anyone in the family. Not yet checked live.
- [ ] A newly registered, unlinked account can claim any unclaimed person at the "Who are you?"
      step, and can then edit that record. Use Admin > Users "Who is this?" on invites, or
      decide on an approval step.
- [x] Fixed (`fix/admin-log-times-names`, 2026-11-28): the Audit log, Activity and the Admin
      Dashboard's recent activity showed UTC times (`ToLocalTime()` on the server is UTC) and ID
      fragments. Times, Activity's day grouping and the Dashboard's "today" now use the browser's
      time zone (`ViewerTime`); entries name the person, link, file, story or user
      (`AuditSubjects`), with the ID as a tooltip. Something deleted outright still shows its short
      ID. A family Admin's Dashboard names only their own family. Checked live 2026-11-29 (Dashboard,
      Audit log, Activity list; the Activity detail view not seen).
- [ ] Other screens still call `ToLocalTime()` and so show UTC: Admin > Messages, Users (invite
      and reset expiry), Stories, Imports, and the dates on `/stories`. Move them to `ViewerTime`.
- [ ] Remove the test data: "Testy McTesters" (linked as a sibling of two real people), "Test2
      Test2", their photos, the `+test3` and `+test4` accounts and unused test invites.

## Admin "Problems" list (2026-11-26)

Asked after a member's save was refused and nothing recorded it.

- [x] Built the small version (`feat/admin-problems`, migration `AddProblems`): every red toast
      (who, when, page, person) and every error the server logs (source, technical detail) goes to
      a new table, listed under Admin > Problems for the super-user, in local time, kept 90 days.
      Only logged errors send email, at most one per 15 minutes. Tokens are stripped from pages
      and messages. Checked live 2026-11-27: a refused save was listed with time, user, page,
      person and message. No problem email has been sent yet (only logged errors send one).
- [ ] Later, if the list proves noisy or thin: group repeats, mark as dealt with, name the user on
      server errors.
- Not covered: inline errors, sign-in errors, a dropped connection or a frozen page.

## Photo upload gave no feedback (2026-11-26)

- [x] Fixed (`fix/photo-upload-feedback`): on a phone a person's Photos page showed only "1 file
      selected" while uploading, which read as waiting for a Save button. It now says "Uploading
      your photo…", says that photos save as soon as they're chosen, and drops the chip. The
      desktop wording in the empty state and the "Browse files" pill on touch screens are gone.
      Not yet checked on a phone.

## Phone walkthrough fixes (2026-11-20)

Found by Doug walking the story-invite flow on a real phone, 2026-11-19.
- [x] Fixed the sign-up "Who are you?" step listing people who already have an account (it
      offered the site owner's own record). It now lists only unclaimed people, nothing
      preselected (`LinkToTreeModalTests`). A wrong pick is still fixable by the super-user in
      Admin > Users > Linked person.
- [x] Fixed the People page on a phone: MudBlazor's stacked-card mode pushed values off the right
      edge and showed an empty sort picker. A phone now shows Name, Born and Died in a plain table.
- [x] Fixed the rest of that walkthrough (2026-11-22, `fix/ux-round-phone`):
      - The photo upload boxes (a person's Photos page and the Add/Edit Person form) said "Drop
        photos here or click to browse" on a phone. A touch screen now reads "Tap to choose
        photos": both phrasings are rendered, and `.ft-on-pointer`/`.ft-on-touch` in `app.css`
        pick by the primary pointer (`(hover: none) and (pointer: coarse)`), not by width
        (`TouchWordingTests`).
      - The decade labels on the tree's left edge sat over the leftmost names on a phone. The
        default view now frames the family to the right of a 52px label gutter
        (`canvas-interaction.js`), and each label has a soft backdrop so one panned over a name
        stays readable. Not checked on a real phone yet, and not covered by a test: the E2E
        invitee tree is too narrow to reach the gutter.
      - The invite emails' button broke before its arrow, leaving "→" alone on a second line.
        The arrow is joined with a non-breaking space and the button doesn't wrap
        (`EmailButtonWrapTests`); the in-app links ending in "→" got the same space.
- [x] Added an optional "Who is this?" person to an Admin > Users invite (2026-11-20,
      `UserInvite.PersonId`, migration `InviteForPerson`: one nullable column, no foreign key,
      because SQL Server refuses a SET NULL key here). The invite joins the person's family; signing
      up (email or Google) links the new account to them and the sign-up page skips "Who are you?"
      (`InviteForPersonTests`). It refuses a person who already has an account or an open invite,
      and a claim that went stale is skipped, never stolen: the account just gets the ordinary
      question. Story invites are unchanged. Not yet seen live: send one to a +alias address and walk
      it before using it for real family.

## People page order (2026-11-20)

- [x] Fixed the People page ("Family members") listing people in database order, which read as
      random. It now starts alphabetical: last name, first name, then oldest first
      (`PeoplePageOrderTests`); the column headers still re-sort it.

## UX/UI review (2026-11-14)

Good cop / bad cop review in `docs/uxui/2026-11-14-good-cop-bad-cop.md`. Done 2026-11-14
(branch `docs/uxui-review`):
- [x] Rewrote the FAQ against the invite-only, working-GEDCOM-export app (it said sign-in was
      "coming soon"), and removed its claims that nobody had checked (TLS 1.3, East US,
      "never tied to your identity"); see `docs/security.md` for the real ones.
- [x] Removed the login card's "Browse public trees" link (no public trees; guests hit an
      "Add first person" screen) and `Home`'s `_showIntro`/`OnGuest` plumbing.
- [x] Removed the Settings page (three switches that changed nothing, two disabled GEDCOM
      buttons) and its menu, drawer and Dashboard links; trimmed the Dashboard export card to the
      one export that works.
- [x] Removed the red delete icon from People rows. Deleting stays on the Edit page and the tree's
      detail drawer.
- [x] Dashboard "Generations" count (2026-11-14, `fix/dashboard-generations-count`): it showed 3 for a tree four
      or five deep. A breadth-first walk from every parentless person reached a child through a
      married-in parent (generation 1) first and counted the longer line down short. Now
      `TreeStats.ComputeGenerations` takes the longest parent chain; regression
      `TreeStatsTests.MarriedInParentWithNoAncestors_DoesNotShortenTheLongLine` failed (3, not 4) before the fix.
- [x] Invitee journey on a 390px phone (2026-11-15, `docs/uxui/` addendum): findings P1-P6.
- [x] P1/P2/P3 (2026-11-15, `fix/phone-toasts`): removed the carried-over and "Account created" toasts, moved
      the register welcome inline, made the tree hint a persistent pill with "Got it". The flaky phone E2E
      case was a screenshot-mode artifact (hint said "Scroll"), not a race.
- [x] P7 (2026-11-15, `fix/phone-initial-zoom`): the phone's default tree view fitted height only and sat under the
      app bar; `CanvasDefaultView` + `canvas-interaction.js` now fit the immediate family across and below the bar.
      Browser test failed before (parent at -71px), passes after. Re-score after deploy.
- [x] P7 confirmed on Doug's real phone after the #100 deploy (2026-11-15): "looks fantastic".
- [x] A1 and A2 (2026-11-15, `fix/admin-polish`): the Admin panel area keeps one width on every tab (Users and
      Stories scroll inside it instead of pushing the page edge; measured live: 852px on all eight tabs with the
      rule applied, was 852/940/976). The Stories table lost its per-row red trash icon: Delete is now in the Edit
      story dialog behind the same confirmation, and dates, "About" and "Submitted by" no longer wrap.
      `AdminStoryEditDialogTests` (2). Live check after deploy found the one-line Stories table (1124px) scrolled
      inside the 852px panel, hiding the action icons; `fix/admin-width` widens the Admin container to 1400px (panel
      1152px, checked live). Not re-scored until that is deployed.
- [x] P9 (2026-11-15, `fix/mobile-nav-sizes`, found by Doug on his phone): the mobile nav drawer's text was too small
      for an older relative (14px rows, 11px role label) and each row was mostly empty. Rows are now 18px text with
      24px icons on 56px rows, name 17px, role 13px and darker. Browser test failed before (14px), passes after.
- [x] P8 (2026-11-15): the connector through the parent's name label was the archived engine's straight lines.
      Fixed by the A5 switch to `TimelineBest` (below); Doug confirmed on desktop and phone.
- [x] The four Admin tabs (Audit log, Activity, Deleted, Messages) were viewed 2026-11-15: new Low findings A5 to A8
      (raw user ids, filter alignment, faint 11px text, ragged table widths); see `docs/uxui/`.
- [x] Edit person with data viewed 2026-11-15 (nothing saved): fine, one Low finding E1 (the photo's remove ✕ is a small
      unlabelled corner control). Photo upload itself not exercised (a write to live data).
- [ ] Ask where the Messages feature request ("make
      primary photo easy") came from: its sender shows as a dash.
- [x] First UX/UI score (2026-11-15): good cop 70/100 provisional, with fixed weights and a score log in
      `docs/uxui/`. Re-score the whole app after each merge; the unviewed rows (Edit person with data, photo
      upload, four Admin tabs, a real phone) stay provisional until seen. New findings A1-A4, F1, then D1, D2, L1 from
      the dark-mode and signed-out login pass (dark facts banner at about 1.5:1; wordmark invisible on the dark login card).
- [x] D1 and D2 (2026-11-15, `fix/dark-mode-banner-and-logo`): dark facts banner text now `--ft-green-800` (was 1.8:1),
      large logos recoloured on the dark cards. `DarkModeLegibilityTests` fails on the old CSS. Deployed and re-scored 2026-11-15: good cop 74/100
      (provisional), bad cop 0 High / 6 Medium / 13 Low; D1 and D2 confirmed live.
- [x] Re-scored 2026-11-15 after #100 and #101 deployed and the TimelineBest switch: good cop 78/100 (provisional),
      bad cop 0 High / 5 Medium / 12 Low. Evidence is Doug's look on desktop and a real phone, not mine.
- [x] Fixed 2026-11-17 (`fix/stories-empty-state`, UX/UI review #8): the Stories empty state had two
      identical "Add story" buttons in a frosted-glass card. Now one action ("Write the first story") in
      the same plain card style as the stories, with an icon and warmer copy; `StoriesPageTests`. Not yet
      seen live (needs deploy).
- [x] Fixed 2026-11-17 (`fix/admin-tables`, UX/UI review A3, A5 to A8): Admin tables fill the panel (the flex
      basis, not the width, was the bug), the Audit log and Activity show names not raw ids, the two filters
      match, secondary text is readable, and the always-empty "Last login" column is gone (`LastLoginAt` is never
      written; recording it on sign-in is an open option). `AdminUserNamesTests`. Not yet seen live.
- [x] Canvas polish 2026-11-17 (`feature/canvas-polish`): solid placeholder discs for people with no photo,
      readable years, names and axis, a heavier parent-child spine, "1948–2019" life spans (who has died),
      an add-photo badge on nodes with no photo, full-name tooltips, keyboard-reachable nodes. The floating
      toolbar was left alone (its position is the user's own drag). Not yet seen live.
- [x] Add person form 2026-11-17 (`fix/add-person-form`, UX/UI review F1): relationship pickers fold behind
      "Add relationships" (open when the person already has some), labels 14px, pickers stack on a phone.
      `PersonFormRelationshipsFoldTests`. Not yet seen live.
- [x] Canvas follow-ups 2026-11-18 (`fix/canvas-hover-and-undated`, UX/UI review N1, N2): a no-photo disc deepens on
      hover instead of washing out; people with no dates show a quiet dash and "dates unknown" in the tooltip.
      Open idea: a Data check rule for "born over ~110 years ago with no death date" (someone who has died
      with no death date looks living). Not yet seen live.
- [x] Page footer 2026-11-18 (`fix/page-blank-space`, UX/UI review #10): pages on MainLayout end with "Back to the
      family tree" and the ArborKin tagline, pinned to the bottom on a short page. `PageFooterTests`. Not yet seen live.
- [x] Sign-in card 2026-11-18 (`fix/login-card`, UX/UI review #11, #12, L1): "Create an account" replaced by an
      invitation note (registration is invite-only), password placeholder in words, no ghost app bar behind the card
      when signed out; three E2E locators updated. Not yet seen live.
- [x] Photo tiles 2026-11-22 (`fix/ux-round-2`, UX/UI review E1, P6): a person's Photos page hid Edit and Delete
      behind mouse hover, and the Add/Edit Person form's photos had a 22px unlabelled ✕. Both now show labelled
      "Use as profile" / caption / "Remove" buttons under each photo (44px on touch, confirmation kept), styled by
      `.ft-photo-tile*` classes instead of inline styles. The register page's Google hint no longer repeats the
      invited email. `PersonMediaTests`, `RegisterToastTests`. Not yet seen in a browser.
- [x] Button drift 2026-11-24 (`fix/inline-style-drift`, UX/UI review #9): primary buttons were coloured four ways
      (`Color.Primary`, `Color.Success`, inline `--ft-green-600`, inline `--ft-green-700`) and cancel links were inline
      `--ft-gray-400` (3.3:1 on white). Found on the way, live: in dark mode every filled primary button was white
      text on #4faa78, 2.86:1 (the tree's "Add Person", read in Doug's browser), and the inline greens were worse
      (1.65:1). Now one theme (`ArborKinTheme`, replacing three identical copies in the layouts) with dark text on
      dark-mode primary (6.0:1) and a lighter hover, and one treatment per intent (CLAUDE.md, Theme System), enforced
      by `ButtonTreatmentTests`. 29 buttons on 13 pages changed. Not yet seen in a browser.
- [ ] Still open from #9: other inline styles (cards, labels, spacing) remain on many pages; they no longer cause
      visible button drift, so this is maintenance, not a user-facing gap.

---

## Outreach readiness (planned 2026-10-24)

Two goals: (1) ready to start inviting family; (2) robust enough that a casual user's
first doubtful entry gets a reasonable outcome, not invented data or a silent failure.
Work A in order before the first invite; B and C can follow.

**A. Before the first invite**
- [x] **A1: stop inventing data** (2026-10-24, `fix/a1-no-invented-end-dates`). Marking a
      marriage as ended gave it an `EndDate` of the earlier partner's death date, else
      *today*, because `EndDate != null` was the only way to say "ended" and the form has no
      date field. That's how Lillian and Louis came to have ended on 2026-09-18. Added
      `Relationship.IsEnded`, so a marriage can be ended with no known date. An `EndDate`
      still counts as ended, so existing rows and test fixtures read the same. The
      death-date default is kept; the today fallback is gone, from the person form and from
      `ClaudeImportService` too. Migration `ClearInventedMarriageEndDates` sets `IsEnded`
      on every dated marriage, then recomputes each `EndDate` under the new rule (no screen
      ever let anyone type one, so every stored date was a default): Lillian and Louis
      become 1922-12-04 if her death date is on file. Down puts a placeholder date back on
      undated ended marriages so they don't revert to active. Checked on a scratch SQL Server
      database (dated by death, by entry day, undated active; then Down). GEDCOM export writes
      `DIV Y` for an ended marriage with or without a date. Tests:
      `PersonServiceTests.UpdateAsync_MovingActiveSpouseToFormer_LeavesEndDateUnknownWhenNeitherPartnerHasDied`
      (regression, fails against the old fallback),
      `CreateAsync_PersonWhoseOnlyMarriageEndedWithNoDate_CanStillMarryAgain` (fails if
      the active-marriage checks ignore `IsEnded`),
      `UpdateAsync_MovingFormerSpouseBackToActive_ClearsTheEndedFlag`. Still open: whether a
      divorced couple where one partner later died should get that death date (the default
      can't tell divorce from widowhood; only a date field in the form can).
- [x] **A2: silent failures** (2026-10-25, `fix/a2-silent-failures`). Two bugs from
      "Non-security bugs" under Pre-invite hardening, plus two found beside them.
      (1) After creating a person, PersonAdd set the profile photo and linked extra
      siblings through `PersonService.UpdateAsync`, which Members can't call, ignored the
      result and toasted success anyway, so a Member's new person silently lost both.
      Added `PersonService.SetProfilePhotoAsync(personId, mediumId)`, open to admins and
      to whoever created the person, taking one of that person's own media rather than a
      URL; sibling links now go one by one through `RelationshipService.CreateAsync`,
      which Members may already use. Each failure gets its own error toast (the add
      itself still succeeded). `PersonForm.UploadPendingAsync` used to drop a rejected
      photo without a word; it now returns a message per failed file. PersonEdit's
      sibling-link step also toasted success without checking (admins only, so rarer);
      it now shows the result. (2) `RelationshipService.UpdateAsync` counted the row
      being updated as the "other" active marriage, so every edit to an active spouse
      row failed; the check now skips that row, and only applies when the marriage being
      saved is itself active (recording an ended marriage beside a current one was
      refused too). Tests: `UpdateAsync_ActiveSpouse_DoesNotCountItselfAsTheOtherMarriage`
      and `CreateAsync_EndedMarriage_IsAllowedBesideAnActiveOne` (both fail against the
      old code), `UpdateAsync_ReopeningAnEndedMarriage_StillFailsWhenAPartnerHasRemarried`,
      three `SetProfilePhotoAsync_*` tests (creator allowed; another Member refused;
      another person's photo refused), and a `CrossTenantMatrixTests` row plus positive
      control for the new method. Not covered: a bUnit test of PersonAdd's sibling
      dialog as a Member (the page has no dialog-driving test yet); the service tests
      pin the permission each step now relies on.
- [x] **A3: entry guardrails** (2026-10-25, `feat/a3-entry-guardrails`). Added
      `PlausibilityRules` (Core), one set of rules for both the server and the form.
      Errors (the server refuses): a parent born on or after the child; a child born after
      their mother's death. Warnings (the form asks first; "Save anyway" saves): a parent
      under 12 or over 80, a mother over 55, a child born more than a year after a
      father's (or unknown-gender parent's) death, anyone over 110 with no death date or
      who died over 110. Ages use whole dates, not just years. Until now the parent-age
      and posthumous-birth limits were hard errors, duplicated in `PersonService` and
      `RelationshipService` with year-only arithmetic, and `PersonService` checked only a
      person's parents, never their children: a mother's death date could be moved to
      before her child's birth, or a child older than the parent added from the parent's
      form. Both now check both directions, but only the links a save adds (or every link
      when the person's own dates or gender change), so someone whose saved data already
      breaks a rule can still be edited; the form shows those as warnings. Adoptive links
      aren't checked. **Loosened on purpose:** a parent under 12 or over 80 and a father
      dying 9-12 months before the birth used to be refused and are now allowed after a
      warning. Checked in the running app (local, dev auth): a 1900 birth date with no
      death date shows the warning and "Save anyway". Tests: `PlausibilityRulesTests`,
      `EntryGuardrailServiceTests` (all six fail against the old services;
      `UpdateAsync_MothersDeathMovedBeforeHerChildsBirth_IsRefused` is tagged
      Regression), `PersonFormPlausibilityTests`. Next: B8's "Data check" list can run the
      same rules over the whole tree to find what was saved before this.
- [x] **A4: invite-path security.** Done 2026-10-25, except one check Doug deferred (below).
  - [x] **Sessions, sign-in redirect, registration mode** (2026-10-25,
        `feat/a4-invite-path-security`). (1) **S7:** the 14-day cookie was never checked
        against the user's security stamp, so a password reset or a demotion left every
        other session signed in with its old claims. The cookie now runs
        `SecurityStampValidator` and the new `SecurityStampRevalidatingAuthStateProvider`
        re-checks open Blazor circuits, both every 5 minutes (`Auth:SessionCheckInterval`,
        a TimeSpan); a stale stamp signs out, a current one refreshes the claims (so a new
        Admin gets the role within 5 minutes). Turning it on exposed a latent crash: on
        rejection Identity also signs out of the two-factor cookie schemes, which weren't
        registered, so a revoked user got a 500 page; both are now registered (unused, no
        2FA). (2) **Two Admin sources:** the Users tab wrote Identity roles that nothing
        ever created (so changing a role there could only fail) and never read them back
        (everyone showed as Member), while the claims came from `AppUser.IsAdmin`, which no
        screen showed. `IsAdmin` is now the only source: the tab reads it and changes it
        through `AdminUserService.SetAdminAsync` (SuperUser-only, rotates the stamp so the
        user's sessions end), and migration `FoldAdminRoleIntoIsAdmin` moves any Identity
        Admin membership onto `IsAdmin`. (3) **ReturnUrl:** sign-in now follows the
        challenge's `?ReturnUrl=` (email/password and Google), local paths only
        (`LoginRedirect`: no `//`, `/\`, other hosts, control characters or `/auth/`), and
        a failed attempt keeps it for the next try. (4) **RegistrationMode** fails closed:
        missing or unrecognised means InviteOnly with a logged warning, and case and spaces
        are forgiven. That broke two E2E tests in CI only: the fixture starts the app with
        the test runner's directory as content root, so `appsettings*.json` were never
        loaded and the mode had always been missing (silently Open); locally, user secrets
        hid it. The fixture now sets `Auth__RegistrationMode=Open` explicitly. Tests: `LoginRedirectTests`, `LoginOverlayReturnUrlTests`,
        `AdminUserServiceTests`, `SecurityStampRevalidationTests`, two
        `AuthServiceTreeLinkingTests` theories, `CrossTenantMatrixTests` rows for
        `SetAdminAsync`, and two E2E tests: `ReturnUrlIsolatedTests` (Regression; fails
        with do-login ignoring the field) and `SessionRevocationIsolatedTests` (fails
        with the stamp check off). The E2E fixture sets the interval to zero, so every E2E
        test now runs the stamp check on every request. Not covered: the circuit sign-out
        in a real browser (unit-tested only); services read claims from the circuit's
        `HttpContext`, so a revoked circuit stops showing protected pages but isn't torn
        down. Side finding: the AppBar's search box renders signed out too, so it can't
        prove a session is signed in; `CsrfLogoutIsolatedTests` relies on it and may pass
        for the wrong reason.
  - [x] **S8 blob privacy, code** (2026-10-25, `feat/a4-s8-private-media`). Photos were
        shown straight from blob URLs, so the container had to allow anonymous reads:
        checked 2026-10-25, a raw photo URL returned 200 with no credentials, to anyone,
        even after the person was deleted. Media are now served by the app:
        `/media/{blob}` (signed in; `MediaAccessService.OpenAsync` serves a file only if it
        is a media row or profile photo of a person in the caller's family, so a deleted
        person's photos stop with them) and `/media/invite/{token}` (anonymous; the story
        invite token unlocks its subject's photo until the invite expires, for the invite
        email and the signed-out respond page). Read DTOs carry `/media/...`
        (`MediaPaths.ToAppPath` in `PersonMapper`, `MediumService`, `AdminUserService`,
        `StoryInviteService`), so every screen picked it up without touching Razor; the
        database keeps blob URLs (`PersonService` turns a `/media/...` photo sent back by
        the edit form into the blob URL it stands for). Only the four upload image types
        are served inline; anything else downloads as `application/octet-stream`, with a
        sandbox CSP, so an odd upload can't run as a page on the app's origin. Checked in
        the running app (local, dev auth as super-user, real storage): the tree's three
        photos load from `/media/...`, no blob URL anywhere in the page, the JPEG comes back
        with `image/jpeg`, `nosniff`, `private` caching and the sandbox CSP; unknown names,
        `..%2F` and bad tokens are 404. Tests: `MediaPathsTests`, `MediaAccessServiceTests`,
        `CrossTenantMatrixTests` rows (+ positive controls),
        `PeopleControllerTests.UpdateAsync_PhotoSentAsAppPath_StoresTheBlobUrl`, E2E
        `MediaAccessTests` (signed out is sent to sign in; unknown token 404). Not
        covered: uploading in E2E (no blob storage there). Cost: every photo is now a
        request to the app (one DB query plus a blob read); fine at family scale, cached an
        hour per browser.
  - [x] **S8, make the container private** (done 2026-10-25: #81 deployed, then Doug set
        `media` to Private; two real raw photo URLs that returned 200 earlier now return
        404, signed-out `/media/x` redirects to sign-in). Order
        matters: deploy first, or every photo breaks until it is. Then in the portal:
        storage account `familytreemediadr` > Containers > `media` > Change access level >
        Private (and, optionally, account Configuration > "Allow Blob anonymous access" >
        Disabled). Or `az storage container set-permission --name media --account-name
        familytreemediadr --public-access off`. Check: a raw photo URL now fails (409/404)
        and the tree still shows photos. Story invite emails sent before the deploy carry
        raw URLs, so their photo stops showing; the link itself still works.
  - [x] **Google sign-in on prod** (Doug, with a real Google account): see "Google
        sign-in" below. Configured 2026-10-25: Doug created the OAuth client and set
        `Google__ClientId`/`Google__ClientSecret` on the App Service; checked from outside
        that `/auth/google` now redirects to Google with `https://arborkin.com/signin-google`
        and Google shows its account picker (no redirect or client error). Left: Doug signs
        in with his own Google account, and a Google account with no invite is refused.
        **First real sign-in, 2026-10-25, found a hole:** Google signed in to the app's own
        cookie, so any Google account got a signed-in session with no account behind it
        (Doug's phone: "Doug Rosenberg", Member, empty tree, `?loginError=google_error`).
        Fixed in `fix/google-signin-scheme` (security.md, "Any Google account got a
        signed-in session"); after deploying, Doug repeats both checks.
        **Checked 2026-10-25** after #83 was deployed: Doug's Google sign-in lands in his
        super-user account, and `AspNetUserLogins` has his Google row.
    - [ ] Deferred by Doug: check on prod that a Google account with no invite is refused
          (needs a second real Google account; covered by unit tests). Also untested on
          prod: a real invitee signing up with their own Google account.
- [x] **A5: Louis's sister drawn on top of Louis** in the archived engine the family sees.
      Decided 2026-10-25: no change for now. The family stays on the archived engine;
      Doug switches them later by setting `Layout__Engine=TimelineBest` on the App
      Service (the prototype doesn't have this overlap).
      **Switched 2026-11-15:** Doug set `Layout__Engine=TimelineBest` on the App Service and
      checked his own tree on desktop and phone ("looks great"). On his 30-person live-data
      fixture the archived engine scored 10 lines through names, one couple drawn 680px apart,
      one overlap and width 1900; Timeline scored 0, 0, 0 and 1240. Rollback is deleting the
      setting (or `Legacy`), no deploy. Still open on Timeline: the third-son reorder, and
      240 lines through names across the generated-family ratchet.
- [x] **A6: walk the invitee journey**, invite email to first tree view, on a phone as well
      as desktop. **Done locally 2026-10-25** (`feat/a6-invitee-journey`): the walk is now
      `InviteeJourneyTests` (E2E, invite-only like production, desktop and a 390px touch
      phone; `FAMILYTREE_E2E_SCREENSHOTS=<dir>` saves every step). It found and fixed:
  - [x] Invitees couldn't sign up with Google: the register page hid the button in
        invite-only mode and the callback refused every new account. Now a first Google
        sign-in whose verified address has an open invite gets an account in that invite's
        family (`AuthService.RegisterExternalAsync`); the register page offers Google when
        the invite is valid and says which account to use.
  - [x] Someone already sent a link from Admin › Users who then answered a story invite got
        a "Create a free account" button pointing at `/register?invite=` with no ID,
        "Invitation required". A story response now reuses the address's open invite.
  - [x] An expired, used or cancelled invite link showed the blank form and failed only
        after it was filled in; it now says the link no longer works, before the form.
  - [x] The linking dialog's pickers ran 34px off a 390px phone (`min-width:400px`).
  - [x] The tree tip said "Scroll to zoom" on a phone; it says "Pinch to zoom" on touch
        screens.
  - [x] A green focus box sat offset from the linking dialog's picker after a tap (the
        global keyboard ring on MudBlazor's inner input); fields show focus by their border.
  - [x] **Left for Doug on prod (about 10 minutes):** send one story invite to a Gmail "+"
        address of his own and check the email arrives, its photo shows (the
        `/media/invite/` route) and the link opens; open an invite link on his real phone
        (touch input and phone browser quirks don't show in an emulator). **Done
        2026-10-25:** the invite reached Doug's `+a6` address with the photo, and the link
        worked on his real phone.
- [x] **Admin invites aren't emailed** (left over from A6): Admin › Users "Generate link"
      only gave a link to copy and send. **Fixed 2026-10-25 (`feat/email-admin-invites`):**
      the button is now "Send invite". It creates the invite, then
      `IAuthService.SendInviteEmailAsync` (super-user only, like the rest of invites)
      emails the register link through `UserInviteEmailBuilder` (same look as
      `StoryInviteEmailBuilder`). The link stays on screen with "Emailed to ..." or, if
      the send fails, the reason and "send it yourself"; the invite is valid either way.
      Also fixed the line above the link, which named a blank address (it read the
      already-cleared field). Tests: `CrossTenantMatrixTests` (`Auth_SendInviteEmail_*`:
      family Admin refused, super-user sends to the invited address with the link,
      cancelled invite refused, failed send keeps the invite) and `UsersTabInviteTests`.
      Not checked: a real SMTP send on prod; try it with a `+` address after deploy.

**B. Battle-testing**
- [x] **B7 step 0: neutral test families** (2026-10-25, `feat/b7-neutral-test-families`).
      Every fixture so far was Doug's own family, which both engines had been tuned on.
      Added six made-up families (the repo is public) in `LayoutQuality/Fixtures`:
      `vanilla-four-generations`, `realistic-descendants`, `realistic-ego-centred`,
      `realistic-two-families`, `extreme` and `deep-ancestor-line`, 30-44 people each.
      They were written by a one-off script (not checked in); the JSON is the source, edit
      it by hand. Each has a `note` saying what it covers. The fixture format gained an
      optional `isEnded` (and `scripts/export-layout-fixture.sql` exports it), because since
      A1 an undated ended marriage has no `EndDate`. Added
      `LayoutFixtureTests.EveryFixture_ScoredByEveryEngine`, which prints every fixture's
      scores under all four engines, and recorded ratchet limits for the six. Results and
      what the drawings showed: `docs/Testing/layout-quality-gallery.md`, "Neutral test
      families". Not done: the one-way import into the local database for viewing in the
      app (the gallery is enough to score). Next: Doug decides whether to freeze
      `TimelineLayoutEngine` (and A5), then A4.
- [x] **Layout engine versions** (2026-10-25, `feat/layout-engine-versions`). Doug wants to
      keep earlier prototype versions, since a later one can be worse in ways the scores
      miss. Added `TimelineLayoutEngine.Version`, a frozen `BestTimelineLayoutEngine` copy,
      `scripts/cut-layout-version.ps1` (sets the version; `-Best` replaces the frozen copy),
      `LayoutVersionHistoryTests` (prints a version's history row) and
      `docs/Testing/layout-versions.md` (workflow and history; v1 recorded). The super-user's
      picker now offers archived, "Best so far (v1)" and "Newest (since v1)"; the family is
      unaffected. After merge: tag the merge commit `layout-v1`.
- [x] **B7: write-path fuzz harness** (2026-10-25, `feat/b7-write-path-fuzz`). Added
      `FamilyTree.Web.Tests/WritePath`: `WritePathFuzzTests` plays 150 random casual-user
      sessions (1-40 saves each, pinned seed) through the real `PersonService` and
      `RelationshipService` on EF InMemory, as a family Admin doing what the screens do:
      add a person (often name only; dates sometimes blank, a century off, in the future
      or before birth), PersonEdit's full-form save (add or remove a relative, change
      dates, end or take back a marriage, rename, gender), delete, restore, and the sibling
      dialog. After every save it checks: no crash (the services log a caught exception and
      say "An error occurred", so the log is watched); impossible input refused with a
      message and the database untouched; sound input accepted and stored exactly as sent
      (`Tree`, the harness's own idea of the family, compared to the database); and rules
      that hold for any family (`CheckDatabase`). At the end both engines must draw everyone
      once at a finite position, and the prototype each child below each parent wherever
      the dates allow it (`PlausibleFamilies`, a Bellman-Ford check). A failure shrinks to a
      short session and prints it. `Generator_ReachesEveryKindOfEditAndRefusal` keeps it
      from passing vacuously; `Survey_GroupsEveryFailingSession` (opt-in) groups every
      failure at once, which is how these were found: the first survey failed 209 of 1,500
      sessions. Fixed, each with a test in `WritePathFindingsTests` that fails against the
      old code:
  - **Two current marriages:** adding a spouse checked only whether *the spouse* was
    married, so a married person could be given a second current spouse. Now refused,
    judged only on a marriage the save starts, so someone saved with two (Florence) and
    their spouses can still be edited: until now every current spouse was re-judged on
    every save, so neither of Florence's husbands could be edited at all.
  - **A grandparent born after the grandchild**, through an undated person between them,
    was saved (`PlausibilityRules` only compared directly linked people) and drawn with the
    undated person above their own parent. New `PlausibilityRules.CheckAncestor` error, in
    create, update and restore, judged only on the pairs a save makes.
  - **Someone recorded as both a parent and a spouse or sibling** (a slip of the picker)
    was saved. Now refused in `PersonService` and `RelationshipService`.
  - **Stale marriage end dates:** an ended marriage's default end date (the earlier
    partner's death date) stayed when that death date was changed or cleared, leaving a
    date nobody entered. It now follows the death date (deleted marriages too); a marriage
    ended with no date stays undated.
  - **Restore** brought back links to people still deleted (the open "Non-security bugs"
    item): they now stay deleted and come back with that person. It also brought back a
    parent link made impossible while the child was deleted (refused now), and could give
    someone two current marriages; a restored marriage now comes back ended (date unknown)
    when a newer one is current, and the restore's message says so (`ServiceResponse.Ok(message)`,
    shown by `DeletedTab`).
  - Found reading the pages (the harness builds its own form): **PersonMedia's "Use as
    profile" and delete-photo deleted the person's former marriages and sibling links**,
    and PersonEdit and both cleared their email, because each page built the save by hand
    and left fields out. All three now use `PersonMapper.ToUpsertDto` (`PersonMapperToUpsertTests`
    checks it copies every field; `PersonMediaTests` fails against the old page). Data
    already lost this way can't be recovered from the app.
    Checked prod 2026-10-26: **nothing was lost.** A point-in-time copy from 2026-10-19
    03:00 UTC, the oldest Azure kept, had the same 21 spouse/sibling rows (same creation
    times) and the same 53 relationships and 31 people as prod, and no emails to lose.
    Before that the backups are gone, so the audit log was used: only 7 people have ever
    had photos. Douglas's and Walker's sibling and former-marriage links predate their later
    updates and survive, and Elizabeth was never updated. Amelia, Elliot, Marc and Omar were
    updated right after a photo upload, and Doug confirmed none of them ever had a former
    marriage or a sibling link outside shared parents. The copy was deleted afterwards.
    The audit log records "Update Person" with no before/after values, and the relationship
    sync removes rows without auditing them, so a backup is the only record of a removed link.
  - Still open: the prototype draws an undated person above their dated parent in about 1
    session in 3,000 on families whose dates are consistent (ADR 004, "Known gaps", with
    replay seeds). Not covered: Members' permissions, photos, stories, the sign-up linking
    flow (`AuthService`), and SQL Server itself (the unique index is checked by the
    harness, not enforced by InMemory).
- [ ] **B8: "Data check" admin list.** See "Detect likely data-entry slips". Part 1 (the
      read-only list) done 2026-10-27, `feat/data-check`; part 2 (dismissals) open.

**C. Polish:** the tree loading state, the broken photo tile, and deploying at quiet hours
(about 2.5 minutes of 500s per deploy). Each has its own entry below.

---

## Layout engine direction (ADR 004, 2026-10-17)

Context: after R0-R13 every fuzz invariant passes, but the live tree still looks loose
(2026-10-16 screenshot: Ellen + Marc ~830 screen px apart while other couples sit at the
normal spacing). [ADR 004](architecture-decisions/004-layout-engine-direction.md) proposes
stopping placement patches and replacing the placement algorithm, measured first.

- [x] **The newest layout judges its own drawing** (2026-12-18, `fix/layout-v3-merged-bars`).
      Under v3 a husband on the live tree looked like his wife's brother: v3's sibling pass had
      stretched her family's line across his. `TimelineLayoutEngine` now scores the finished
      drawing and searches for the best one, gives each family's bar its own height, joins
      marriage lines to both partners, rounds corners, and never reorders people when the focus
      changes. Live tree crossings 8 to 1 (v2: 2). ADR 004, "Judging the drawing itself".
  - [x] Doug looked at it on the live site (2026-12-19) and liked it; cut as v4 (18-dec-26).
  - [x] Made v4 the new `-Best` (2026-12-19), so the family's layout is v4.
  - [x] Fixed the new About page's headings not showing: it lacked the components `@using`
        (`AboutLayoutsPageTests`, 2026-12-19).
  - [ ] No made-up fixture reproduces the original complaint yet (two tries), so only the
        private export guards it (`LiveTree_NoFamilyBarLiesOnAnother`, skipped in CI).
  - [ ] Someone with three or more partners still has one couple line running along another.
- [x] **Step 1a: quality scores, fixtures and a gallery** (2026-10-17,
      `feat/layout-quality-metrics`). Added `LayoutQualityMetrics` (partner gap, crossings,
      lines through nodes, overlaps, connector length, family off-centre), `LayoutFixture`
      (JSON Person + Relationship rows through `PersonMapper`), the checked-in
      `two-bridges.json` reconstruction, `scripts/export-layout-fixture.sql`, and the local
      gallery (`FAMILYTREE_LAYOUT_GALLERY=1`). Baseline and how-to:
      `docs/Testing/layout-quality-gallery.md`. First finding: on `master`, `two-bridges`
      has Ellen + Marc at 200 but Ray 1000 off-centre from Louis + Lillian; before PR #63
      it was Ellen + Marc at 360.
- [x] **Step 1b: export the live tree** (2026-10-18). Doug exported it through the portal
      Query editor into `Fixtures/private/live.json` (gitignored; 30 people, 8 couples).
      With Doug's own person as the anchor (what the site passes when he's signed in), the
      archived engine on `master` reproduces the 2026-10-18 live screenshot exactly: Ellen +
      Marc 680 apart, Fannie and Max between them. PR #63 is deployed (8b18c70, 2026-10-17
      03:17 UTC) and doesn't close the gap for this anchor. A first pass without the anchor
      wrongly blamed pre-#63 code; `LayoutFixture` now takes an optional `anchor`. Scores,
      archived vs prototype: couples over 200 1 (680) vs 0, width 1900 vs 1400, worst family
      off-centre 287 vs 300, node overlaps 1 vs 0, crossings 1 vs 1, lines through nodes 1
      vs 6. Details: `docs/Testing/layout-quality-gallery.md`, "The live tree".
- [ ] **Collapse ancestors' siblings** (decided 2026-10-18, not started). Siblings of the
      focus person's ancestors (Fannie and Max beside Rose) collapse by default into a "+2"
      marker beside the ancestor that opens on click, the way most genealogy apps handle
      the conflict described in ADR 004, "Collapsing ancestors' siblings". Open questions:
      whose ancestors (the focus person's or the signed-in user's), whether expanded
      branches are remembered (per viewer, localStorage), and how the layout engine takes
      a collapsed person (left out of the input, plus a marker node).
- [ ] **Archived engine draws Louis's sister on top of Louis** (found 2026-10-18 in the live
      export and visible on the live site; on `master` and on pre-#63 code, with or without
      an anchor): a sibling-only person with no parents on the tree lands 10 units from Louis
      on the same row. ADR 004 freezes the archived engine
      except for production breakage; decide whether this counts, or whether switching to
      `TimelineLayoutEngine` (no overlap on the live tree) is the fix.
- [x] **Step 2: decide birth-year timeline vs generation rows** (2026-10-17). Doug keeps the
      timeline; option 1 (exact birth-year Y, generation layers only for ordering, X solved
      with separation only where blocks overlap in height). See ADR 004, "Step 2 decision".
- [x] **Archive the current engine** (2026-10-17). `FamilyTreeLayoutEngine` frozen behind
      `IFamilyTreeLayoutEngine`, still the default; `Layout:Engine=Timeline` switches.
- [ ] **Step 3: prototype** — first version done 2026-10-17 (`TimelineLayoutEngine`,
      `TimelineLayoutEngineTests`). MSAGL wasn't evaluated: option 1 needs every person at
      a fixed Y (their birth year), which a stock layered layout doesn't assume, so a small
      hand-written solver came first. Revisit MSAGL (or VPSC) if the solver becomes the
      bottleneck. On 500 generated families: 0 overlaps
      (archived 15), 107 families with a loose couple (164), 14% narrower, 12% less
      connector, but 13% more crossings. On `two-bridges`: 1620 → 1022 wide, every couple
      at 200, worst off-centre 1000 → 127. Next, in order: crossings (dummy nodes for long
      edges, transpose pass), speed (~500 ms at 500 people), 3+ partner blocks, connectors
      as obstacles, the anchor. Then Doug tries it on the live tree (Step 1b first).
  Second round 2026-10-18 (Doug: "go ahead with step 2" of the plan to try it live): uses
      the anchor; orphan siblings share their sibling's layer and stay beside them (on the
      quieter end when the sibling stands between two partners); dateless years held between
      parents and children, partners sharing one; a family's line down to its children is
      kept clear of other families; a child pulls their own parents' end of a block; a loose
      extra partner stays on the right end. Live tree: 1240 wide (archived 1900), every
      couple at 200, 0 crossings, 4 lines through people (all dashed sibling links), worst
      off-centre 274. 500 generated families: crossings 894 → 683, lines through people
      672 → 582, still 0 overlaps, 107 loose couples. Still open: 3+ partner blocks (worst
      partner gap 1600), speed not re-measured, Kat past her uncle Sam (ordering ignores
      free space), dashed sibling links crossing a block.
- [x] **Step 4: run both engines side by side** (2026-10-18). Both engines sit behind
      `IFamilyTreeLayoutEngine` (`Layout:Engine`), and `TimelineEngineSuiteTests` reruns
      every fuzz invariant and transition pair against the prototype through
      `LayoutEngineOverride`: all pass, including the no-overlap invariant on the full
      domain that the archived engine still skips, except three listed with reasons
      (`Invariant4` full domain; Kat past Sam, both GUID orders) and one test judged not
      applicable (the prototype turns Bill + Gish so newly linked brothers sit together).
- [x] **Step 5: measure the prototype against common practice** (2026-10-23,
      `feat/layout-baseline-msagl`). Added `LayeredBaselineEngine` (tests only): MSAGL's
      standard layered layout on the same families, in generation rows and with birth-year
      Y. Over 500 generated families the prototype has fewer crossings (683 vs 1010), is
      narrower (1197 vs 1472) and centres families better (207 vs 219); it trails on lines
      through nodes (582 vs 529). MSAGL with birth-year Y has 33 overlaps, so the
      prototype's height-aware X phase is the step that pays for keeping the timeline. The
      107 loose couples are identical under both, so they come from drawing 3+ partners in
      a line, not from placement. Details: ADR 004, "Step 5".
- [x] **Quality ratchet** (2026-10-23, same branch). `LayoutRatchetTests` fails if any of
      the prototype's scores (500 generated families, every fixture) gets worse than
      `LayoutQuality/ratchet.json`; `FAMILYTREE_RATCHET_UPDATE=1` tightens, never loosens.
      Verified by widening node spacing 120 → 130: 13 scores failed. Each layout round from
      here: one gap, ratchet, gallery. Next gaps, in order: dashed sibling links (most of
      the 582 lines through people), Rebecca's nephews 274 off-centre on the live tree,
      people with 3+ partners (the 107 loose couples).
- [x] **Score lines drawn on top of each other** (2026-10-23). Doug saw Ray drawn as a
      brother of Morry and Isador on the prototype's live tree: their mother's line ran along
      Ray's. Added the "lines on top of another family's" score (sibling links sharing a
      person excluded) and its ratchet limits: prototype 646 over 500 generated families and
      1 on the live tree; archived engine 0 on the live tree. See ADR 004, "Lines on top of
      each other".
- [x] **Get the prototype's merged lines to 0 on the live tree** (fixed 2026-10-24,
      `fix/timeline-orphan-sibling-side`). Rebecca's orphan sister was glued to Rebecca's
      inner side, so the sister's sons landed past Ray and her line ran along his. The
      prototype now tries turning each couple that has an orphan sibling glued to it and
      keeps the turn if the order crosses less. Live: merged lines 1 → 0, worst off-centre
      274 → 92. 500 generated families: merged lines 646 → 641, but crossings 683 → 685 and
      connector length 2780 → 2784; Doug accepted that trade and both ratchet limits were
      raised by hand. Regression test:
      `TimelineLayoutEngineTests.OrphanSiblingsChildren_DoNotShareALineWithTheNextFamily`.
- [ ] **Judge the orphan-sibling turn by the drawn layout** (found 2026-10-24). The turn is
      judged by straight parent-child lines in row order, not by the finished drawing, so
      it makes 4 of the 500 generated families worse (seed 20261010 case 379: 10 → 19
      crossings; case 7: 4 → 7) while 7 improve. Scoring each candidate after `SolveX`
      (crossings and merged lines from the real connectors) would drop the bad turns; it
      costs a position solve per candidate.
- [x] **Tell ended marriages and sibling links apart** (2026-10-24,
      `feat/distinct-relationship-lines`, both engines). On the live tree four grey dashed
      lines around Louis looked alike: his ended marriage to Lillian, Lillian and Libby's
      sister link, and his own links to Tilly and David. Ray hung from what read as a
      sibling line, so Ray and William didn't read as half-brothers. An ended marriage now
      has long dashes and a 💔; a sibling link is light grey dots. The SVG export matches
      and now draws sibling links at all. Test: `RelationshipLineStyleTests`.
- [x] **Route sibling links around people** (2026-10-24, `feat/route-sibling-links`, PR #73,
      prototype only). Straight links ran through anyone between two siblings (Lillian to
      Libby through Louis; Louis to David through Libby and Tilly, on top of Louis to
      Tilly). Each set of siblings now hangs from one dotted bar, drawn as a chain left to
      right, routed first so it lies along no other line within 10, then through the fewest
      people, crossings, length; a bar breaks (a line jump) where another line crosses it,
      so Louis's line through his wives' sister bar doesn't read as him hanging from it.
      This reworks the 2026-10-23 bracket attempt (merged lines 646 → 827), which lacked
      the along-first rule and drew each recorded pair separately. Live: lines through
      people 4 → 0. Generated: lines through people 579 → 405, merged lines 641 → 628,
      connector length 2784 → 2752. Doug accepted: generated crossings 685 → 697, live
      crossings 0 → 1 (the Louis jump, unavoidable while both sets are drawn), live
      connector length 5434 → 5446. Tests:
      `TimelineLayoutEngineTests.SiblingSets_AroundAManWithTwoWives_EachGetOneClearBar`.
- [x] **Keep lines out of people's names** (2026-10-25, `fix/lines-through-names`,
      prototype only). Seen on the live tree through the picker: couple lines ran through
      the name of a partner born a few years earlier (Joseph, Louis, Marc, Stephanie,
      Lauren), and David's stem to Esther through his own name. New score "lines through
      names" (live 10 -> 0, generated 2072 -> 233); the higher partner's line now starts at
      their own circle and steps down beside their name, and a single parent's stem starts
      below it. Generated crossings 697 -> 659, merged lines 628 -> 683 (loosened by hand,
      for Doug to accept: a person with two marriages on the same side shares a short stub).
      ADR 004, "Lines through names". Test:
      `TimelineLayoutEngineTests.PartnersBornAFewYearsApart_AndASingleParent_NoLineThroughAName`.
- [ ] **A couple line stops short of a partner born much earlier** (found 2026-10-25). When
      the line passes below the higher partner's name it ends there, short of them. Rising
      to just under the name was tried and raised generated merged lines to 864.
- [ ] **Fewer crossings from sibling bars** (found 2026-10-24). Routes are scored against
      the lines drawn so far, set by set, narrowest first, and only bars above the row are
      tried (below the row was tried: crossings 696, and it sits among couple lines and
      stems). Ordering siblings next to each other where the layout allows, or choosing
      all sets' heights together, should give back some of the 12 crossings.
- [ ] **Data check for Doug:** Lillian and Louis's marriage has an end date of 2026-09-18,
      which looks like the day it was entered. It's the only reason it's drawn as ended.
      Doug confirmed it's a slip (2026-10-24). The app made it up, not a typo: fixed by
      Outreach readiness A1, whose migration sets it to Lillian's death date (1922-12-04) on the
      next deploy. Tick this once that's checked on the live tree.
- [x] **Detect likely data-entry slips, part 1: the list** (2026-10-27, `feat/data-check`).
      Added an Admin › "Data check" tab (`DataCheckTab`, `DataCheckService`,
      `DataCheckRules`). A family Admin sees their own family; the super-user sees every
      family, each checked on its own so no rule pairs people across families. Read-only:
      each finding links to the people's edit pages. Rules: a person's own dates (the save
      checks, moved from `PersonService` into `PlausibilityRules.CheckRecordedDates`, plus
      over-110 with no death); parent/child (`CheckParentChild`); an ancestor against each
      dated descendant reached through undated people only (`CheckAncestor`, plus new
      `CheckAncestorGap`: under 12 years per generation), so a problem with a dated person
      between shows once, on the parent link; marriages (new `CheckMarriage`: ends before it
      starts, starts before birth, under 12, starts or ends after a death, a partner who died
      before the other was born); linked siblings over 50 years apart (`CheckSiblings`);
      parent who is also spouse or sibling, and sibling who is also niece or nephew; a date
      within a day of the record's `CreatedAt`; close relatives' surnames one or two letters
      apart; possible duplicates (similar surname or maiden name, same first name or a
      nickname via new `NameSimilarity.SameFirstName`, not linked, not siblings, born within
      two years). The marriage rules are warnings only: the form and the server don't use
      them yet. `PersonNameDuplicateMatcher`'s comment claimed it caught "Bill"/"William";
      it doesn't (about 0.6 similar), and now says so. Tests: `DataCheckRulesTests` (a firing
      and a quiet case per rule), `DataCheckServiceTests`, `CrossTenantMatrixTests` rows
      (checked to fail with the family filter removed), `DataCheckTabTests`, and
      `DataCheckFixtureTests`, which requires no findings on the checked-in layout fixtures
      and on its first run caught "Johann"/"Johanna Weidmann" as a duplicate (a name and its
      feminine form are now left out, as are records with different genders).
      First prod run (2026-10-28) found 4 surname findings and nothing else: two
      "Schumevith"/"Schmulevith" pairs (Fannie against Joseph and Rebecca, worth checking)
      and two "Mell"/"Small" pairs, which are different names, not slips. Fixed the same day:
      two letters apart now counts only when both surnames have 8 or more letters, one letter
      below that (`ShortSurnamesTwoLettersApart_AreNotFlagged`, which failed before the fix).
- [ ] **Detect likely data-entry slips, part 2: dismissals.** A "this is correct" button per
      finding, stored in a new table (family, rule, people, a fingerprint of the values the
      rule looked at, who, when), so a dismissed finding comes back if those values change.
      Decide first, from the prod run: the fingerprint must not change on its own (the
      over-110 message's age goes up every year). Original request (2026-10-24): a "Data check"
      list beside `DataIntegrityService`'s existing checks, each finding shown as "probably
      wrong, please check" with a "this is correct" dismiss, never fixed automatically.
      Candidate rules: a date equal to the day the record was entered (the Lillian and
      Louis case turned out to be the app's doing and was fixed by A1, but a date typed in
      a future end-date field could still slip this way); an event at an impossible age for
      someone with no death date (over 110); death before birth, a birth in the future, a
      marriage ending before it started or after a partner died; a child born when a
      parent was under 12, a mother over 55, or a father dead over a year; a surname one or
      two letters off a close relative's ("Schumevith" vs "Schmulevith"); possible
      duplicates (`PersonNameDuplicateMatcher`: William vs "Bill"). Later: the same rules
      as warnings in the Add/Edit Person form. From B7 (2026-10-25), allowed but drawn
      badly because no row fits: a grandparent less than 24 years older than a grandchild
      (12 per generation) with the parent between undated; linked siblings generations
      apart (a sibling born 1896 of someone whose own child was born 2005); someone married
      to a partner who died before they could have been born; someone who is both a
      sibling and a niece or nephew of the same person.
- [ ] **Try the prototype live**: since 2026-10-24 (`feat/layout-engine-picker`) this no
      longer means switching the whole site. The super-user picks "Timeline prototype"
      from the layout menu in the floating toolbar; everyone else stays on `Legacy`
      (`LayoutEngineSelector`, ADR 004, "Trying the prototype on live data"). Merge #65
      and the picker, deploy, then try it. Setting `Layout__Engine=Timeline` still
      switches everyone, for when the prototype is ready.
- [ ] **Layout picker follow-ups** (2026-10-24): a picker on mobile (the toolbar is a mini
      pill there); remembering the choice per account instead of per browser; opening
      engines to every viewer once there's more than one worth choosing.
- [ ] **Adding a childless person's first child reorders the prototype's tree** (found
      2026-10-28 in a trial on a copy of the live export: adding William Small's daughter
      moved 28 of 30 people and swapped 12 neighbours). Fixed in `AssignLayers` on branch
      `fix/timeline-new-child-reorders-tree` (not yet committed, 2026-10-31): a branch
      hanging from one family is placed below it like a childless person. Test
      `ChildlessHalfBrotherGainsAChild_NobodyIsRearranged` fails on the old code, passes
      with the fix. Full Web suite: 352 passed, 7 skipped, 1 failed, the ratchet (generated
      lines through names 240 vs limit 233; crossings and four other scores improved).
      **Resume here:** Doug to decide whether to accept the 233 to 240 loosening
      (recommended: hand-edit `ratchet.json` with the reason in the commit message, then
      `FAMILYTREE_RATCHET_UPDATE=1` with the live export present to tighten the rest), then
      full `dotnet test FamilyTree.sln`, Release build, commit, PR. (CLAUDE.md's
      transitions list and ADR 004 are already updated on the branch.) Details: ADR 004, "Adding a child reorders the tree".
- [ ] **Adding a third son of Louis and Libby still reorders the prototype's tree** (found
      2026-10-28, same trial; after the daughter, all 31 people move). The row-ordering
      search finds an arrangement with fewer crossings (2 to 1) and takes it; the layout has
      no memory of its last arrangement. Decide: prefer the previous order (stability-aware
      ordering) or accept it. Not reproduced in a public-safe test yet; the small
      transition-test family doesn't show it. 2026-11-15: it is the generations above the
      anchor's parents turning, not a mirror, and a crossing threshold can't hold it (ADR 004);
      only a remembered order would. **Accepted for now (2026-11-15):** it happens only when someone is added, and
      the result is a valid, tidier layout; build the remembered order if a real edit bothers someone. Layout v2 cut the same day, so the family's `TimelineBest`
      now has the #92 fix (William's daughter: 19 of 30 move, no row swaps; v1 moved 28 with 12 swaps).

---

## Tree loading state (found 2026-10-24)

- [x] **The tree's loading state was a lone spinner on a blank white page (found
      2026-10-24, done 2026-10-25).** Two spinners in a row (`#ft-splash`, then `Home.razor`'s
      own) on white before the green canvas faded in. Measured first (local, warm, signed in): the browser gets the
      shell and starts the circuit in ~220ms; on the server auth state + user lookup take
      ~18ms, the people query ~60ms, the focus lookup ~6ms. The cold first request after a
      restart is much slower (people query ~650ms, EF warm-up), and Azure SQL serverless
      will be slower still, so the wait that matters is the one on the blank page. The real
      waste was structural: a signed-in user's focus (a DB read, no JS needed) was resolved
      in `OnAfterRenderAsync`, costing an extra render pass and round trip before the tree
      could paint. Fixed: `Home.razor` resolves it in `OnInitializedAsync` for signed-in
      users (guests still read `localStorage` after render). Looks: new
      `TreeLoadingSurface` (the canvas's green gradient, now shared by `.ft-viewport`, the
      loading surface and `#ft-splash` on "/", plus a faint lopsided tree sketch and
      "Opening your tree") replaces both spinners, shown identically by the pre-circuit
      splash (`App.razor`, only on "/") and by `Home.razor`, so the two waits read as one.
      `TreeLayout` gives `body` the green too, so the hand-off to the fading-in canvas
      never flashes white. The Home focus change has no automated test (Home has no bUnit
      harness); checked in the browser against the local DB.

---

## Photo gallery: broken images (found 2026-10-24)

- [x] **The person photo gallery shows a broken photo as a blank tile with the browser's
      broken-image icon.** Seen live 2026-10-24 on Doug's own Photos tab
      (`PersonMedia.razor`): one of three photos rendered as an empty box in the top-left
      corner, still offering "Use as profile". It was there before that day's deploy (in a
      screenshot taken before the upload), so it isn't from the image-format change in #66.
      **Fixed 2026-10-25 (`fix/photo-gallery-broken-tile`):** a gallery photo whose `<img>`
      fails to load (`@onerror`) now becomes a "Photo couldn't be loaded" tile with the
      same `ft-photo-broken-tile` look as `PersonDetailDrawer`; its hover overlay keeps
      Edit/Delete, and "Use as profile" is hidden. Regression test:
      `PersonMediaTests.PhotoThatFailsToLoad_ShowsCouldntBeLoadedTile_AndNoUseAsProfile`
      (fails against the old page, passes now).
- [ ] **Find out why that one photo is broken (needs production data).** Not determined:
      it needs a look at that `Media` row and its blob on prod. Check, in order: does the
      blob exist (a missing one makes `/media/{blob}` 404); is `MimeType` an image type
      (`MediaAccessService.ImageType` serves anything else as an attachment, which an
      `<img>` won't render, e.g. a row saved as `image/heic` before the allow-list); does
      the stored `Url` end in the blob's name. Open the broken photo's URL directly to see
      the status code.
- [x] **Upload hint mentions HEIC, but the server doesn't accept it.** `PersonMedia.razor`
      said "JPG, PNG, HEIC, WebP". HEIC only works when the browser converts it to JPEG
      first; if that fails, the original's `image/heic` MIME type is rejected by
      `MediumService`'s allow-list (the user sees an "Failed to upload" toast).
      **Fixed 2026-10-25:** the hint now reads "JPG, PNG, WebP · max 8 MB each. HEIC works
      only if your browser can convert it" (`PersonMediaTests.UploadHint_DoesNotPromiseHeic`).

---

## Deploy/outage experience (2026-10-16)

Context: after a manual `deploy-web.yml` run on 2026-10-16, arborkin.com showed Chrome's
bare "This page isn't working / HTTP ERROR 502" page. The App Service (Linux, B1, single
instance) has no backend to route to while it restarts (startup includes EF migrations and
possibly a serverless SQL resume), so Azure's front end returns 502 before the app ever sees
the request. Goal: a branded, calm page during deploys that also covers outages and server
errors. Note that `app_offline.htm` doesn't help here: it's an IIS/ANCM feature and this app
runs on Linux.

- [ ] **Hold open tabs on the reconnect card until the server is healthy (in-repo, $0).**
      The branded reconnect modal (`App.razor`) already exists, but on
      `components-reconnect-rejected` `ftUtils.js` counts down 3s and calls
      `location.reload()` blindly. Mid-deploy, that reload lands on the raw 502, so the nice
      card hands people straight to Chrome's error page. Fix: add a cheap anonymous
      `/healthz` endpoint (add it to `PageAuthorizationTests`' allow-list if it's a page, or
      map it as a minimal endpoint), keep the card up with "tending the tree" copy, poll
      `/healthz` every ~2s, and reload only on a 200. Add a test for the endpoint, and check
      the polling in a real browser by stopping/starting the local app.
- [ ] **Put a Cloudflare Worker in front of arborkin.com to cover fresh visits during
      outages (infra, $0).** Needed because a new visit or hard refresh during an outage
      never reaches the app, and GoDaddy DNS can't serve a fallback. Plan: move DNS from
      GoDaddy to Cloudflare's free plan, then route arborkin.com through a Worker that
      passes requests to Azure and, on a 502/503/504 or timeout, serves an inline branded
      ArborKin page that polls in the background and reloads itself once the site is
      back. That covers deploys, crashes, a failed startup migration (the app deliberately
      refuses to start) and Azure incidents. Risks to handle: `/_blazor` WebSocket
      traffic must pass through untouched, and the App Service custom-domain/managed-cert
      setup has to change under a proxy. Do the DNS cutover on a weekend, and record it in
      `career-development/docs/SITE_OPS_REGISTRY.md` and `docs/deployment.md`.
      Alternatives considered: a service worker (returning visitors only, so it misses
      first-time invitees), Azure Front Door (~$35+/mo) and deployment slots (need S1,
      ~$70/mo). Both paid options undo the July 2026 cost cuts.
- [ ] **Shorten the restart window.** Measure cold-start time after a deploy (EF
      migrations plus serverless SQL auto-resume) and trim what's avoidable, so whatever
      page covers the gap shows for as short a time as possible.
- [ ] **Optional practice project: blue/green deployment (added 2026-12-18, Doug's idea, not
      started, no deadline).** Not needed for ArborKin's own sake (about five family members;
      the cheaper fixes in this section cover the same pain at $0). The point is practice for
      blue/green at work, using this app as the sandbox. Today `deploy-web.yml` publishes
      straight to the live App Service with no slot, no swap and no health gate. The Azure way
      is a staging slot: deploy there, warm it up, check `/health`, then swap.
      - Cost: slots need Standard (S1, ~$70/mo); the app is on Basic B1, which has none
        (confirm under App Service > Deployment slots). S1 is billed by the hour (~$0.10), so
        do it as a short window: scale up, practise, delete the slot (slots must go before
        scaling down), scale back to B1. A weekend is a few dollars, not a month's bill.
      - Practise on a throwaway copy of the app with its own disposable database, not the live
        family data. Do not add a second copy to the live plan (findings below).
      - Findings from the portal, 2026-12-18 (screenshots, not re-measured): the plan is one B1
        Linux instance shared with one other app. Plan memory sits near 80% (about 1.4 GB of
        1.75 GB), yet ArborKin itself averages about 157 MB (130-230 MB, flat, no leak) and the
        other app about 112 MB, so most of the 80% is platform overhead, not the apps. A green
        copy would add roughly 160 MB (about 9%), which is tight during a deploy. The last 24
        hours show no unexplained restarts: both restarts (03:37Z, 05:10Z) came 1-2 minutes after
        `Deploy Web` runs, a baseline for deploy downtime. Azure's two "critical" risk alerts are
        accepted trade-offs: single instance (downtime on platform upgrades) and Health Check
        off. Caution before enabling Health Check on `/health`: it checks the database, so a ping
        every minute would probably keep the serverless SQL database awake (inference, not tested).
        Process Full List (2026-12-17 21:12Z to 2026-12-18 20:47Z): user processes total about
        15-25% of plan memory. ArborKin runs about 100-170 MB (spikes to 200-250 MB just after a
        restart, then settles), the other app 70-130 MB, Kudu 25-100 MB, helpers a few MB each.
        Nothing leaks and nothing is tunable. The rest of the 73-84% is not in that list; likely
        page cache plus platform overhead (unconfirmed). Judge health by restarts and slow
        requests, not the percentage.
      - To try: staging slot and swap; slot-sticky settings (connection strings, secrets);
        warm-up and a `/health` gate; swap with preview; rollback by swapping back, timed;
        `deploy-web.yml` deploying to the slot, checking, then swapping.
      - Worth writing up for interviews: both slots share one database and `MigrateAsync()`
        runs on startup, so rollback needs expand-then-contract migrations. Also note Blazor
        Server circuits reconnect at a swap, unlike a stateless app.
      - A destructive migration would break the old slot the moment the new one starts, so
        write the expand-then-contract rule down if this is built.
      - What it fixes: the 502 window at deploy and a bad build reaching users (the existing
        fail-to-start-on-migration-error would stop a swap, which is wanted).
      - Smaller step first, useful with or without slots: add a `/health` check to
        `deploy-web.yml` after deploy, failing the run when it isn't healthy.
      - If built: record the slot in `docs/deployment.md` and `SITE_OPS_REGISTRY.md`.

Already covered, so not a gap: errors while the app is running render the app's own pages
via `UseExceptionHandler("/Error")` and `UseStatusCodePagesWithReExecute` (`Program.cs`).

---

## Pre-invite hardening and testing (2026-10-10)

Context: deciding whether arborkin.com is ready to invite more selected family members.
Assessment: fine for a small, hand-picked first group; not yet for a broad rollout. Plan
doc for the testing legs: `docs/Testing/fuzz-and-adversarial-review-plan.md` (merged in
PR #43).

**Check before sending invites**
- [x] **Deploy the Leg 3 scoping/auth fixes** (`security/scoping-adversarial-review`):
      until then any production Admin can take over the super-user account and logged-out
      visitors can open most pages. See "Leg 3 follow-ups" below. *Done 2026-10-12:* Doug
      ran `deploy-web.yml` after PR #52 merged, which deployed `master` with Leg 3, R0 and
      the layout fixes (R11, R13, R6, R12).
- [x] **Fix R0 (parent-cycle crash) first.** Fixed 2026-10-11 on `fix/r0-parent-cycle`
      (code + tests done; **not deployed yet**, since `deploy-web.yml` is manual-only, so
      production still has the crash until this merges and is deployed). Also run
      `scripts/check-parent-cycles.sql` against production before or right after
      deploying, to see whether a loop is already saved there. See
      `[LAYOUT FUZZ 2026-10-10] R0` below. *2026-10-12:* deployed (see above), and
      `check-parent-cycles.sql` returned zero rows against production: no saved loops.
- [x] **Confirm PR #39's fixes (and everything merged since) are actually deployed.**
      `deploy-web.yml` is manual-only, so merging to `master` does not deploy.
      *Done 2026-10-12:* the deploy above shipped `master` as of PR #52, which includes
      PR #39 and everything since.
- [ ] **Confirm every production user has a `UserFamily` row.** The 2026-07-04 entry below
      says production "almost certainly" lacked them (a user without one logs in fine but
      sees a permanently empty tree). The docs don't record whether the backfill was ever
      done in prod. Check the existing ~5 users, and that a new registration creates the row.
      *2026-10-12:* all 5 production accounts have exactly one row, all in "My Family"
      (two Admin plus the super-user as Admin, two Member), via the new read-only
      `scripts/check-user-families.sql`. Not yet confirmed: that a NEW registration
      creates the row. Rerun the script after the next real or test sign-up.
- [x] **Test on a real phone** (touch, mobile Safari/Chrome). Prior mobile testing was
      emulated via viewport resize or desktop-width CSS tricks. *First pass 2026-10-12
      (Doug, on production):* "looks good so far", with two dings, fixed on
      `fix/phone-test-polish` (not deployed yet): (1) the mobile control panel (opened
      by the AppBar identity caret) dropped in with an animation but vanished instantly
      on close. It now plays the same `ft-nav-close` animation as the nav drawer before
      unmounting (`MobileControlPanelTests.Closing_PlaysCloseAnimation_ThenUnmounts`).
      (2) A profile photo whose URL no longer loads showed the browser's alt text squeezed
      into the avatar circle. The detail drawer now shows the initials with a
      broken-image badge and "Photo couldn't be loaded", broken gallery thumbnails show a
      broken-image tile, and the canvas node falls back to initials
      (`BrokenPhotoFallbackTests`). Both are covered by bUnit tests, verified failing
      against the old components. Neither has been looked at in a real browser yet; check
      both on the phone after the next deploy. Why the photo URL is broken in the first
      place hasn't been investigated (a deleted blob? an expired or external link?).

**Fixed 2026-10-11 (smoke test): signed out, `/faq` -> "Go to dashboard" froze the page behind a red banner**
- [x] Found during `docs/Testing/production-smoke-test-checklist.md` section 1. Two bugs
      stacked. (1) `Routes.razor` wrapped the `NotAuthorized` content in its own
      `<LayoutView Layout=MainLayout>`, but `AuthorizeRouteView` already renders that content
      inside `DefaultLayout` (also `MainLayout`). Navigating from one `MainLayout` page into a
      protected page nested a second `MainLayout`, so two `MudPopoverProvider`s existed and
      MudBlazor threw "already a subscriber ... 'mud-overlay-to-popover-provider'", which
      killed the circuit (URL changed, old page stayed, banner appeared). Removed the inner
      `LayoutView`. Regression test:
      `RoutesAuthorizationNavigationTests` (verified failing against the old `Routes.razor`).
      (2) The banner itself rendered as a tall red slab on the left edge: `MudBlazor.min.css`
      loads after `app.css` and ships its own `#blazor-error-ui` rule (`left:0; bottom:0;
      width:100%`, error-palette red) at equal specificity, so it beat our amber top-centre
      toast. Prefixed our selectors with `html body` so they win regardless of load order.
      No automated test for the CSS (bUnit can't see cascade); checked in a real browser.

**Fixed 2026-10-11 (smoke test): Admin > Users "Generate link" stayed disabled until the email field lost focus**
- [x] `UsersTab.razor`'s invite email `MudTextField` bound on blur, so `_inviteEmail` stayed
      empty while typing and the button's `IsNullOrWhiteSpace` check kept it disabled. Added
      `Immediate="true"` and gated the button on a valid email format (same rule as
      `StoryInviteDialog`) so it enables as soon as a valid address is typed. Not covered by a
      bUnit test: `UsersTab` needs fakes for `IAuthService`, `IAdminUserService` and
      `UserManager<AppUser>`; verified by build and the existing suite only.

**Fixed 2026-10-11 (smoke test): "Link to your tree" button cut off after registering on shorter windows**
- [x] `Register.razor` kept the whole sign-up form on screen after a successful registration
      and appended the "You're all set!" block underneath it, so the only next step
      ("Link to your tree") landed below the fold on shorter windows. The form (heading,
      invite banner, Google button, fields) now renders only while `!_registered`; the card
      shows just the logo plus the success block. Regression test:
      `RegisterSuccessStateTests` (verified failing against the old markup). Not checked in a
      real browser at the reported window size: the app blocks iframing, so I couldn't emulate
      a short viewport.

**Fixed 2026-10-11 (smoke test): "Tip: Drag to explore the tree" toast showed twice**
- [x] `Home.razor`'s `OnAfterRenderAsync` can be re-entered while an earlier call is still
      awaiting `localStorage.getItem("ft-treehint")`; both calls saw "not seen yet" because
      the guard flag was only set after the read. The flag (`_treeHintChecked`) is now set
      before the first await. As a safety net for this recurring class of bug,
      `ToastService.Show` now skips a toast identical (type, message, title) to one still
      showing. Regression test: `ToastServiceTests` (verified failing without the dedup). The
      `Home.razor` race itself has no automated test; `Home` is too heavy to render in bUnit.

**Fixed 2026-10-25 (A4): signed-out visits to protected pages land on `/?ReturnUrl=...` and the path is dropped after login**
- [x] Cookie auth challenges redirect to `/?ReturnUrl=%2Fadmin` (the checklist's "redirect to
      login" outcome, so not a security issue). Nothing in the app reads `ReturnUrl`, so after
      signing in the user lands on the tree instead of the page they asked for. Decide whether
      to honour it (local paths only, to avoid an open redirect) or leave it. Honoured,
      local paths only, since 2026-10-25 (A4, `LoginRedirect`).

**Bug: page flashes and loads twice on arborkin.com (reported 2026-10-10)**
- [x] **Turn off prerendering for the interactive render mode (done 2026-10-11).**
      `App.razor` used `@rendermode="@InteractiveServer"` on both `<HeadOutlet>` and
      `<Routes>`; that built-in mode prerenders, so the browser painted a static server
      render, then the SignalR circuit connected and replaced it with a second, fresh
      render. Confirmed first: `curl` of `/` and `/faq` returned fully rendered page
      content plus `prerenderId` markers. Fix: `new InteractiveServerRenderMode(prerender:
      false)` on both outlets, plus a static `#ft-splash` spinner in the HTML shell that
      `Routes.razor` removes (`ftHideSplash`) on its first render. After: raw HTML holds
      only the splash; the page renders once the circuit connects, title set, splash gone,
      no errors in the app log. Full solution tests pass, including the 9 E2E tests.
      Not done: an automated check that the raw HTML stays prerender-free, and a look at
      it on a real phone or slow connection. Open Graph tags were already gated on
      `_ready`, so they never reached crawlers via prerender; unchanged. Deploy is manual.
- [ ] **Same flash also happens loading the canvas after authenticating (reported
      2026-10-10).** Login is a real form POST to `/auth/do-login` followed by a full-page
      redirect to `/`, so it goes through the same prerender-then-circuit double paint as
      a cold load; the prerender fix above (2026-10-11) should cover that part. But the post-login
      path also has its own sequence on top of it: auth-state spinner -> `_loading`/`_ready`
      spinner (waiting on focus resolution and the `localStorage` read in
      `OnAfterRenderAsync`) -> tree renders -> `canvas-interaction.js` applies the saved
      position and reveals the canvas. Re-test this path separately on production after
      deploying the prerender fix (not verified: no signed-in local session): if a visible jump remains, the cause is that multi-step reveal, not
      prerendering, and needs its own fix. Not investigated yet.

**Google sign-in**
- [ ] **Verify Google sign-in end to end in production, and add automated coverage.**
      Already built (`/auth/google`, callback with its three cases; new accounts go through
      `AuthService.RegisterExternalAsync` since 2026-10-25)
      but only registered when `Google:ClientId`/`Google:ClientSecret` are set, and listed
      under "Not covered this pass" in the 2026-09-11 section. Confirm production
      credentials and redirect URIs for arborkin.com, then test with a real Google
      account: new account (and that it gets a `UserFamily` row), existing-email linking,
      returning user, and behaviour under each `Auth:RegistrationMode`. The E2E suite
      can't use real Google, so add tests around the callback logic instead.
      (Scope assumed from conversation; adjust if the intent was different.)

**Testing legs (see the plan doc for full detail; each on its own branch)**
- [x] **Leg 1: layout fuzz harness** (`testing/layout-fuzz-harness`, PR #44, done
      2026-10-10) — property-based tests over random genealogies with invariants (no
      overlaps, every person once, children below parents, determinism, stability under
      edits, no crashes/NaN). First run found root causes R0-R10, triaged into the
      "Layout Fuzz Harness: first-run findings" section below. Token usage recorded in the
      plan doc.
- [x] **Leg 2: layout transition-bug hunt** (`testing/layout-transition-regressions`,
      done 2026-10-11) — `FamilyTreeLayoutTransitionTests`: 12 before/after pairs, each
      run with ascending and descending GUIDs. 7 pass and now guard their transition; 5
      are skipped, pointing at R1, R4/R7, and the three new entries R11-R13 in the
      "Layout transition hunt" section below. Adoption turned out to be a dormant product
      gap, not a layout bug (entry in the same section). Token usage recorded in the plan doc.
- [x] **Leg 3: adversarial review of family-scoping and auth** (`security/scoping-adversarial-review`,
      done 2026-10-10) — `/code-review xhigh` plus a manual pass found S1-S9 (see
      `docs/security.md`, "Scoping and auth adversarial review"). Fixed S1 (anonymous
      page access and anonymous creates), S2 (Admin → super-user takeover via copyable
      reset links; Users/Audit/Activity now SuperUser-only), S3/S4/S6 (cross-family
      reads, writes and name oracles across Person, Relationship, Medium, Story and
      StoryInvite services, plus tree linking) and most of S5 (story responses and
      Open-mode invites now join the right family). Added
      `CrossTenantMatrixTests` (96 cases incl. positive controls; 57 of the first 90
      failed before the fixes, the 6 added later each failed first too) and
      `PageAuthorizationTests`. E2E suite passes (9/9). Token usage recorded in the plan doc.

**Leg 3 follow-ups (2026-10-10, from the scoping/auth review; see `docs/security.md`)**
- [ ] **Deploy and check before inviting anyone.** The S1/S2 fixes only help once
      deployed (`deploy-web.yml` is manual). Until then, make sure no one but the owner
      holds the Admin role in production (S2 is exploitable by any Admin).
- [ ] **Check how many `Family` rows production has.** S3/S4/S5 only leaked with two or
      more; not checked in the review (no production access).
- [x] **S7: sessions survive revocation.** Fixed 2026-10-25 (A4, see Outreach readiness). Add security-stamp validation to the
      application cookie (`OnValidatePrincipal`) so demoting an Admin or resetting a
      password ends existing sessions; Blazor circuits also need a revalidating
      `AuthenticationStateProvider`. Remove or surface the second Admin source,
      `AppUser.IsAdmin` (the Users tab can't see or clear it).
- [ ] **S8: blob privacy.** Code done 2026-10-25 (A4, see Outreach readiness); making the
      container private is Doug's step there.
- [ ] **S5 remainder:** the super-user's own invites, Google sign-up in Open mode and
      plain Open-mode signup still land in the oldest family (documented as a
      single-family assumption). Needs a family picker or per-family invites before a
      second family uses Open mode.
- [ ] **Unscoped admin tabs outside the review's scope:** ~~Messages~~ (fixed 2026-11-19,
      `fix/messages-scope`: `UserMessageService.GetAllAsync`/`MarkReadAsync` refuse anyone but
      the super-user and the tab is hidden for family Admins, since every family writes to
      the owner's one inbox; `CrossTenantMatrixTests.Messages_DenyFamilyAdmin_AndSuperUserReadsThem`
      fails against the old service; not yet seen live). ~~Admin Dashboard stats~~ (fixed
      2026-11-24, `fix/dashboard-stats-scope`: `DashboardService` counted every family for every
      Admin and listed the latest audit entries of all of them. A family Admin now gets their own
      family's counts, and audit entries made by their family's members, since `AuditLog` has
      no family column. The super-user keeps the site-wide view, and a Member or anonymous
      caller gets nothing. The tab says "Your family" or "All families on ArborKin", and a
      family Admin sees a Relationships card instead of "Families: 1".
      `CrossTenantMatrixTests.Dashboard_*`. Not yet seen live.)
- [ ] **S9 lows:** ~~`Auth:RegistrationMode` fails open when missing or mis-cased~~
      (fixed 2026-10-25, A4); story-invite `IsUsed` check-then-set race (double submit makes two stories);
      CR/LF in names/places injects GEDCOM records; null MIME type skips the upload
      allow-list (and the size error says 50 MB for an 8 MB limit); ~~`/auth/do-login`
      ignores `?ReturnUrl=`~~ (fixed 2026-10-25, A4).
- [x] **Package advisories, first pass** (fixed 2026-10-24, `fix/image-format-allowlist`):
      Core's ImageSharp reference was affected, not just the test project's. Bumped
      `SixLabors.ImageSharp` 3.1.11 -> 3.1.12 (still vulnerable) and pinned
      `System.Security.Cryptography.Pkcs` 10.0.13 (was 9.0.4 via `Microsoft.Data.SqlClient`,
      two advisories). `MediumService` now rejects uploads whose actual bytes are a format
      other than JPEG/PNG/WebP/GIF, whatever MIME type the browser sent, and only decodes
      those four. Before, a TIFF labelled `image/jpeg` reached ImageSharp's vulnerable TIFF
      decoder. Regression test:
      `MediumServiceTests.CreateAsync_DisallowedFormatLabelledAsJpeg_IsRejectedAndNotUploaded`.
- [ ] **Package advisories, still open:** ImageSharp's ICC-profile allocation advisory is
      still reachable through ordinary JPEG/PNG uploads; only a licensed ImageSharp (3.2.0
      or 4.1.2+) fixes it, and both fail the build without a Six Labors license key. Doug
      decided 2026-12-11 to accept this and stay on 3.1.12 (see Decisions). `AngleSharp` 1.1.2 (moderate, via bUnit) is tests only, never
      deployed. Details: `docs/security.md`, A03.
- [ ] **Non-security bugs found by the same review (not fixed, not verified by test):**
      ~~PersonAdd's post-create `UpdateAsync` (photo back-fill, sibling linking) fails
      silently for Members yet toasts success~~ (fixed 2026-10-25, Outreach A2);
      ~~`RelationshipService` canonical GUID ordering inverts Parent/Adopted rows~~ (fixed
      2026-12-24, `feat/also-their-child`: the other-parent tick box was its first caller;
      `RelationshipDirectionTests`); ~~`RelationshipService.UpdateAsync` always fails on an active spouse
      (counts itself as the other marriage)~~ (fixed 2026-10-25, Outreach A2); ~~`RestoreAsync` revives relationships to a still-deleted
      partner~~ (fixed 2026-10-25, B7); the unfiltered `(PersonAId, PersonBId, Type)` unique index blocks re-adding
      a soft-deleted pair; ~~`PersonService.CreateAsync` isn't transactional~~ (fixed 2026-10-25,
      `fix/small-backend-bugs`: person and links save in one transaction inside the retry
      strategy; `PersonCreateTransactionTests` in the E2E project, because InMemory ignores
      transactions);
      ~~`GetAllAsync` loads every relationship in the database then filters in memory~~
      (fixed 2026-10-25: filtered in SQL against the caller's visible people);
      a story-invite respondent who already has an active `UserInvite` gets a broken
      `/register?invite=` link (`Fail` never sets `Data`); ~~`AdminUserService`'s pending
      invites/resets include accepted, cancelled and completed rows~~ (fixed 2026-10-25,
      `AdminUserServiceTests`).

---

## Layout Fuzz Harness: first-run findings (2026-10-10)

*2026-10-17:* PRs #53-#59 deployed. R5 fixed (PR #60, item 1 below). R8 no longer
reproduces (item 2, `fix/r8-orphan-sibling-partner`). Next: the R7/R6 leftovers (item 3).

*2026-10-16:* PRs #60-#62 merged and deployed. Item 3 partly done on `fix/r7-r6-leftovers`:
the "sibling at the inner edge" block is fixed (see R6). Over 5,000 generated families free
of the R2 shape (base seed 777), families with a split couple went 59 → 47; cross-root
splits 12 → 2. What's left of item 3 is mostly geometry, not placement: 17 of the 47 are
three people all coupled to each other, 11 have someone in three or more couples. Neither
can meet Invariant 4 with couples drawn `SpouseSpacingX` apart and nobody between spouses.
Decision for Doug: give the fuzz invariant the same per-person exemption `AssertSound`
already has. The other ~19 are partners who each head a family of their own (Doug Lee,
centered over his children, can't slide toward his ex-wife), which is item 3's real rest.

**Status as of 2026-10-16.** Fixed and merged: R0, R1, R3, R6, R10, R11, R12, R13, plus
the R2, R4 and R7 parts noted in their entries (PRs up to #58). **Deployed** only through
PR #52 (2026-10-12). PRs #53-#58 (phone polish, R1, R2, R3, R7/R4 part, R7 bridge/R10)
are on `master` but not live until `deploy-web.yml` is run again. Still open, in
suggested order:
1. **R5**: same-named people can swap sides between page loads (`GetAllAsync` has no
   tiebreak after LastName/FirstName). Production-reachable with an ordinary tree; small
   fix (sort by `Id` as the last key, ideally inside the engine). Invariants 5b/5c.
2. **R8**: an orphan sibling with a partner is anchored to the sibling, not the partner.
3. **R7/R6 leftovers**: Invariant 4 still excludes `SpouseAnchoredPartner` (people in
   3+ couples; two partners who each head a family, e.g. Lauren 280px from Marc).
   *2026-10-16:* the sibling-at-the-inner-edge block is fixed; see the note above.
4. **R4 rest** (`AnchorPlacedPerson`: two root groups at one X), **R9**, **R2 (b)**, and
   the shape where two marriages cross between the same two sibling sets (partners 440px
   apart with the other couple between them; found 2026-10-15, no test yet).
5. Housekeeping: bump `SixLabors.ImageSharp` 3.1.11 in the test project (NU1902/NU1903
   advisory warnings on every build). *2026-10-24:* bumped to 3.1.12; the warnings stay
   until 4.x (see "Package advisories, still open" above).

Added `tests/FamilyTree.Web.Tests/ServiceTests/FamilyTreeLayoutFuzzTests.cs` (Leg 1 of
`docs/Testing/fuzz-and-adversarial-review-plan.md`, branch `testing/layout-fuzz-harness`):
CsCheck generates random genealogies, runs them through the production path
(`Person`/`Relationship` rows → `PersonMapper` → LastName/FirstName order →
`CoupleHelper.Derive` → `ComputeLayout`) and checks the plan's 7 invariants on 200
pinned-seed cases per invariant (env vars `FAMILYTREE_FUZZ_ITER` / `FAMILYTREE_FUZZ_SEED`
override; `FAMILYTREE_FUZZ_SOAK=1` runs the local-only soak). Failures shrink to a minimal
family and print a replay seed.

The first run failed 6 of the 8 active invariants. Triage found the root causes below.
None are fixed on the harness branch (each gets its own branch and before/after test).
Every full-domain invariant that fails is `[Fact(Skip = ...)]` pointing here by its R-number. Where a
useful domain is left, an `_ExcludingKnownOpen` twin runs the **same** invariant over
families without the known-open shapes (`KnownOpen` enum in the test file), so the harness
still guards everything else. When fixing one: un-skip its full-domain tests and delete its
`KnownOpen` flag in the same PR. Triage was confirmed by locally patching the engine with a
candidate fix and re-running (patches reverted, never committed): the R1 patch alone makes
full-domain Invariant 6 pass 1,500/1,500, and a vertical-distance collision check removes
most Invariant 1 failures (R4).

Two deliberate interpretations of the plan's wording, both documented in the test file:
Invariant 4 asserts "share a Y" only for couples where **neither** partner has a birth date
(the Y axis is a birth-year timeline, so dated spouses born years apart are meant to differ);
Invariant 6 allows an unrelated component to shift as a **rigid whole** (a wider neighbour
or a new min birth year legitimately moves it) but not to deform.

Re-break check (reverting old fixes one at a time against the active tests): reverting
spouse birth-year inference (2026-07-04) fails the Invariant 6 twin; reverting
"root group must be primary for EVERY parent" (2026-07-07, AND→OR) fails the Invariant 4
twin. Reverting "primary group prefers children" (2026-07-07) or dateless-component
seeding (2026-09-09) is only caught by the skipped full-domain invariants, and reverting
the couple-gap reservation (2026-09-18) or sibling depth propagation is not caught at all
(no invariant covers "nobody between spouses" or node size). So the harness doesn't yet
replace `FamilyTreeLayoutEngineTests`. It covers ground those tests don't.

- [x] **[LAYOUT FUZZ 2026-10-10] R0 — CRITICAL: a Parent cycle crashes the whole web
      process. FIXED 2026-10-11 (`fix/r0-parent-cycle`; fix not deployed yet, see below).**
      `PlaceGroup`/`MeasureGroup`/`MarkDescendants` recurse forever on a cycle
      reachable from a root, and a StackOverflow can't be caught. In Blazor Server it kills
      the App Service process for every family, and anyone loading that tree would
      crash it again. Reachable from the UI as far as the code shows (not yet reproduced in
      a running app): `PersonForm` puts no cap on parent count and doesn't exclude
      descendants from the parent picker, and `PersonService` doesn't validate.
      Minimal repro (`Invariant7b_ParentCycleDoesNotCrash`): Root+Root2 are parents of A,
      A is parent of B, B is also recorded as A's parent (A has 3 parents). With only 2
      parents the cycle is incidentally unreachable (A's cycle parent forms a couple group
      with A's root parent, and that group is never a root). Confirmed: `Test host process
      crashed : Stack overflow`. Fix direction: reject cycles in `PersonService`
      (ancestor check on parent add) **and** make the engine cycle-safe (visited set in
      the three recursions), because bad data may already exist. Fix before inviting more people.

      **What was done (2026-10-11):**
      - *Prevention.* `ParentGraph` (`FamilyTree.Core/Services`) answers "would this link
        close a loop". Checked on every path that can persist a Parent row:
        `PersonService.CreateAsync` and `UpdateAsync` (both the parent and the child lists,
        and only links the save *adds*, so someone already stuck in a loop can still be
        edited and can remove the bad link), `PersonService.RestoreAsync` (restoring
        resurrects cascade-deleted Parent links, which can recreate a loop if the tree
        changed meanwhile), `RelationshipService.CreateAsync`/`UpdateAsync` (judged in both
        the requested and the stored direction, see the canonical-GUID-order note under
        "Non-security bugs found by the same review"), and `ClaudeImportService.CommitAsync`
        (UI deactivated, code still there). `AuthService.LinkUserToTreeAsync` and
        `CreateUnlinkedPersonAsync` need no check: they only link a person they just
        created, who has no other links, so one new edge cannot close a loop (pinned by
        characterization tests that fail if either flow ever starts writing an edge that
        doesn't involve the new person). A rejected save returns `ServiceResponse.Fail("X
        is already Y's descendant, so they can't also be Y's parent. That would create a
        loop in the family tree.")`; the Add/Edit pages already toast any failed save
        (pinned by `ParentLoopRejectionUiTests`). The parent picker in `PersonForm` still
        offers descendants and is not filtered (UX follow-up if wanted; the service is the
        enforcement point).
      - *Defense.* The engine's four recursions that follow the parent-group chain
        (`MarkDescendants`, `MeasureGroup`, `PlaceGroup`, and `ReorderCrossEdgeChildren`,
        which the original entry didn't list) now refuse to re-enter a group already on the
        **current path**. It is a path guard, not a global visited set, on purpose: a
        child with 3 recorded parents sits under more than one group and must still be
        walked both times, so trees without a cycle lay out identically (verified:
        12,000 random acyclic layouts, byte-identical JSON against the pre-fix engine).
        On a cycle the closing link is just not followed: every person is still drawn once
        and the loop is logged as a warning naming the people (once per engine instance).
      - *Existing data.* `DataIntegrityService.FindParentCyclesAsync` (read-only, super-user
        or unattended only) and `scripts/check-parent-cycles.sql` (read-only T-SQL, to run
        against production yourself). Nothing was run against production.
      - *Tests.* `ParentCycleWritePathTests`, `ParentCycleIntegrityTests`,
        `FamilyTreeLayoutEngineCycleTests` (every shape run under 3 people-list orders,
        since the crash depends on list order), `ParentLoopRejectionUiTests`;
        `Invariant7b_ParentCycleDoesNotCrash` un-skipped; new `Invariant7c` (random
        families with 1-2 injected cycles, incl. self-parent) plus a generator sanity test.
        There was no `KnownOpen` flag for R0 (only the skipped test), so nothing to delete.
      - *Left alone, not part of R0* (fixed 2026-12-24). The latent Parent-direction inversion in
        `RelationshipService` is still open (entry below); the new loop check just
        accounts for it.
- [x] **[LAYOUT FUZZ 2026-10-10] R1 — a person linked only by an ended marriage is laid
      out as a separate tree.** *Fixed 2026-10-11 on `fix/r1-former-spouse-component`:*
      `IdentifyConnectedComponents` now follows `FormerSpouseIds`. Added
      `FamilyTreeLayoutTransitionTests.DatelessMarriageEnds_ExSpouseStaysOnPartnersRowAndChildStaysBelowParent`
      (the Ann/Willa/Max repro as a before/after pair; fails on the old code). Un-skipped
      `Invariant6` (it failed on the old code too) and `ChildlessSecondMarriageEnds_FormerSpouseStaysBesidePartner`
      (passes on the old code as well, so it was never really blocked by R1), deleted the
      `FormerSpouseOnlyLink` flag and the Invariant 6 twin, and dropped R1 from the skip
      reasons of Invariants 1, 3 and 4, which stay skipped for R2–R9. The Doug (1900)/Harvey
      (1908) pair on its own already sat together before the fix, so the 440px gap needed
      more of the family around it; not reproduced separately.
      Original report: `IdentifyConnectedComponents` follows Parent/Child/Spouse/
      Sibling but not `FormerSpouseIds`. A former spouse with no other relatives becomes their own
      component: placed 320px+ to the side, and if dateless, seeded at the current year,
      which then leaks into the ex's inferred year (spouse inference runs before parent
      inference). Repro: Ann is parent of Willa; Max *was* married to Willa; all
      dateless → Willa renders on Ann's row. Also: Doug (1900) was married to Harvey
      (1908) → Doug 440px away. Fix direction: add `FormerSpouseIds` to the component BFS
      (`ComputeLineageSideDistances` already includes it, with a comment explaining why).
      Fails Invariants 3, 4, 6.
- [ ] **[LAYOUT FUZZ 2026-10-10] R2 — couples split apart in blended families.** A couple
      only gets a placement slot if it is the primary group of **both** partners. When one
      partner also has children outside the couple, and the couple has children, or the
      other partner has children elsewhere or recorded parents, the partners land
      240-360px apart. Repros: Rose (child Bud, alone) married to Ellen (child Ellen Jr,
      alone), no shared children → 360px apart. Ann married to Doug (child Willa) but also
      co-parent of Bill with Dora → Doug 360px from Ann. Common in real families (remarriage
      with children from both sides). Fails Invariant 4. *2026-10-12 (R11 fix):* the
      subset where the second partner has no parents on the tree and no other group now
      lays out correctly (placed beside the shared person, children under them). Still
      open when that partner has recorded parents, children by someone else, or the
      person's primary group is a single-parent group (both Rose/Ellen repros above).
      *2026-10-12 (R6/R12 branch `fix/r6-r12-r2-split-couples`):* the Rose/Ellen repro
      is fixed (they were 360px apart only because of the R6 slack; new test
      `TwoSingleParentsMarry_PartnersSitTogetherAboveTheirOwnChildren` fails on the old
      engine at exactly 360px). Over 5,000 generated families, Invariant 4 failures in
      R2-flagged families went 2,005 → 1,826. What's left: (a) a person whose childless
      marriage is their spouse's primary group gets placed under the spouse's parents,
      away from their own former partner and child (fuzz seed 880, `PCG(880, 777)`: Ellen
      Kuh married to Ellen Small, formerly married to Max Small with child Gish, ends
      520px from Max). Likely fix: when a child's primary couple isn't the other
      partner's primary, place only the child there and treat the couple as split. (b)
      Couples `CoupleHelper` derives from a child with three recorded parents, often
      across generations (a great-grandmother "co-parenting" with a grandson), which
      can't all sit together; mostly a fuzz artifact. The `PartnerWithChildrenElsewhere`
      flag stays.
      *2026-10-11 (branch `fix/r2-blended-family-couples`):* the Ann/Doug/Dora repro above
      was already fixed (Ann and Doug 200px apart in both GUID orders). Fixed three more
      pieces, each with a `FamilyTreeLayoutTransitionTests` pair run under both GUID
      orders that fails without that piece:
      1. **Children with no other recorded parent were never placed.** A person whose
         primary group is a couple (Pat and Alex, child Kim) can also have children with
         nobody else recorded (Kit, Kat). That single-parent group was never a root, so
         its children fell to the safety net at the right edge, past Pat's siblings, and
         their spouses landed on top of other nodes. It now hangs on Pat's free side like
         an R11 second marriage with no partner node
         (`ChildrenWithNoOtherRecordedParent_SitUnderThatParentBesideTheirMarriage`). A
         person who already has an attached second marriage keeps it; their
         single-parent children still go the old way.
      2. **A single parent couldn't carry an attached marriage.** Ann has a son with no
         other parent recorded and marries Lauren (no other relatives); Lauren went to the
         spouse safety net and could walk off the left edge. The attachment now also
         works when the primary group is single-parent, on the right
         (`SingleParentMarriesSomeoneWithNoOtherRelatives_PartnerSitsBesideThem`).
      3. **(a) above is fixed** with a different approach from the one suggested: a
         partner with no parents on the tree now belongs, in the cross-root check, to the
         family whose group is their primary one, so Ellen Kuh's remarriage into
         Florence's family is a cross-root couple and gets the existing adjacency and pull
         (`RemarriageIntoAnotherFamily_ParentlessPartnerSitsBetweenBothPartners`).
         Partners who have parents are left alone; claiming them too broke
         `CrossRootCouple_StillDetectedWhenOneSideIsNestedUnderAGrandparent`.
      Also: a couple carrying an attachment turns so it hangs away from a child's
      cross-root marriage (`AttachedFamilyHangsAwayFromACrossRootMarriage`; fails with
      the turn disabled). Over 5,000 generated families (base seed 777), compared with
      the engine before this branch: in families where nobody has more than two partners
      or a child more than two parents, Invariant 4 failures 907 → 896, split couples
      1,078 → 1,052, overlapping nodes 665 → 584, nodes past the left edge 254 → 191,
      children more than 600px from a parent 1,980 → 1,291. Over all families: overlaps
      1,127 → 984, left-edge 397 → 300, far children 4,070 → 3,138, split couples
      3,138 → 3,132. **Worse:** total excess distance of split couples, 276k → 330k px
      (realistic) and 909k → 1,066k px (all). It's mostly a child now placed under their
      parent, in an attached group, whose spouse heads a family elsewhere; before, both
      were dumped at the edge near each other. The descendant walk doesn't follow
      attached groups, so those marriages aren't cross-root couples. Making it follow
      them was tried and made split couples worse (1,054 → 1,135 in realistic families,
      measured before piece 3 above), because of R6's own open limits. Still open: that, and (b).
- [x] **[LAYOUT FUZZ 2026-10-10] R3 — dateless birth-year inference is greedy and
      order-dependent. FIXED 2026-10-15.** Pass 1 takes the first available evidence
      (children, then siblings, then spouses, then parents) in list order and never
      reconciles. Results were: a child on the **same row** as a parent (Marc → Bud, Gish;
      Bud → Bud Jr; Gish → Doug; Bud Jr + Gish co-parent Ray → Ray takes half-sibling
      Doug's year = Bud Jr's year), a child inferred only 3 years after a parent, and
      dateless partners on different rows (Ann from 1 dated child, husband Marc from 2).
      New families start fully dateless, so this hit exactly the people being invited.
      **Fix:** inference is unchanged; `EnforceGenerationConstraints` runs after it. It
      never moves anyone with a recorded birth date. A parent/child gap under 20 years
      moves the undated child down, or, when a dated descendant below the child forbids
      that (its "ceiling"), the undated parent up. Dateless current/former spouses and
      co-parents of one child are then brought to a single year, no higher than their
      dated descendants allow. The loop ends on a parent/child pass, so a child never
      renders level with a parent even for contradictory data (a woman married to both a
      father and his son). `Invariant3` is active with no exclusions, and the
      `DatelessCouple` flag is gone from the fuzz harness. Regression pairs:
      `FamilyTreeLayoutTransitionTests.DatelessChildInferredFromHerOwnChild_...` and
      `DatelessHusbandGainsAnOlderChildByAnother_...`. Not fixed: the `DatelessPerson`
      exclusion on `Invariant1`'s twin stays, because dateless families also reach the
      R4/R9 placement collisions (e.g. a former-spouse partner placed 55px from a dated
      person, found at 3,000 iterations); that is R4/R9's work, not inference.
- [ ] **[LAYOUT FUZZ 2026-10-10] R4 — refinements to the open 2026-09-09 near-miss-Y
      overlap bug (entry below).** The fuzzer confirms it and adds two details: (1) the
      suggested fix `Math.Abs(n.Y - anchor.Y) < diameter` is not enough. The collision has
      to be checked at the **placed person's own** Y, not the anchor's (Sarah 1922, orphan
      sibling of Doug 1917, overlapped Doug's half-brother Bud 1914 even under the
      anchor-Y version). (2) The `FindOpenXAdjacentTo` "last resort: accept overlap" return
      is reachable in generated families. Spouse-anchored partners hit it too: Rose,
      married to Max 1935, overlapped Max's co-parent Dora 1944. Fails Invariant 1.
      *2026-10-15 (with R7):* detail (1) is fixed: `FindOpenXAdjacentTo` checks at the
      placed person's own Y with real node sizes. The `AnchorPlacedPerson` exclusion stays
      on `Invariant1`'s twin: at 3,000 iterations without it, the fuzzer still finds two
      root groups drawn at the same X a few rows apart (Willa Fleishman 1885 on Willa Lee
      1882, with Harvey Lee in three couples and two sibling links), which isn't the
      anchor search.
- [x] **[LAYOUT FUZZ 2026-10-10] R5 — layout depends on the order of the people list.**
      `CoupleSortKey`, `ComputeDepths` (first person), Pass 0.5 seeding (`component[0]`),
      inference order (R3) and component order all read list position. Shuffling the list
      swaps unrelated trees left/right, which is just design. The production-reachable part:
      `PersonService.GetAllAsync` sorts by LastName, FirstName only, so same-named people
      come back from SQL in no guaranteed order and the tree can rearrange between page
      loads. Repro: Doug with two children both named "Gish Kuh" → they swap sides.
      Historically common (a child named after a sibling who died). Fix direction: add
      `.ThenBy(p => p.Id)` in `GetAllAsync`, or sort inside the engine. Fails
      Invariants 5b, 5c.
      **Fixed 2026-10-17** on `fix/r5-same-name-tiebreak` (not deployed yet).
      `ComputeLayout` now starts with `CanonicalOrder`: people sorted by LastName,
      FirstName (invariant culture, case-insensitive, close to SQL Server's collation),
      then `Id`; couples by their partners' positions in that order, children within a
      couple likewise. Inputs aren't mutated. Sorting in the engine rather than in
      `GetAllAsync` also covers whole-list shuffles (5b), not just name ties. Callers
      already pass name order, so a live tree only changes where two people share a full
      name. Invariants 5b and 5c are un-skipped; both failed with the sort disabled.
      Added `FamilyTreeLayoutTransitionTests.SameNamedChildrenReturnedInEitherOrder_NobodyMoves`
      (the Gish Kuh repro), also confirmed failing without the fix.
- [x] **[LAYOUT FUZZ 2026-10-10] R6 — DESIGN QUESTION: cross-root couples always sit
      ~360px apart.** The cross-root step reserves `OrphanBufferX` (240px) between the two
      bridged root groups on purpose (2026-07-07, so Morton-style orphan siblings have
      somewhere to land), which puts the partners about 360px apart, past
      `SpouseSpacingX` (200). Not changing the invariant. Doug to decide: accept the gap
      (then Invariant 4's bound needs an explicit cross-root exception, recorded as a
      decision) or only reserve the buffer when an orphan sibling actually needs it.
      *2026-10-12:* `FamilyTreeLayoutTransitionTests.OrphanSiblingMarries_NextToAFamilyWithACrossRootMarriage`
      skips `AssertSound` only because of this gap (Marc and Ellen 560px apart before and
      after the edit). Add it back in the PR that fixes R6.
      **Fixed 2026-10-12** on `fix/r6-r12-r2-split-couples` (not deployed yet). Doug
      approved "reserve the slack only when an orphan sibling needs it", but that turned
      out to break the R13 transition: an orphan sibling marrying stops being a root
      individual, the slack disappeared, and the right-hand family shifted 240px. What
      shipped instead: (1) the slack is still always reserved, but **after** a run of
      forced-adjacent families (and their R13 sibling followers) instead of between the
      two families the couple joins, so the orphan still has room and nothing moves when
      they marry; (2) after placement, a cross-root partner with nobody placed under them
      (a leaf) slides toward the other partner, never past the far side of their own
      parents (`CrossRootCouple_StillDetectedWhenOneSideIsNestedUnderAGrandparent` pins
      Marc between Bud and Florence), and only if they don't land on anyone, inside
      another couple, or with someone between the two of them. `AssertSound` is back in
      `OrphanSiblingMarries_NextToAFamilyWithACrossRootMarriage` (Marc and Ellen now
      200px apart); it fails on the old engine. Over 5,000 generated families, Invariant 4
      failures in cross-root families went 706 → 571 (all families 2,184 → 1,970) and
      Invariant 1 overlaps 884 → 799. The `CrossRootCouple` exclusion stays: the pull is
      still blocked when a sibling sits at the partner's inner edge, or when both
      partners head families of their own (fuzz seed 0..199 at `PinnedSeed` still
      finds such cases).
      *2026-10-16 (branch `fix/r7-r6-leftovers`):* the sibling-at-the-inner-edge block is
      fixed, in two pieces. (1) Step 3's inner-edge sort only reordered the group holding
      the cross-root partner directly. It now also sorts any child whose own descendants
      hold one, so the whole line down to the partner hugs the edge (Rose, Lauren's
      granddaughter through her middle child Florence, ended 240px from her wife because
      Florence's brother Bill held the edge;
      `GrandchildMarriesIntoTheNextFamily_HerParentsLineMovesToTheInnerEdge`). A subtree
      holding partners for both edges sorts to neither. (2) A single parent's attachment
      always hung on the right; it now hangs left when one of their children needs the
      right edge (Lauren's childless husband Doug sat between her son Max and Max's
      husband from her brother's family, 320px apart;
      `SingleParentsSonMarriesIntoHerBrothersFamily_HerHusbandHangsOnTheFarSide`). Both
      tests fail on the old engine in both GUID orders. Over 5,000 generated families
      (base seed 777): split couples 3,074 → 3,037, excess distance 1,049k → 1,037k px,
      overlaps unchanged at 250 (three families newly overlap, two stop; all three new
      ones are ~61px near-misses involving an orphan sibling or a spouse-anchored partner,
      R4's shapes). Still open: partners who both head families of their own. The
      `CrossRootCouple` flag stays on `Invariant4` for that.
      Also fixed on the same branch, found by the fuzz comparison: the sibling- and
      spouse-anchor passes never advanced the append position, so a person they placed
      past the end of the tree could have the next appended person drawn exactly on top
      of them (seed 154 at `PCG(154, 777)`, two people at distance 0). Latent on
      `master`; this branch's layout changes exposed it. Test:
      `OrphanSiblingPastTheEndOfTheTree_IsNotDrawnUnderAnAppendedPerson`, verified failing
      without the fix.
- [ ] **[LAYOUT FUZZ 2026-10-10] R7 — a spouse-anchored partner lands past an occupied
      slot.** The safety net anchors a partner with no group of their own (the 2026-07-07
      Harvey Fleishman shape, or anyone in 2+ couples) via `FindOpenXAdjacentTo`, which
      always tries rightward first and steps past whatever holds the adjacent slot. The
      Florence/Harvey fix only works when that slot is empty. Repros: Bud married to both
      Bud Lee and Harvey (childless) → Harvey lands past Bud Lee, 360px away, though the
      left slot is free. Ann (sibling Bill beside her) married Rose, and Ann has a child
      alone → Rose 240px away. Fix direction: try both sides and take the nearest free slot.
      Fails Invariant 4. *2026-10-12 (R11 fix):* a person's second partner (no parents,
      no other group) no longer goes through the safety net; they're placed on the shared
      person's free side. The safety net still places a third partner, and the partners
      in the Ann/Rose repro, and still tries rightward first.
      *2026-10-15 (branch `fix/r6-r7-cross-root-pull`):* both repros above already pass on
      `master` (R11 and R2 fixed them); they're now guard tests
      (`SecondChildlessMarriage_NewSpouseTakesTheFreeSideOfTheirPartner`,
      `SingleParentWithASiblingMarries_SpouseSitsBesideThem`). Fixed in
      `FindOpenXAdjacentTo`, used by both the sibling and the spouse anchor: (1) it
      searches both directions and takes the nearer free slot, the right one on a tie
      (`OrphanSiblingOfAMarriedMan_LandsOnHisFreeSide`: Morton was stepped 360px past
      Ray's wife with Ray's other side free; fails with right-first restored); (2) it
      judges a slot occupied at the placed person's own row against every node whose
      circle would come near theirs, not only nodes on exactly the anchor's Y (the R4
      half; Casey, Pat's third wife, was drawn on top of Blair). `ThirdMarriage_...` is
      un-skipped; it fails on the old engine. Its `AssertSound` no longer checks "nobody
      between partners" for a person in more than `maxCouplesPerPerson` couples, the same
      exemption the distance check already had: with both of Pat's sides taken, the third
      partner must have someone between. Fuzz: `SpouseAnchoredPartner` is off
      `Invariant1`'s exclusions (3,000 iterations pass; fails on the old engine). **Still
      open:** a partner bridging two families that each have a group of their own
      (Harvey married to Florence and Dora, `PersonMarriedIntoTwoFamilies_SitsBesideAWife`,
      skipped), which needs the families reordered like the cross-root step, and the
      flag stays on `Invariant4` for that and for 3+-couple people (the fuzz invariant has
      no per-person couple limit; its shrunk counterexample is Willa in three couples).
      *2026-10-15, later (branch `fix/r7-bridge-two-families`):* the Harvey case is fixed.
      Harvey wasn't going through the safety net: he was Dora's R11 attachment, and
      Florence's family sat on the far side of Max+Dora's. A parentless partner whose
      primary couple is someone's attachment now counts, in the cross-root check, as part
      of that partner's family, so his other marriage is a cross-root couple: the
      families are made adjacent and Florence turns to face them; Dora's couple turns so
      Harvey hangs on that side (Bud, Florence, Harvey, Dora, Max; 120px and 200px). The
      test is un-skipped and fails on the old engine in both GUID orders. Still open: the
      flag stays on `Invariant4` for 3+-couple people and for two partners who each head
      a family (Lauren, wife of Bill, formerly of Marc, 280px from Marc).
- [x] **[LAYOUT FUZZ 2026-10-10] R8 — an orphan sibling with a partner is anchored to the
      sibling, not the partner.** A person with no parents but an explicit Sibling link
      **and** a partner is placed by the root-individual sibling loop, which runs before
      the spouse safety net, so they end up 240px+ from their partner. Matches the
      "orphan sibling gains a spouse" classification transition. Fails Invariant 4.
      **No longer reproduced, 2026-10-17** (`fix/r8-orphan-sibling-partner`), fixed along
      the way by R13's sibling-follower sort and the R2/R7 attachments, with no engine
      change in this branch. Evidence: over 5,000 generated families (pinned seed), the
      engine before R13 (`ecb60be`) split 10 of 315 orphan-sibling couples where both
      partners are in one couple and no R2 shape is present; the current engine splits 0.
      Every remaining orphan-sibling split carries `PartnerWithChildrenElsewhere` (R2) or
      someone in 2+ couples (R7). The `SiblingLinkedPartner` flag is retired from
      `Invariant4`'s twin (passes at 5,000 iterations without it), and `Invariant4`'s skip
      reason no longer names R8. Pinned by
      `FamilyTreeLayoutTransitionTests.OrphanSiblingMarriesASingleParent_SitsBesideHisWife`
      (fuzz seed 834, simplified), which fails on `ecb60be` (Bill 440-640px from Rose)
      and passes now.
- [ ] **[LAYOUT FUZZ 2026-10-10] R9 — no vertical clearance check in `PlaceGroup`.** X
      comes from tree structure, Y from birth year, and nothing checks the combination. A
      married-in partner at their spouse's slot ±100px can sit right under the spouse's
      parent. Repro: Willa (1926) married Ann Kuh (1916). Willa's mother Ann Small (1906)
      renders 65px above Ann Kuh at the same X. Rare (about 1 in 3,000 generated families). Fails
      Invariant 1.
- [x] **[LAYOUT FUZZ 2026-10-10] R10 — cross-root couples' children can stack on the same
      X.** The post-placement pass drops each cross-root couple's children at the couple's
      midpoint with no collision check. With two cross-root couples side by side, Ellen Kuh
      (1970) and Ellen Rosenberg (1969) rendered at the same X, 7px apart. Fails
      Invariant 1.
      **Fixed 2026-10-15** on `fix/r7-bridge-two-families`: the pass tries the midpoint,
      then one slot further out at a time, alternating sides (up to 6 slots), undoing any
      try whose children land on an already-placed node; if none is clear the midpoint is
      kept, as before. New test `CrossRootCouplesChildren_DoNotLandOnTheirCousins` (Al and
      Bet's children landed on Bet's brother's children, 40px apart) fails without it.
      `CrossRootCouple` is off `Invariant1`'s exclusions. Over 5,000 generated families
      (base seed 777), compared with the engine before this branch: overlaps 262 → 189,
      split couples 1,742 → 1,735, no family's couples newly split. Three families
      newly overlap (seeds 1800, 2973, 4789): children with three recorded parents and
      people married into their parents' couples, where which marriages count as
      cross-root changed; not chased.
- [ ] **[LAYOUT FUZZ 2026-10-10] Possible extra invariants (not in the plan's 7):**
      "children sit within their parents' subtree span" (a child of a non-primary couple
      group goes through the safety net and can land far from both parents with no
      invariant noticing), and "nobody sits between two spouses" (reverting the
      2026-09-18 couple-gap fix goes unnoticed). Candidates for Leg 2. *2026-10-11:* both
      now asserted, on the small hand-built families in `FamilyTreeLayoutTransitionTests`
      only ("nobody between spouses" in `AssertSound`, "child under parents" in
      `AssertChildUnderParents`). Still not in the fuzz harness: a wide family legitimately
      spreads children past their parents, so the second one needs a real subtree-span
      bound first.

**Harness limitations, so a future reader isn't misled:** shrinking works well on
the full-domain generator (40-person failures came down to 3-5 people) but barely at all on
the `_ExcludingKnownOpen` domains (they're built with `Select`, so CsCheck can't shrink
through the filter). Those failures print the original case instead.

## Layout transition hunt: findings (2026-10-11)

Leg 2 of `docs/Testing/fuzz-and-adversarial-review-plan.md`. Tests:
`tests/FamilyTree.Web.Tests/ServiceTests/FamilyTreeLayoutTransitionTests.cs`. Each test
lays out one family before and after a single user edit, built from `Person` +
`Relationship` rows through `PersonMapper` and `CoupleHelper`. Every test runs with
ascending and descending GUIDs, because GUID order decides which partner of a couple sits
on the left.

**Covered and passing (now guarding the transition):** a marriage with children ends
(nobody moves); a single parent gains a co-parent; deleting a middle generation; merging
two trees with a Parent link; a Sibling link between two married parents; a dateless
family gains its first birth date (expected R3 here, but this shape doesn't trigger it);
focus moved to another tree or to a deleted id (nobody moves).

**Duplicates of open entries (tests skipped with a pointer):** a childless second
marriage ending leaves the ex as a separate tree (R1). A third marriage: the before state
is already wrong, since the second partner lands on the occupied right side (R7) and the
third lands on top of the second (R4).

- [x] **[LAYOUT TRANSITIONS 2026-10-11] R11 — a second couple gaining its first child
      can take over the primary group and move the first family.** `primaryGroup`
      prefers a group with children, then a couple, then list order (`CoupleSortKey`,
      the partners' position in the LastName/FirstName list). While Louis's second
      marriage (Libby) is childless, his first (Lillian, child Ray) wins. Once Libby has
      a child (Sid), both groups have children and "Libby" sorts before "Lillian", so
      Louis+Libby takes the slot. Lillian then goes through the spouse safety net, and
      Ray, whose group is no longer placed, is appended at the right edge. Ray's family
      jumps 320px when a half-brother is added. This is the real Louis/Lillian/Libby family
      from commit 073ae02, and its before state already overlaps (Libby lands on
      Lillian, R4 and R7), so production probably shows that now. Same root cause as R2
      (a couple that isn't primary for both partners is never placed as a group), but
      fixing R2 alone won't stop the flip: the primary choice also needs a tie-break
      that doesn't change when a group gains children (for example, the earliest marriage
      or the oldest child). Test:
      `ChildlessSecondMarriageGainsAChild_FirstMarriagesChildStaysUnderItsParents`.
      **Fixed 2026-10-12** on `fix/r11-second-couple-first-child` (not deployed yet).
      Two changes in `FamilyTreeLayoutEngine`: (1) among a person's couples that have
      children, the one with the oldest child is primary, so a later half-sibling can't
      flip it; (2) a second couple whose other partner has no parents on the tree and no
      better group (Libby, or Florence's Harvey) is placed as part of the primary group:
      the partner sits `SpouseSpacingX` out on the shared person's free side, and its
      children sit under that pair (pushed outward only if they'd hit the first family's
      children). The slot is reserved in `MeasureGroup` even while the second marriage is
      childless, so its first child moves nobody. That also fixes the before-state
      overlap (Libby on Lillian), since she no longer goes through the safety net. Test
      un-skipped and passing for both GUID orders, plus a new
      `SecondMarriageWithChildrenGainsAnother_FirstFamilyMovesOnlyAsABlock`; both
      verified failing against the pre-fix engine. Fuzz check over 2,329 generated
      families where someone is in 2+ couples (5,000 seeds): Invariant 1 failures
      850 → 666, Invariant 4 failures 2,100 → 1,826. 137 cases fail that passed before,
      all in still-open shapes: 130 are R2 (a partner with parents or children by
      someone else), 5 also carry R1/R6/R8, and 2 are a third marriage whose partner
      still goes through the safety net (R4/R7, `ThirdMarriage_...`). No KnownOpen flag
      changed: R2 and R7 are only partly fixed (see their notes).
- [x] **[LAYOUT TRANSITIONS 2026-10-11] R12 — a root parent can't turn toward a co-parent
      in another tree.** Pat (married to Alex, child Kim) has a child, Kit, with Blair,
      who is unmarried to Pat and is the daughter of a separate root couple. The
      cross-root step correctly puts Kit at the Pat/Blair midpoint, but Pat and Blair sit
      460-660px apart. The inner-edge sort only reorders a group's children, and Pat is a
      root group's parent, so which side of Pat+Alex he sits on is decided by
      `CoupleHelper`'s GUID order. With ascending ids, Alex sits between Pat and Blair.
      Related to R2 and R6. Test:
      `HalfSiblingWithAnUnmarriedCoParent_BothChildrenStayUnderTheirOwnParents`.
      **Fixed 2026-10-12** on `fix/r6-r12-r2-split-couples` (not deployed yet). A couple
      with a member in a cross-root couple is turned so that member faces the other
      family (the left family's member on its right, the right family's on its left), at
      any depth, the same way the existing step already sorts that member's slot to the
      inner edge of their parents' children. Then the R6 pull brings Blair beside Pat.
      Skipped when the person has an R11 second marriage attached (it hangs on their
      free side) or both partners want the same side. Test un-skipped; fails on the old
      engine, passes for both GUID orders.
- [x] **[LAYOUT TRANSITIONS 2026-10-11] R13 — DESIGN QUESTION: an orphan sibling who
      marries jumps to their own alphabetical root slot.** Unmarried, Bill (Sibling-linked
      to Ray, no parents) is a root individual anchored beside Ray. Married to Gish, the
      couple becomes a root group and takes its `CoupleSortKey` slot: "Bill" sorts before
      "Ray", so Bill+Gish move to the far left and Ray's whole family shifts 320px right.
      This follows from two deliberate choices in CLAUDE.md (root groups ordered by their
      own identity, 2026-07-06; never reordered by sibling links), so it's a design call,
      not a plain bug. Options: accept it, or let a root group whose only link into the
      component is a Sibling link take the slot after its sibling's root group (a sort
      key, not a reorder of placed nodes). The test also records a before-state overlap
      with ascending ids (Bill lands on Rose, R4). Test:
      `OrphanSiblingMarries_SpouseLandsBesideHimAndRaysFamilyDoesNotMove`.
      **Decided and fixed 2026-10-12** on `fix/r13-sibling-linked-couple-order` (not
      deployed yet). Decision (Doug, 2026-10-12): keep the couple beside the sibling's
      family rather than accept the jump. A root group whose parents have a Sibling link
      into another root group's family now sorts right after that group (the first such
      group in the current order, if siblings sit in several). It's a sort key applied
      before placement, after the lineage-side sort and before the cross-root step.
      Unmarried Bill already sat just right of Ray, so marrying keeps him on that side
      and moves nobody before him. Known limit: if the sibling sits deep inside a bigger
      family, the couple lands at the right edge of that whole family, not directly
      beside the sibling. Two groups that point at each other keep the first one's own
      slot. The test is un-skipped, and a new one
      (`OrphanSiblingMarries_NextToAFamilyWithACrossRootMarriage`) covers the cross-root
      step running after the new sort. Both fail on the pre-fix engine and pass for both
      GUID orders. The new test leaves out `AssertSound` until R6 is fixed (see R6). An
      ad-hoc fuzz comparison over 3,266 generated families with an orphan-sibling link
      (5,000 seeds) is neutral on the general invariants: Invariant 1 failures 829 → 829,
      Invariant 4 failures 1,751 → 1,753, Invariant 6 failures 6 → 6, with 49 cases fixed
      and 51 newly failing, all in still-open shapes (R4 orphan-sibling Y collisions,
      R2/R6/R8). Those invariants don't measure "a marriage moves nobody", which is what
      this fixes.
      *2026-10-12, follow-up on `fix/r6-r12-r2-split-couples`:* when two root families'
      parents are each other's siblings (Ray's family and Bill's), the shipped rule made
      whichever came first in the list follow the other, and list order changed when Bill
      married (a single parent sorts after couples, a couple by name), so who followed
      whom flipped. Now the younger sibling's family follows: a recorded birth date
      outranks an inferred one, then the earlier year, then list order. Caught by
      `MarryingAnOrphanSiblingRoot_DoesNotJumpTheirGroupPastUnrelatedRootsByAlphabeticalAccident`
      once the R6 slack moved.
- [ ] **Adoption is a dormant product gap, not a layout bug.** `RelationshipType.Adopted`
      exists, `RelationshipService` validates it and `GedcomExportService` exports it, but
      `PersonMapper` ignores it (an `Adopted` row produces no `ParentIds`/`ChildIds`), and
      `ParentGraph`'s loop check only reads `Parent` rows. Nothing writes an `Adopted` row
      today: `PersonService`, the AuthService linking flows and the import only create
      Parent/Spouse/Sibling, and no page injects `IRelationshipService`. So no layout
      test, since there's no reachable state. If adoption is ever added to the UI, the
      mapper, the loop check and the layout all need it in the same change. Until then,
      adoptive parents entered as plain `Parent` render correctly.

---

## Ideas: agents / MCP / RAG exploration (2026-09-18)

Not bugs — forward-looking feature ideas surfaced while diagnosing the layout bugs
below, kept here rather than on that bug-fix branch since they're unrelated scope.
Motivated by wanting real, non-contrived excuses to get hands-on with agents/MCP/RAG
inside an actual project, plus learning to curtail AI-assisted token consumption.

- [ ] **Agent: revive bulk import as a one-person-at-a-time agent.** The bulk-import
      feature (`docs/FutureFeatures/bulk-import-deactivated.md`, `ClaudeImportService`)
      was deactivated specifically because importing many people at once gave no
      per-item feedback loop — a GEDCOM/CSV import can contain dozens of the exact
      layout edge cases this session found one at a time. An agent that imports one
      person at a time, running each addition through `FamilyTreeLayoutEngine` (or a
      lighter simulation of it) as a check before committing and reporting back
      per-item, directly addresses the reason it was shelved rather than being a
      learning exercise bolted onto unrelated code.
- [ ] **RAG: semantic search over `Story.Body` / `Person.BiographyNotes`.** Both are
      free-text fields already in the domain model, full of exactly the kind of
      content keyword search handles badly (e.g. "escaped in Auschwitz," "owned a
      bakery"). Semantic search ("find mentions of Poland," "who might be related
      based on this bio") is a real feature, not a demo.
- [ ] **MCP (and token-reduction lesson): a narrow, purpose-built read tool.** A tool
      that returns just "this person's relationships as structured JSON" instead of
      requiring a full GEDCOM export or grep through the layout engine to reconstruct
      facts by hand — the same technique (small, purpose-built data access instead of
      reading whole files) is also the general token-reduction lesson from this
      session's GEDCOM-archaeology work.

## Production Bug Batch (found 2026-09-17, most fixed 2026-09-18)

8 bugs found live in production while inviting Aunt Linda to write a story and doing
general add/edit testing. 6 fixed and merged same day (PR #39,
`fix/production-bug-batch-sep17` — commits `b775baa` and `d13845e`). The other 2 share
a diagnosis but no confirmed fix yet — see below.

**Fixed (PR #39):**
- [x] **Sibling/relationship-picker dropdowns silently hid results past the 8th match**
      (`PersonForm`, `StoryInviteDialog`, `StoryFormDialog`, admin Stories-linking tab)
      — no indication more existed, easy to hit with a handful of same-surname
      relatives. Raised the cap to 25, ordered by relevance (name-start matches first).
- [x] **Max Small's placement was bad after adding him** — root cause: an orphan
      sibling (no shared parent on the tree) anchoring off another orphan sibling could
      land inside an *unrelated* couple's own connector gap, splitting their connector
      line. `Max` (Rose's & Fannie's orphan sibling) landed squarely between Ray and
      Rose. Fixed in `FamilyTreeLayoutEngine` by having spouse-gaps get reserved the
      same way node positions are. Regression test reproduces this exact family shape.
- [x] **3 toasts appeared ~5 minutes after adding Mo Small** / **double toasts adding 2
      people in quick succession** / **multiple toasts when editing** — all three were
      the same root cause: `ToastContainer` was rendered separately in `MainLayout`,
      `TreeLayout`, and `AuthLayout`. Navigating between pages that use different
      layouts disposed the old container mid-flight; its `Dispose()` cancelled each
      toast's dismiss timer without removing it from the shared `ToastService`, so the
      orphaned toast sat there forever and got "revived" with a fresh countdown by the
      next layout's container — sometimes minutes later. Fixed by rendering one
      `ToastContainer` instance in `Routes.razor`, outside the `Router`, so it survives
      every in-app navigation for the life of the circuit.
- [x] **Edit-person screen: header not actually centered, Delete button misaligned
      from the Cancel/Save row above it** — both genuine CSS bugs (dead flex properties
      with no `display:flex`; Delete button living outside `PersonForm`'s own 680px
      centered container). Fixed.

**Not fixed — same diagnosis, unconfirmed:**
- [ ] **[CRASH] Unhandled circuit exception while sending a story invite with no
      subject selected, and a separate "session expired" reconnect screen with the same
      red error banner.** Re-investigated 2026-09-20: read through
      `StoryInviteDialog.Send()` — the `personId is null` case (exactly "no story
      subject picked") already fails gracefully with an inline error + toast, and
      predates PR #39, so that guard isn't the cause. Live-reproduced the "invite about
      someone not on the tree, leave subject blank, hit Send" flow against a local build
      (fresh throwaway test account, not the real family data) — no crash, clean
      console. So the exact repro steps as described don't reproduce on current code.
      **Leading hypothesis**: the pre-fix `ToastContainer.Dispose()` (see the toast bug
      above) cancelled each toast's *display* timer via its `CancellationTokenSource`,
      but `BeginLeave()`'s own 280ms fade-out delay (`await Task.Delay(280)` before the
      final `StateHasChanged()`) was a *separate*, un-cancelled await — if a toast began
      leaving at the exact moment the user navigated to a different layout, that
      continuation would resume *after* the component was disposed and call
      `StateHasChanged()` on a disposed component, which is a textbook Blazor Server
      "unhandled exception on the circuit, circuit terminated" trigger. That matches the
      console log exactly (JS interop calls immediately afterward failing with "Cannot
      send data if the connection is not in the 'Connected' State"), and a terminated
      (not merely disconnected) circuit is exactly when a reconnect attempt gets
      *rejected* rather than resumed — which is the `.ft-reconnect-body--rejected` UI,
      i.e. the "session expired" screen. If this hypothesis is right, PR #39's move to a
      single circuit-lifetime `ToastContainer` (never disposed mid-session) already
      fixes this too, structurally, as a side effect — but this was **not confirmed
      against a real stack trace**: production has `DetailedErrors` off (the default;
      `Program.cs` never explicitly sets it), so the only signal available was the
      generic client-side message. Worth watching for a repeat after this branch is
      deployed rather than trying to force a live repro again.

## Regression Testing Hardening (2026-09-11)

Motivated by real family (some estranged for years) about to be invited to use the app,
and a recurring pattern this session set out to fix directly: shipping a feature, then
noticing a previously-working one had quietly broken. Branch: `testing/regression-hardening`.
Catalogued all 21 bugs found via manual/live testing across CLAUDE.md and this file — 14
already had regression tests; the 7 gaps split into two tracks. Full technical detail in
CLAUDE.md's "Testing & Quality Strategy" section — this entry is the checklist form.

**Track 1 — bUnit regression tests for already-fixed edge cases (no new infra):**
- [x] `PersonForm`'s tofu-glyph avatar-initials bug (empty name -> `\0` char)
- [x] `PersonForm`'s silent required-field no-op
- [x] `Register.razor`'s false "memory saved" toast on a plain (non-story) invite
- [x] `DeletedTab`'s restore-list-shift misattribution
- [x] `[Trait("Category","Regression")]` tagging convention + CI filter step

**Track 2 — real Playwright E2E harness (`tests/FamilyTree.E2E.Tests`):**
- [x] `E2eAppFixture`: real SQL Server (disposable), real external app process, real
      Playwright browser — not `WebApplicationFactory`/SQLite (see CLAUDE.md for why)
- [x] Wired up the 3 previously-dead Playwright stubs (permanently skipped, one with a
      hardcoded token no data backed) into real, passing tests
- [x] Mobile-viewport regression suite — closes 6 of 7 previously-uncovered mobile-CSS
      bugs from the mobile refinement round (touch targets, drawer height, close
      animation, the `?focus=` caret bug), the exact category bUnit structurally cannot
      see and manual browser-automation testing couldn't reliably reach either
- [x] `GoldenPathTests` — automates the Golden-Path Walkthrough below end to end
- [x] CI: new `e2e-test` job with a disposable SQL Server service container +
      Playwright's own generated install script

**Two small production fixes found via this work** (both real, narrowly scoped, not
test-only hacks — see CLAUDE.md and the branch's commits for detail):
- [x] `Program.cs` loaded user secrets in Development *after* `CreateBuilder`'s own
      environment-variable source, so an env-var override was silently shadowed by a
      developer's real secrets.json for the same key
- [x] `BlobServiceClient`'s dev-storage fallback used `?? "..."` (catches only `null`,
      not an explicitly empty string) — now `IsNullOrWhiteSpace`, matching the pattern
      already used elsewhere in the same file

**Not investigated this pass:**
- [ ] The Willa-scenario (subject-first, story-follow-up) linking flow has no E2E
      coverage yet — only the generic invite/anchor-linking flow does (`GoldenPathTests`)
- [ ] No visual/screenshot-diff testing — this pass is behavioral/computed-style
      assertions only, not pixel-level regression

## Mobile Refinement Round 2 (2026-09-10/11)

Real-phone testing (Android, via the user's own device) of the mobile nav drawer and
related surfaces, following up on the "mobile overhaul" (2026-08-08) and the site-quality
audit (2026-09-07) below. Branch: `fix/mobile-refinement-round2`. Full narrative and code
locations in `CLAUDE.md`'s "Mobile/Tablet Responsive Pattern" section — this entry is the
checklist form of the same work.

**Fixed:**
- [x] **Mobile drawer touch targets** — close button (27×26px) and nav rows (38px tall)
      both under the 44×44 minimum; now exactly compliant.
- [x] **Mobile drawer two-tone banding** — a decorative `::before` gradient sheen faded
      unevenly top-to-bottom across the panel; removed (same bug class as one already
      fixed once before, recurring in a new shape).
- [x] **Mobile drawer excess dead space** — `max-height: 55vh` left a large empty backdrop
      area under a short list; now `calc(100dvh - 76px)`, filling nearly the full screen.
- [x] **Mobile drawer had no closing animation** — instant DOM removal; added a real
      two-phase close (`ft-nav-close` keyframe + delayed unmount), plus `pointer-events:
      none` on the closing state as a safety net against a stuck/leftover overlay
      silently blocking clicks on the rest of the page.
- [x] **[REGRESSION] AppBar toolbar-reveal caret broken on any `?focus=` URL** —
      `CanRevealMobileToolbar`'s route check didn't strip the query string before
      comparing, so a normal shared/persisted-focus link wrongly read as "not home" and
      hid the caret. Found live comparing two browser sessions rendering differently;
      fixed and covered by a regression test verified to fail pre-fix, pass post-fix.
- [x] **People/Stories page header toolbars didn't fit a phone row** — search + filter +
      add-person controls needed ~789px in one non-wrapping row on People; now wraps.
      People's 5-column table also had no mobile treatment — contained to scroll
      horizontally within its own box instead of forcing the whole page to.
- [x] **PersonForm ignored phone width entirely** — every field pair used a fixed
      `MudItem xs="6"` with no `sm` override, so fields stayed half-width even on the
      narrowest phones. This is the shared Add/Edit form — the same flow that caused
      real frustration in an earlier session. All 10 fields now stack full-width below
      `sm` (~600px).

**Not investigated this pass** (surfaced but out of scope for a mobile-focused session):
- [ ] Canvas pinch/pan touch behavior on a real device — CLAUDE.md documents the
      Pointer-Events implementation as deliberate, not re-verified live here.
- [ ] Whether the "Complete your profile" button has any issue independent of the
      stale-session/caret bugs above — worked in every scenario actually reproduced
      this session, but not yet confirmed against a `?focus=` URL specifically.

## Site Quality Checklist Audit (2026-09-07)

Audited against `docs/SITE_QUALITY_CHECKLIST.md` in the sibling `career-development` repo
(the 68-item cross-project checklist built from real practices, not an invented rubric).
Full write-up in the session transcript; summary below. SEO/Analytics categories are
largely N/A — this is an invite-only private app, not a discoverable public site.

**Fixed this pass (low-risk, mechanical):**
- [x] Removed dead `AdminFirstAttemptBAD/` folder (6 files, unreferenced anywhere) — an
      abandoned first draft of the admin panel left in the tree since before this doc's
      earliest entries.
- [x] Removed `AdminOLD.razor` (1687 lines, routed at `/adminOLD` but linked from nowhere) —
      three separate earlier docs (`CODE_AUDIT_2026-07-03.md`, `OVERNIGHT_WORK_SUMMARY.md`,
      ADR 003) had already flagged this as safe-to-delete legacy; it just never happened.
      Confirmed unreferenced via grep before deleting, and updated those three docs to mark
      the item done rather than leaving them stale.
- [x] Added `Permissions-Policy` response header (`geolocation=(), microphone=(), camera=(),
      usb=(), payment=()`) — the app uses none of these; previously unset entirely.

**Deferred — need a scoped PR + manual testing, not safe to auto-fix:**
- [x] **[SECURITY] CSRF gap on `/auth/do-login` and `/auth/do-logout` (fixed 2026-09-15)** —
      `Program.cs`'s two minimal-API endpoints now call `IAntiforgery.ValidateRequestAsync`
      before doing anything else, rejecting a tokenless request with `?loginError=csrf`
      (do-login) or a clean no-op (do-logout) instead of proceeding. Every real caller
      switched from a JS-built, token-less hidden form onto a real `<form>` carrying
      `<AntiforgeryToken />`: `LoginOverlay`'s own sign-in form, `Register.razor`'s
      post-registration auto-login, and `CustomAppBar`'s sign-out (desktop menu + mobile
      drawer). `ftUtils.js`'s `ftSubmitLogin`/`ftSubmitLogout` (which had no way to carry a
      valid token, since it's minted server-side per-response) replaced with one generic
      `ftSubmitFormById` that just submits the already-rendered form. Also removed the
      unprotected `GET /auth/logout` endpoint entirely — the only remaining logout path is
      the protected POST. Verified live (real browser: register → auto-login → sign out →
      sign in) and via raw HTTP (forged requests rejected, valid-token requests pass
      through to real credential/session logic). Two new E2E regression tests
      (`CsrfProtectionTests`) — confirmed to actually fail against the pre-fix code (via a
      temporary revert) before confirming they pass against the fix, per this file's own
      verification discipline.
- [x] **[PERFORMANCE] No image resizing/re-encoding on upload (revisited 2026-09-16)** — this
      entry was stale: `PersonForm` and `PersonMedia` have compressed images client-side to
      1400px/JPEG-0.82 via `ftCompressImage` (a canvas resize) since 2026-06-09, well before
      this line was written; the original audit only checked `FamilyTree.Core` and missed the
      client-side JS interop path. The real residual gap, confirmed by reading
      `CompressOrReadAsync` in both callers: when client-side compression fails (canvas can't
      decode the file — e.g. some HEIC photos in browsers without native HEIC decode), both
      callers silently fall back to uploading the **original, unresized** file. Closed with a
      server-side backstop: `MediumService.ResizeIfOversizedAsync` (using `SixLabors.ImageSharp`
      3.1.11 — pinned below v4, which requires a paid license even for non-commercial use as of
      this pass) decodes any upload wider/taller than 2000px and re-encodes it in its original
      format before it reaches blob storage; anything already within bounds (the normal,
      client-compressed path) passes through untouched, so this only actually does work on the
      fallback-raw-upload case it exists for. Decode failures (corrupt file, or a format that
      slipped past the MIME allow-list) fall back to uploading the original bytes unchanged
      rather than failing the upload. Both real upload paths go through the same
      `MediumService.CreateAsync` chokepoint, so one change covers both. Regression tests:
      `MediumServiceTests` (small image passes through unchanged, oversized image resized to
      ≤2000px preserving aspect ratio, undecodable bytes fall back without throwing).
- [x] **[PERFORMANCE] No response compression (fixed 2026-09-16)** — `Program.cs` now registers
      Brotli + Gzip via `AddResponseCompression`, restricted to a static-asset MIME allow-list
      (CSS/JS/wasm/SVG/fonts) that deliberately excludes `text/html` and JSON: dynamic Razor
      Component responses carry per-request antiforgery tokens next to attacker-reflected query
      values (e.g. `Register.razor`'s `?email=` prefill), and compressing that combination is a
      BREACH-style compression-oracle risk — static assets carry no secrets, so they're safe.
      `/_blazor` is also explicitly excluded from the compression middleware branch
      (defense-in-depth; the MIME allow-list already wouldn't touch its negotiate/JSON traffic).
      Real, measured win, not theoretical: a Lighthouse pass against production before this fix
      (`performance: 62`) showed `MudBlazor.min.css` alone — 608 KiB uncompressed — was the
      single largest render-blocking resource (~3.1s of ~4.85s total render-blocking time,
      against a 1,099 KiB total page weight). A same-branch local Lighthouse run after the fix
      (not a fair head-to-head — localhost vs. production over the real internet — but
      directionally solid): `performance: 90`, total page weight 1,099 KiB → 385 KiB. Verified
      via curl that CSS/JS responses now carry `content-encoding: br` and the home page (`/`)
      does not; full E2E suite (incl. the CSRF regression tests, which exercise `/auth/do-login`
      and `/auth/do-logout`) still green with compression enabled.
- [x] **[POLISH] Theme flash on load (fixed 2026-09-16)** — rather than the cookie/SSR-plumbing
      approach this line originally suggested (bigger change, more lifecycle risk to verify
      solo before a live family demo), added `wwwroot/js/theme-init.js`: a small external
      script placed in `App.razor`'s `<head>` *before* the CSS `<link>` tags. It reads
      `localStorage['ft-theme']` and sets `data-theme` on `<html>` synchronously, before the
      browser loads `app.css`/`MudBlazor.min.css` — so the correct theme's CSS variables are
      already in effect on first paint, instead of only after `ThemeService.InitAsync()`
      resolves via JS interop in `OnAfterRenderAsync` (well after first paint). `ThemeService`
      itself is unchanged; it just re-applies the same value a moment later, a harmless no-op.
      Deliberately external rather than inline, consistent with the CSP hardening below (no new
      inline script to hash-pin). Known residual gap: MudBlazor's own `IsDarkMode`-bound state
      (`_isDark` in `MainLayout`/`TreeLayout`/`AuthLayout`) still only updates in
      `OnAfterRenderAsync`, so any Mud-internal styling driven directly by that C# bool (as
      opposed to the `data-theme` CSS variables, which are what our own custom styling uses)
      could still flash — not moved to `OnInitializedAsync` this pass, since that changes
      component lifecycle timing across three layout files and wasn't confidently verifiable
      live in the time available before tomorrow's family demo.
- [x] **[SECURITY] CSP still uses `script-src 'unsafe-inline'` (fixed 2026-09-16)** — audited
      every inline script/handler in the app first: the only ones were three raw
      `onclick="..."` attributes in `App.razor`'s `#components-reconnect-modal` (Blazor's own
      disconnected-state UI, which can't use `@onclick` since it renders before/outside the
      SignalR circuit `@onclick` depends on). Moved those to `id` attributes with listeners
      wired in `ftUtils.js` instead of hash-pinning them — removes inline script entirely
      rather than allowlisting a specific hash, so `script-src 'self'` now needs no exception at
      all. `style-src 'unsafe-inline'` is unchanged and deliberately out of scope: the app has
      dozens of dynamic, runtime-computed inline `style="..."` attributes (draggable toolbar/
      hero positions, tree node coordinates), which CSP hashing structurally can't cover since
      hashes only match static content. Verified live: no CSP violations in the browser console
      across the full login/register/reconnect-modal flow; full E2E suite green.
- [x] **[QA] Full 4-category Lighthouse audit against the live production URL (run 2026-09-16)**
      — see the response-compression entry above for the actual numbers (performance 62 →
      accessibility 84, best-practices 100, seo 91 at baseline). Re-run against production
      itself still pending an actual deploy of this branch; the 90-score local number above is
      the same code, different network conditions, not a substitute.
- [x] **[A11Y] Zero `:focus-visible` rules in `app.css` (fixed 2026-09-16)** — added one global
      `:focus-visible { outline: 2px solid var(--ft-focus-ring); ... }` rule (reusing the same
      accent already used for the tree canvas's selected-node glow) rather than per-component
      overrides. Needed `!important`: confirmed live via DevTools that `MudBlazor.min.css`
      (loaded after `app.css`) ships its own `outline: none` resets on `button`, `button:focus`,
      `a:focus-visible`, and most `.mud-*` interactive classes, which otherwise win on
      specificity alone. Verified the rule is the only `!important` outline declaration across
      every loaded stylesheet, so it wins regardless of selector specificity or load order —
      confirmed via one genuine real-Tab-key capture (before the `!important` fix, a keyboard-
      focused MudBlazor input correctly matched `:focus-visible` per the browser's own algorithm
      but rendered no outline). Could not get a fully deterministic repeat live screenshot
      through this session's browser-automation tool specifically (Tab-key-driven focus
      movement proved unreliable to simulate here — a tooling limitation, not a CSS one; see the
      Mobile Refinement entries elsewhere in this file for a precedented version of the same
      class of automation gap). **Known residual gap, deliberately not expanded into today**:
      several custom interactive elements across the app (`.ft-drawer-item`, `.custom-avatar`,
      `PersonNode`, etc.) are plain `<div @onclick="...">` with no `tabindex`, so they're not in
      the keyboard tab order at all — a `:focus-visible` outline can't help an element that
      never receives keyboard focus in the first place. That's a larger, structural
      keyboard-navigability pass (add `tabindex="0"` + Enter/Space handling across many
      components), out of scope for what this line asked for.

## Golden-Path Walkthrough (2026-09-07)

Live-tested the exact flow a newly-invited distant family member hits — invite →
register → account creation → tree-linking modal → landing on the tree — ahead of
sending real invites to a new branch of the family. Ran against a throwaway local DB,
DevAuth toggled on only to generate the admin invite, then off to test the real
anonymous registration path.

**Fixed:**
- [x] **False "memory saved" toast on plain account invites** — `Register.razor`'s
      welcome toast ("Welcome! Your memory has been saved...") fired for *any* valid
      invite, not just the "Willa scenario" (an invite following up on a submitted
      story). A brand-new user joining with a plain admin-generated invite — the
      normal case for inviting a new family branch — saw a confident, specific claim
      about "their memory" that was simply false. Gated the toast on
      `_storySubjectName != null` so it only fires when there's an actual pending
      story behind the invite.
- [x] **Broken "tofu" glyph in the Add Person avatar preview** — `PersonForm.razor`'s
      `Initials` computed `_firstName.FirstOrDefault()` / `_lastName.FirstOrDefault()`,
      which returns `'\0'` (not a printable fallback) when a name is still empty —
      visible as a broken-character box in the live avatar preview while typing,
      since MudBlazor's default (non-`Immediate`) text field binding only commits a
      field's value on blur, so the second name field genuinely is empty at first
      render. Reproduced live adding "Kip Kuh" as the tree's first person. Fixed by
      skipping empty segments instead of indexing into an empty string. (The same
      `FirstOrDefault()` pattern exists in 5 other places — `CustomAppBar`,
      `Dashboard`, `PersonDetailDrawer`, `PersonNode`, `SvgExportService` — but all of
      those read already-saved `PersonDto` names, which are required non-empty
      fields, so they can't hit this; left unchanged rather than over-scoping.)

**Confirmed working (no action needed):**
- Full invite → register → account creation → empty-tree landing flow works cleanly,
  including the pre-filled email banner and accurate "Account created" toast.
- The "add yourself via Add First Person, without completing the linking modal"
  edge case — which Admin's Users tab shows as "— Unlinked —" — is not a dead end:
  `Home.razor`'s existing recovery path (`ShowLinkingModalAsync` with
  `isRecovery: true`, gated on `_people.Any()`) correctly re-prompts with a clean
  "Complete your profile" card on the next visit once there's at least one person to
  link against. Confirmed live by logging in as the test account a second time.
- Mobile viewport (finally achieved a real sub-768px `window.innerWidth` this
  session, unlike a prior session's tooling limitation) — the AppBar correctly
  switches to hamburger + centered identity, the linking modal fits cleanly, and
  `document.documentElement.scrollWidth` exceeding `innerWidth` (from the tree
  canvas's absolutely-positioned content) is real but inert: both `html` and `body`
  have `overflow-x: hidden` set, so there's no user-visible horizontal scroll.

**Fixed (second pass, same day)** — prompted by "are there common-but-not-golden
paths worth testing too?":
- [x] **Add Person form silently did nothing on empty required fields** —
      `PersonForm.razor`'s `Submit()` checked `_firstName`/`_lastName` and returned
      on failure with no error shown (`Required`/`RequiredError` were declared on the
      `MudTextField`s but nothing ever triggered their validation UI, since that only
      fires on blur or an explicit `Validate()` call, not because a sibling button
      was clicked). A user submitting with an untouched name field would see the
      button appear to do nothing at all — no error, no toast, no navigation. Fixed
      by wiring `_firstNameError`/`_lastNameError` and binding them to `Error`/
      `ErrorText`, the same explicit pattern `Register.razor` already used
      correctly. Confirmed via a genuine reproduction (not a tooling artifact) by
      reading the code path, then verified live post-fix.

**False leads investigated and ruled out this session** (kept here so a future
session doesn't re-chase the same ghosts):
- A password-confirmation mismatch appeared to silently do nothing on submit
  across three careful attempts (no screenshot involved, checked DOM/console/
  server logs directly) — traced to `resize_window` to a very small viewport
  (375×812) desyncing the screenshot pixel scale from the actual CSS viewport
  (`devicePixelRatio: 2.5` compounding non-proportionally), so click coordinates
  read off a screenshot were landing entirely outside the real ~582×327px
  viewport. Re-verified at a normal window size — the mismatch validation works
  correctly and always did. Lesson: after any `resize_window`, check
  `window.innerWidth` against the screenshot's own pixel dimensions before
  trusting further coordinate-based clicks; prefer `find`-returned element refs
  over raw coordinates when a resize has happened recently.
- A `document.documentElement.scrollWidth` (1154) exceeding `innerWidth` (577) on
  a genuinely-achieved mobile viewport looked like a horizontal-scroll bug, but
  both `html` and `body` have `overflow-x: hidden`, so it's inert — confirmed via
  computed style, not just eyeballing.
- Adding a person while using the `DevAuth` bypass appeared to silently fail (the
  person "created" per server logs but never showing up in the People list).
  Traced to `DevAuthHandler` never issuing a `"FamilyId"` claim, which
  `CurrentUserService.FamilyId` requires — a testing-harness-only gap, since real
  registered users always get a real family via the invite/registration flow.
  Not fixed (out of scope — it's dev-tooling, not app behavior), just documented
  here so it isn't re-investigated as a user-facing bug next time.

**Confirmed correct (no fix needed), from the common-path pass:**
- An invalid/expired/garbage invite token on `/register` in production's
  `InviteOnly` mode does *not* bypass the invite check — the full signup form
  renders (no upfront "this link is invalid" banner, a minor polish gap, not a
  security issue), but submitting is correctly rejected server-side with a clear
  "This invitation is invalid, expired, or for a different email address."
  message. No account is created.
- Password-confirmation mismatch shows "Passwords do not match" correctly.

**Second follow-up pass (2026-09-08)** — completed the anchor-relationship
submission end-to-end (worked around the DevAuth/FamilyId gap by using two real
registered accounts instead): registered "Kip", had Kip add "Rose Kuh" as the
tree's first person, generated a second invite, registered "Grandma Kuh" through
it, picked "YES, I DO know someone" → Rose Kuh → "I'm their parent" → Continue.
The relationship was created correctly and Grandma landed focused on herself
with "Your family tree has 2 people" showing — functionally correct.

- [x] **[LAYOUT BUG, fixed 2026-09-09] Two related people with no birth date
      anywhere in the tree render exactly on top of each other.** Confirmed live:
      Grandma Kuh's node and label rendered directly on top of Rose Kuh's ("GK"
      circle with "Rose"/"Grandma" text overlapping illegibly). Root cause pinned
      down in `FamilyTreeLayoutEngine.ComputeBirthYears` (`Services/
      FamilyTreeLayoutEngine.cs:956-970`): the existing multi-pass relative-year
      inference (parent ≈ avg(child years) − 25, sibling ≈ avg(sibling years),
      etc.) only has something to propagate from once at least one person in the
      tree has a **real, known** `BirthDate` (Pass 0). When the entire tree has
      zero known birth dates — the normal state of a brand-new tree on day one,
      exactly what a first-invited distant family member like a Kuh would hit —
      `years.Any()` is false after passes 0-2, so the `else` branch
      (`FamilyTreeLayoutEngine.cs:965-970`) defaults **every** person to
      `DateTime.Now.Year` with no regard for parent/child/sibling/spouse links
      that could still establish *relative* spacing even without a real anchor
      date. The existing code already explicitly guards against a narrower
      version of this exact failure mode (see the Pass 1 comment about "two
      people with no birth date and no inferable link... render on top of each
      other") — this is the same bug class, just triggered when *no one at all*
      has a seed date rather than only the two unlinked people lacking one.
      **Fixed** by computing connected components *before* birth years (was
      after) and, when a component has no known birth date of its own, seeding
      one representative person in it so the existing relative-offset inference
      has something to propagate from — scoped **per component**, not "the
      whole tree has no dates", so a brand-new dateless branch grafted onto an
      already-dated family no longer collapses onto that unrelated family's
      median year either (a second, related collapse this fix also closes, not
      covered by the original bug report above). `FamilyTreeLayoutEngine.cs` —
      `ComputeBirthYears` (Pass 0.5) + `ComputeLayout` (Phase 2/3 reordered).
      Regression tests:
      `FamilyTreeLayoutEngineTests.EntirelyDatelessFamily_ParentAndChildDoNotRenderOnTopOfEachOther`
      and `.DatelessComponent_DoesNotCollapseOntoAnUnrelatedComponentsMedianYear`.
- No console errors observed during the full flow (checked via
  `read_console_messages`).

- [ ] **[LAYOUT BUG, not yet fixed, found live 2026-09-09] A root-individual sibling with
      an inferred birth year close-but-not-equal to the sibling they anchor next to can
      still render on top of them.** Reproduced live in the same dev DB used for the fix
      above: registered a plain account ("Ellen"), linked as Douglas's sibling via the
      generic "we're siblings" LinkToTreeModal path (no shared parent recorded). Douglas
      has a real `BirthDate` (1978); Ellen has none, so Pass 1 sibling-inference gives her
      Douglas's own year (1978) — NOT his sister Lauren's real year (1982), even though
      Ellen visually landed exactly on top of Lauren, not Douglas. Root cause is X-axis,
      not birth-year: `FindOpenXAdjacentTo`'s and `UnboundedExtend`'s collision checks
      (`FamilyTreeLayoutEngine.cs`, `n.Y == anchor.Y` — currently ~line 569 and ~590) treat
      two nodes as "colliding" only when their Y values are *exactly* equal (same row).
      Douglas and Lauren differ by 4 birth years × `PxPerYear` (6.5) ≈ 26px — far less than
      a node's own diameter (60-80px) — so Ellen, anchored next to Douglas at
      `Douglas.X + NodeSpacingX`, lands on an X slot the exact-Y check sees as free even
      though it visually overlaps Lauren's much-larger circle sitting a mere 26px above/
      below on the canvas. This is the same underlying class of bug as the two entries
      above it (an X/Y collision-avoidance check that's technically correct on its stated
      condition but doesn't account for a case just outside that condition), but a
      genuinely different code path and root cause from the birth-year fix above it —
      deliberately NOT fixed in the same change, per this file's own rule that each
      classification-transition bug gets its own scoped fix + before/after regression
      test, not a second fix riding along on an unrelated PR. Plausible fix direction:
      change the collision predicate from `n.Y == anchor.Y` to a vertical-distance check
      (`Math.Abs(n.Y - anchor.Y) < <node diameter at that depth>`), so near-miss Y values
      are still treated as an occupied row.
      **Update 2026-10-10:** the layout fuzz harness reproduces this as invariant 1. That
      fix direction is incomplete: check collisions at the placed person's own Y, not the
      anchor's. See `[LAYOUT FUZZ 2026-10-10] R4` at the top of this file.

**Not covered this pass** — worth a follow-up before or shortly after the real invite:
- Google OAuth sign-up path.
- A real physical mobile device (this session's viewport was emulated via window
  resize, not a real touch device).
- Duplicate-email registration (registering twice with the same address).

**Already solid, confirmed during audit (no action needed):**
Login rate limiting + lockout, dev-auth hard-blocked outside Development, branch protection
on `master`, real CI (build+test on every push, separate from manual-only deploy), 41-file
test suite across Core/Web including UI/component tests, `docs/Style-Guide.md` +
CSS-custom-property design tokens (no hardcoded-hex retrofit needed), custom 404 page,
mobile touch-target sizing (44×44px), secrets hygiene (`.gitignore` correctly excludes
`appsettings.Production/Staging.json`).

---

## Bugs noticed in testing on 28-June
- story invite lacks a correct register link
- how should stories appear for a typical user? in the detail panel, the plain text is probably not great --> should be a list
- can photos tag multiple people?
- should someone be able to add a photo to a story?


## In Progress / Up Next

- [x] **[CRITICAL — DO BEFORE INVITING MORE FAMILY] R0: a parent cycle crashes the whole web process (found 2026-10-10 by the layout fuzz harness). FIXED 2026-10-11 on `fix/r0-parent-cycle`: write paths reject cycles, the engine survives existing ones, `Invariant7b` un-skipped. Not deployed until this merges and `deploy-web.yml` is run by hand; write-up under `[LAYOUT FUZZ 2026-10-10] R0` at the top of this file.** A person with 3+ recorded parents, one of whom is their own descendant, makes `FamilyTreeLayoutEngine` recurse until the stack overflows, which kills the App Service process for every family. Fix on its own branch: reject cycles in `PersonService` (ancestor check on parent add) **and** make the engine's three recursions cycle-safe, because bad data may already exist. Un-skip `FamilyTreeLayoutFuzzTests.Invariant7b_ParentCycleDoesNotCrash` in the same PR. Full details: `[LAYOUT FUZZ 2026-10-10] R0` at the top of this file.
- [x] **Deploy** — pushed to production; user testing in progress at arborkin-erbufqfkhzcka4cb.centralus-01.azurewebsites.net
- [x] **[SECURITY — Critical] Family-scope check in `GetByIdAsync`** — `PersonService`, `RelationshipService`, and `MediumService` all lack a `FamilyId` guard on single-entity lookups; any authenticated user who knows a GUID can read across family boundaries
- [x] **[SECURITY — Critical] `DevAuth` production guard** — add a startup assertion that `DevAuth:Enabled` is false outside of Development environment
- [x] **[SECURITY — High] Lock `AllowedHosts`** — set to `arborkin-erbufqfkhzcka4cb.centralus-01.azurewebsites.net` in `appsettings.json`; dev overrides to `*` in `appsettings.Development.json`.
- [x] **[SECURITY — DO WHEN DOMAIN MOVES] Update `AllowedHosts` for `arborkin.com`** — ✅ completed 2026-07-29: updated `"AllowedHosts"` in `appsettings.json` to `arborkin.com;arborkin-erbufqfkhzcka4cb.centralus-01.azurewebsites.net` (keeping both for backwards compatibility)
- [x] **[DEPLOYMENT] Plan & execute arborkin.com domain migration (user ready 2026-07-26)** — ✅ completed 2026-07-29: app live at `https://arborkin.com`. Scope completed: DNS setup via GoDaddy CNAME record, SSL cert auto-provisioned (Azure App Service Managed Certificates), `AllowedHosts` updated, tier upgrade to B1 for custom domain support. Blog post: `docs/blogs/06-custom-domain-deployment.md`.
- [x] **[SECURITY — High] Add security response headers** — X-Frame-Options, X-Content-Type-Options, Referrer-Policy, Content-Security-Policy added via middleware in `Program.cs`
- [x] **[SECURITY — High] Strengthen password policy** — `RequireDigit = true`, `RequireUppercase = true` enabled in `Program.cs`; `RequireNonAlphanumeric` left false to avoid UX friction; minimum length remains 10
- [x] **[SECURITY — Medium] Move reset/invite tokens out of URL** — reset-password and invite links now carry only an opaque DB-row `Guid` (`?id=`/`?invite=`) instead of the real Identity/invite token; the secret token never leaves the server, and `ResetPassword.razor`/`Register.razor` strip even the opaque id from browser history via `history.replaceState` once validated
- [x] **[SECURITY — Medium] Upgrade `Azure.Storage.Blobs`** — upgraded from `12.29.0-beta.1` to `12.29.0` stable
- [x] **[SECURITY — Medium] Surface `AuditLogService` failures** — already logs at `LogError` level in catch block
- [ ] **[SECURITY — Medium] MFA/2FA** — `security.md` documents this as required for Admin/SuperUser but it is not yet implemented
- [x] ~~**[SECURITY — DO BEFORE 2ND FAMILY] Family scoping gap** — fixed `AuthService.RegisterAsync` and Google OAuth callback to insert `UserFamily` row on registration~~ — **this entry was incorrect/stale.** As of 2026-07-04, `grep`ing the entire `src/` tree for `UserFamily` inserts found *zero* — neither `RegisterAsync` nor the Google callback ever created one. Actually fixed 2026-07-04 (see below); if this was truly backfilled in prod before, the registration code regressed since, or the backfill never shipped with a code fix.
- [x] **[SECURITY — Critical] Family scoping bypass via null FamilyId, and missing `UserFamily` creation (2026-07-04)** — two compounding bugs, found while testing the tree-linking flow: (1) `PersonService`/`MediumService`/`StoryService`/`GedcomExportService` gated the "super-user sees everything" bypass on `!currentUser.FamilyId.HasValue` alone — indistinguishable from a *regular* user whose `UserFamily` assignment is simply missing, who would then see every family's data instead of none. Fixed by adding `ICurrentUserService.IsSuperUser` (backed by the existing `SuperUser` role claim) and gating the bypass on that explicitly everywhere. (2) Neither `AuthService.RegisterAsync` nor the Google OAuth new-account path ever actually created a `UserFamily` row (see struck-through entry above) — every registered user had a null `FamilyId` claim, which is exactly the condition bug (1) mishandled. Fixed by inserting a `UserFamily` row at registration (using the invite's `FamilyId` if present, else the single default family), and added `IAuthService.EnsureUserFamilyAsync` for the Google path. Also added `PersonService.CreateAsync` fallback (`ResolveFamilyIdForCreateAsync`) so a super-user creating a person directly via "Add Person" doesn't leave it with `FamilyId == null` either — this is what caused Bill/Morton/Willa to end up ownerless during this session's testing. Backfilled local dev DB (56 people + 2 users). **Production almost certainly has the same gap — every invited real user (parents, sister, brother-in-law) may have `FamilyId == null` and needs the same `UserFamily` backfill once this deploys.** Regression tests: `PersonServiceTests.GetAllAsync_NoFamilyIdAndNotSuperUser_ReturnsNoPeople`, `GetAllAsync_SuperUser_ReturnsAllPeopleAcrossFamilies`, `CreateAsync_SuperUserWithNoFamilyId_AssignsNonNullFamilyId_AndReusesSameFamily`.
- [x] **[SECURITY — Medium] `RelationshipService` has no family scoping at all (2026-07-04)** — found while fixing the FamilyId bypass above; unlike Person/Medium/Story, `RelationshipService` never checked `FamilyId` on any method. Fixed by adding a `ValidateBothPeopleInScopeAsync` helper (super-users bypass; everyone else must have both people resolve to the caller's `FamilyId`), applied to `CreateAsync`, `UpdateAsync` (checked against both the existing relationship's people and the requested-new people — so a relationship you legitimately own can't be retargeted onto someone else's family either), and `DeleteAsync`. `GetAllAsync`/`GetForPersonAsync` scoped to match. Failures return a generic "not found" message rather than revealing cross-family existence. Regression tests: `RelationshipServiceFamilyScopingTests.CreateAsync_BothPeopleInCallersFamily_Succeeds`, `CreateAsync_OnePersonFromDifferentFamily_Fails`, `GetAllAsync_OnlyReturnsRelationshipsWithinCallersFamily`, `DeleteAsync_RelationshipInDifferentFamily_ReturnsGenericNotFound`.
- [x] **[SECURITY — Low] NuGet lock file** — `Directory.Build.props` added with `RestorePackagesWithLockFile = true`; `packages.lock.json` generated for all 5 projects
- [x] **GEDCOM export** — endpoint already wired in Dashboard; `GedcomExportService` writing standard `.ged` format from the current family's people + relationships (verified working 2026-07-26)
- [x] **Bulk import deactivated (2026-07-04)** — `/import` now shows a "temporarily unavailable" placeholder; removed every UI entry point (AppBar icon + mobile drawer, Dashboard quick action, Admin "Imports" tab). Code (`ImportFormPanel`, `ClaudeImportService`, `ImportsTab`, `ImportBatch`) left in place, unreferenced. A single test import this session rendered a "crazy"-looking tree — bulk-imported data can surface many of the same layout edge cases as this session's hand-entered testing, all at once, with no per-person feedback loop. See `docs/FutureFeatures/bulk-import-deactivated.md` for the reasoning and the suggested path back (likely dropping the birth-year timeline Y-axis for pure generational depth).
- [x] **Mobile/tablet responsive layout (2026-06-17)** — `@media (max-width: 768px)` breakpoint across AppBar (hamburger nav + centered user identity), person drawer (full-width — with a MudBlazor `--mud-drawer-width` variable gotcha fixed along the way), toolbar (defaults collapsed via a JS viewport watcher, expanded state docks as a full-width footer)
- [x] **Stories feature (2026-06-17)** — see `docs/FutureFeatures/stories-table.md` and `story-invite-flow.md` for what shipped (superseded `story-invite-email.md`)
- [x] **Azure Monitor alert for App Service health/5xx** — ✅ completed 2026-07-29: Three alerts configured via Action Group (availability < 95% over 5 min, any HTTP 5xx over 1 min, response time > 5 sec over 5 min). All alerts email `Ops:AlertEmail`. Complements the `Program.cs` try/catch+email for migration failures. See `docs/MONITORING.md`.
- [x] **Cache-busting for dynamically-imported JS** (`ftDrag.js`, `canvas-interaction.js`) — added `?v=1` query parameters to module imports (2026-07-26, PR #14); increment version when modules change to bypass browser cache during dev
- [ ] **Multiple-person tagging on media** — currently each photo is tied to a single `PersonId`. Add a junction table `MediaTag` (MediumId, PersonId) to allow tagging multiple family members in one photo. Change `Medium.PersonId` to optional (primary owner only). Update UI in `PersonMediaPage` and photo upload to support multi-select tagging. Phase 2 feature for collaborative photo curation.
- [ ] **Semantic duplicate detection in `LinkToTreeModal`** — when creating "Bill"/a new subject/connection person, warn if a person with a matching (or close) name already exists in the family instead of silently creating a second row. Deliberately not done in the initial subject-first linking flow (2026-07-04) — name-matching is fuzzy (two real people can share a name) and was judged not worth the false-positive risk for MVP. Ties into the existing Phase 4 "Duplicate detection | Merge similar people" line below; scope this specifically to the linking-modal creation paths (`AuthService.CreateUnlinkedPersonAsync`, `LinkUserToTreeAsync`'s new-person branch) rather than a general merge tool.
- [ ] **[SECURITY — High] Branch protection on `master`** — confirmed via `gh api repos/shalant/FamilyTree/branches/master/protection` that master is unprotected; most history is direct pushes, not PR merges. `Deploy Web` is already manual (`workflow_dispatch` only) and decoupled from push, but with no PR requirement a buggy direct-to-master commit (this is how the broken dark mode reached prod) can still ride along on the next manual deploy. Add a branch protection rule requiring a PR + passing `CI` check before merge to `master`.
- [x] **Mobile-responsive auth screens (fixed 2026-07-08)** — `LoginOverlay`, `Register`, `ForgotPassword`, `ResetPassword`, `StoryRespond` (the `.intro-overlay`/`.ft-auth-page` + `.intro-glass` auth card) weren't covered by the 2026-06-17 mobile responsive pass, which only touched the authenticated app shell. Turned out to be two layers: (1) a real bug, not just a missing breakpoint — both containers vertically centered the card via `align-items: center`, which clips content with **no way to scroll to the cut-off part** whenever the card is taller than the viewport (a well-known flexbox gotcha); `.ft-auth-page` had it worse, using `overflow: hidden` (zero scroll fallback at all) instead of `.intro-overlay`'s `overflow-y: auto`. Fixed on both by centering via `margin: auto 0` on `.intro-glass` instead of the parent's `align-items` — degrades gracefully to normal top-anchored, fully-scrollable flow the instant it doesn't fit, rather than clipping. (2) Even scrollable, size-dependent centering flip-flops between "centered" and "flush against the top" on phones, where the card is a much larger fraction of viewport height — reads as broken rather than responsive. Added a `@media (max-width: 768px)` block that drops centering entirely for one consistent top-anchored layout, plus shrinks the logo (80%/320px max → 55%/160px max) and tightens card padding so the card is short enough to rarely need scrolling on phone/small-tablet heights in the first place. Pure CSS (`app.css`), no C# changes, no rebuild required. Manually verified: normal desktop (unchanged), a short desktop window (the original cutoff case — now scrolls cleanly), and mobile device emulation (top-anchored, smaller logo, no longer floating off-center). Not covered by any automated test (no visual-regression tooling in this repo) — a future pass through `docs/Testing/InviteLinkingModelBranchTestingPlan.md`-style manual checks on a real phone before shipping is worth doing.
- [ ] **Suggest/auto-copy parent relationships when self-service linking as a sibling** — found 2026-07-06: a new person created via LinkToTreeModal's "we're siblings" path gets only a Sibling relationship row, no Parent link at all, even when the connected sibling already has parents on the tree. The layout engine now positions this case sensibly either way (see the `FamilyTreeLayoutEngine` root-individual sibling-anchor fix, same date), but the *data* is still incomplete — a self-service sibling isn't a real nuclear-family member without a shared-parent link. Needs to be a suggestion/confirmation step, not a silent copy — a genuine half-sibling only shares one parent, and sometimes the "sibling" truly has no recorded shared ancestry. Doug wants to use this as a hands-on exercise for understanding the relationship/DB model himself — not necessarily something to hand off for implementation.
- [ ] **[COSMETIC — known limitation] Sibling connector can cross an unrelated marriage line** — found 2026-07-06 via synthetic test data (`test`/`test2`/`test rosenberg`): `SiblingLink` renders as a single dead-straight SVG line between its two endpoints (`FamilyTreeCanvas.razor`), so if a third person (e.g. a sibling's new spouse) ends up positioned physically between two mutually-linked siblings, the dashed sibling line passes straight through that person's node and their own marriage connector. Not caused by missing gender data — gender plays no role anywhere in positioning or connector routing (ordering is always canonical lower-GUID, per `CLAUDE.md`). Root cause is the same deliberate "straight lines, never reorder" tradeoff already chosen this session for stability; this is a new concrete instance of it, not new bad architecture. Possible low-risk mitigation: give the sibling-line path a small vertical bow/offset when it would otherwise cross directly through another node's row — a rendering-only change, isolated from the stability-sensitive positioning logic. Deliberately deprioritized — good-enough-for-MVP, not worth polishing on a rare shape surfaced by synthetic test entities rather than real family data.
- [x] **Root-group left-to-right order wasn't actually stable — it was an artifact of alphabetical dictionary insertion order (fixed 2026-07-06)** — marrying "Bill" himself (an orphan-sibling root individual) to a new spouse "Gish" sent Bill's *entire* nuclear group (Gish, Bill, Willa, Tom) to the far left of the tree, past Bud+Florence, instead of Morton (Bill's actual neighbor) simply being pushed right as expected. Root cause: `CoupleHelper.Derive` built its couple list by iterating `PersonService.GetAllAsync()`'s people (sorted alphabetically by last name), and inserted each couple into a `Dictionary` at the moment it was first discovered via a *child's* shared-parent check or a spouse check — so a couple's position in that ordering depended on whichever of their relatives had the alphabetically-earliest last name, not on any genealogical or previously-rendered position. Here, Willa's last name ("Kuh") sorts before both "Rosenberg" and "Small," so the instant she gained a second parent (Gish), Bill+Gish's couple jumped to position 0. This is different from the `FamilyTreeLayoutEngineTests.GrowingAnOrphanSiblingsFamily_PushesTheNextSiblingRightWithoutOverlap` case, which marries Willa (Bill's *child*) to Tom — Bill himself never transitions from "individual" to "couple" there, so this ordering artifact never got triggered; only marrying the root individual directly does. Reconsidered priority 2026-07-06 — marrying an existing tree member is core, everyday MVP functionality, not a rare edge case, especially for a large tree. Fixed in `FamilyTreeLayoutEngine.BuildNuclearGroups` by sorting couples by their own identity (min position of the two partners in the people list) instead of dictionary-insertion order — leaves the couples-before-single-parent-groups structural precedence untouched, only fixes ordering *within* the couples. Regression test: `MarryingAnOrphanSiblingRoot_DoesNotJumpTheirGroupPastUnrelatedRootsByAlphabeticalAccident`. **Follow-up same night**: that new test was itself flaky (~40% failure rate across repeated runs, same inputs) — traced to a second instance of the exact same bug class in the cross-root-couple reorder step, which picked which of the two bridged root groups anchors the reorder by comparing the married couple's own canonical GUIDs (Marc vs. Ellen) — arbitrary, and could occasionally shove Bill+Gish's unrelated group to the very front depending purely on random GUID comparison. Fixed by anchoring on each root group's current position in the already-stably-sorted list instead of the couple's GUIDs. Verified with 23 consecutive clean runs (8 full Web suites + 15 targeted layout-engine runs) after the fix, vs. failures within the first few runs before it. Both fixes documented in `CLAUDE.md`'s "Root-Group Placement Order" entry. Full suite (66 Core + 16 Web) green.
- [x] **Admin "Deleted" tab: one Restore click could restore extra, unintended people (fixed 2026-07-07)** — clicking Restore on Gladys Rosenberg was followed by two more restores the user didn't consciously trigger (confirmed via audit log: Dora Herskovitz ~12s later, then Harvey Fleishman ~4s after that — a remembered "Ellen Rosenberg" toast didn't match anything in the audit log, and Ellen's `DeletedAt` was confirmed still null throughout). Root cause: `DeletedTab.razor` removed the restored row from the local list immediately (`_deleted.Remove(row)`), shifting every row below it up by one position — a later click, even seconds apart while scanning a long list (443 rows in this case), could land on whoever had since shifted into that same screen position. No button-disable or confirmation step made this worse. Fixed: a restored row now stays visible in place, marked "Restored" with its own button disabled, instead of disappearing — row positions stay stable for the rest of the viewing session; the list only shrinks on the next full reload. Also added a `IsRestoring`/`IsRestored` guard against double-firing the same row. Full suite (66 Core + 16 Web) green.
- [x] **Layout engine: a person with two recorded spouses could corrupt their real children's positions (fixed 2026-07-07)** — restoring Harvey Fleishman (found via the Restore bug above — Florence's second husband after Bud died, no children together, no `EndDate` recorded on the relationship) sent the whole Bud+Florence+Marc branch sprawling apart on the live canvas. Two compounding issues: (1) `primaryGroup` didn't prefer whichever of a person's groups actually has children, so the childless Harvey+Florence group could win Florence's "primary" slot purely because "Fleishman" sorts alphabetically before "Rosenberg" — fixed by preferring groups with children first. (2) Even after that, `rootGroups` still let the *other*, non-primary group compete for its own independent root-placement slot and lock in Florence's position via the wrong anchor before her real family was processed — fixed by requiring a group be the primary group of **every** parent it has, not just at least one (Harvey has no competing group of his own, so his group trivially passed an "at least one" check). Harvey himself now anchors next to Florence in the safety-net placement pass instead of landing at the far edge of the canvas. Regression test: `PersonWithTwoSpouses_ChildAnchorsUnderTheMarriageThatActuallyHasChildren` — was itself flaky before fix (2) landed; verified with 19+ consecutive clean runs after. Doug's read on this, worth keeping in mind for future layout work: incomplete/messy data (missing `EndDate` on a former marriage) shouldn't be able to corrupt an *unrelated* correct relationship's rendering — the goal isn't perfect handling of every dirty-data shape, but graceful degradation that doesn't cascade.
- [x] **Layout engine: cross-root couple detection stopped firing once one side was nested under a restored grandparent (fixed 2026-07-07)** — a fourth instance of the same classification-transition bug class, found while diagnosing the Harvey/Dora restore fallout. Restoring Dora Herskovitz made Bud her recorded child (Dora's spouse Louis is still deleted, so she's a single-parent group) — this flipped Bud+Florence's group from being a root itself to being nested one level down. Marc (Bud+Florence's son, married to Ellen — Ray+Rose's daughter) is the *same* cross-root marriage the engine has correctly detected and reordered for all session, but the old `directChildOfRoot` check only recognized a bridging couple when both partners were literal *direct* children of a root group's own `ChildIds` — Marc is now a grandchild of a root, not a direct child, so the check silently stopped firing. Both Dora's subtree and Ray+Rose's subtree then independently tried to place Marc and Ellen via ordinary recursion, and whichever ran first hijacked the other's position, stretching a stray connector across the canvas. Fixed by replacing the single-hop check with a `descendantOfRoot` map built by walking the same `primaryGroup`-driven recursion `PlaceGroup` itself performs, so a bridging marriage is detected regardless of nesting depth — no changes needed to the downstream adjacency-reorder or midpoint-placement steps, since those already operate on whole root groups. One known, documented limitation left in place: the "sort children to the inner edge" cosmetic polish still only applies at a root's own direct `ChildIds` level, so a deep cross-root couple lands correctly but without that same inner-edge polish (not incorrect, just less tidy). Regression test: `CrossRootCouple_StillDetectedWhenOneSideIsNestedUnderAGrandparent` — verified with 20 consecutive clean runs. Full suite (66 Core + 18 Web) green.
- [x] **[DATA INTEGRITY] Orphaned relationships from a Person soft-delete that bypassed the `DeleteAsync` cascade (found and fully fixed 2026-07-08/09)** — while manually testing "delete a person with relationships, then restore, confirm relationships come back too" (chosen because `PersonService.DeleteAsync`/`RestoreAsync` stamp cascade-deleted relationships with the person's exact `DeletedAt` timestamp, then restore only rows matching that timestamp — see `CLAUDE.md`), Marc Rosenberg's Sibling relationship to Elliot came back **duplicated**: one live row from the current Elliot, and one live row still pointing at an *older* Elliot person (`0CAF8540`) who is himself soft-deleted. Root cause, reconstructed from raw `CreatedAt`/`DeletedAt` timestamps in `People`/`Relationships`: the original Elliot (created 2026-06-07, same batch as Marc) went through several bulk-PDF-import-and-rollback cycles on 2026-06-24 — most of those rollbacks correctly matched person + relationship `DeletedAt` timestamps (clean cascade), but the final one (`13:59:03`, person-only) soft-deleted Elliot's `Person` row **without** touching his three original relationship rows (Sibling→Marc, Parent from Bud, Parent from Florence — all still `DeletedAt = NULL` at the time). That means some path in the import/rollback flow (`ClaudeImportService` or its rollback logic — bulk import is currently deactivated per the entry above, but its code and any residual `ImportBatch` data are still in place) deletes `Person` rows directly instead of going through `PersonService.DeleteAsync`, so the relationship cascade never ran. Not knowing the original Elliot still existed (soft-deleted, invisible in the UI) rather than being restorable, a second "Elliot Rosenberg" person was manually created on 2026-07-07 with the same Sibling/Parent relationships — so the tree carried two Elliot person rows (one dead but still relationship-linked, one live) doing the same job. **(1) done 2026-07-08** — the three orphaned rows (`0DAF8540` Sibling, `0EAF8540`/`0FAF8540` Parent) were soft-deleted directly via SQL, stamped with the same `DeletedBy` (Doug's `AppUser.Id`) as the original person delete; Marc now shows exactly one live relationship of each kind. **(2) done 2026-07-08** — root cause was `ClaudeImportService.RollbackBatchAsync`: it soft-deleted every `Person` in the batch but only cascade-soft-deleted a `Relationship` when *both* endpoints were in the batch, so a relationship linking a batch person to a pre-existing one (exactly Elliot→Marc) survived as a live orphan. Fixed to cascade on either side, matching `PersonService.DeleteAsync`; also had to rewrite it off `ExecuteUpdateAsync` (not supported by the InMemory EF provider this repo's tests use, and the only place in the codebase using that bulk-update pattern) onto normal tracked-entity updates so it could get regression coverage — 3 new tests in `ClaudeImportServiceRollbackTests`. **(3) done 2026-07-09** — the broader "add server-side validation" idea: new `IDataIntegrityService.FixOrphanedRelationshipsAsync` finds every live `Relationship` referencing a soft-deleted `Person` and auto-soft-deletes it to match (same correction as (1), just automatic instead of hand-run SQL). Hybrid detection/response, chosen deliberately over either extreme — flag-only would mean the same manual toil every time this recurs, pure auto-fix-and-forget would mask the early-warning signal that something is still bypassing `DeleteAsync`'s cascade (exactly the signal that led to finding (2)): runs automatically on every app startup (best-effort, never blocks startup, mirrors the existing migration-failure-email pattern) *and* is exposed as a manual "Run integrity check" button in Admin's Deleted tab; either path also writes one audit-log entry per fix, and a startup run that finds anything sends an email alert so the root cause still gets investigated rather than silently healing forever. Regression tests: `DataIntegrityServiceTests` (4 cases). 75 Core tests green.
- [x] **[UX GAP] A signed-in user's own linked Person being soft-deleted silently drops them onto an arbitrary stranger's tree (found and fixed 2026-07-08)** — surfaced while manually testing duplicate-person cleanup: deleting a Person who happens to be the currently-signed-in account's own linked person (`AppUser.PersonId`) doesn't clear that reference, and neither `Home.razor`'s `_currentUserIsUnlinked` computation nor `CheckAndShowLinkingModalIfNeededAsync`'s recovery-modal trigger could distinguish "never linked" (`PersonId` null) from "was linked, now dangling" (`PersonId` set, but the Person it points at is soft-deleted) — both only checked `PersonId.HasValue`, which stays `true` in the dangling case. The result: the app silently fell through to an arbitrary "first person" fallback with no error, no message, no relink prompt — the hero overlay just confidently displayed a total stranger's tree as if nothing happened. Fixed by extracting the resolvability check into `LinkedPersonResolver.IsResolved(personId, people)` (mirrors `PersonNameDuplicateMatcher`'s "pull logic out of the heavy Razor page so it's unit-testable" pattern) and using it in both places instead of `PersonId.HasValue` — a dangling `PersonId` now gets the exact same treatment as "never linked": the "Choose your starting point" empty state instead of a stranger's tree, and `CheckAndShowLinkingModalIfNeededAsync` auto-opens the recovery modal to reconnect. Also fixed a related pre-existing gap in the same function: `_anchorPersonId` (drives lineage-side tree ordering) was never refreshed after a successful recovery-link, so a user who linked via the recovery path kept a stale/null anchor even once properly linked. Regression tests: `LinkedPersonResolverTests` (4 cases — never linked, resolved, dangling, empty roster). Full suite green (71 Core + 41 Web).
- [x] **`LinkUserToTreeAsync` let a "is this you?" match crash on an already-claimed Person instead of failing cleanly (found and fixed 2026-07-08)** — surfaced while manually testing the new duplicate-detection modal's subject-first path: two different test accounts (`test4`, `test5`) both happened to be linked to a person named "Elliot Rosenberg" (two live, differently-created Elliot records from earlier testing this same session). The "is this you?" picker offered both as valid matches, but selecting *either* threw a raw `DbUpdateException` — `Cannot insert duplicate key row ... unique index 'IX_AspNetUsers_PersonId'` — because `AuthService.LinkUserToTreeAsync`'s existing-person branch never checked whether the target `Person` was already claimed by a *different* `AppUser` before writing; it just let SQL Server's unique constraint reject the save and let the exception bubble out as a raw error toast. This gap predates today's feature — the plain "are you already on this tree? pick yourself" flow (`LinkToExistingPersonAsync`) had the exact same hole, today's new duplicate-detection modal just happened to be the first code path to actually collide with it (real family data is unlikely to have two people who both already registered under the exact same name — this needed the session's accumulated test-account cruft to surface). Fixed two ways: (1) `LinkUserToTreeAsync` now checks `ctx.Users.AnyAsync(u => u.PersonId == personId && u.Id != userId)` before writing and returns a clean `"X is already linked to another account."` failure instead of ever reaching the DB constraint; (2) `LinkToTreeModal`'s duplicate-confirm picker now proactively filters out already-claimed candidates via a new `IAuthService.GetLinkedPersonIdsAsync` — only for the "is this you?" case (`ConfirmUserDuplicate`), not the story-subject case (`ConfirmSubjectDuplicate`), since a story subject like "Bill" is allowed to already have his own separate account. Regression tests: `LinkUserToTreeAsync_PersonAlreadyLinkedToAnotherUser_FailsCleanly_DoesNotThrow`, `LinkUserToTreeAsync_SameUserRelinkingSamePerson_StillSucceeds` (confirms re-linking yourself to the same person you already claimed still works — only a *different* user holding the `PersonId` is a conflict). Full suite green (71 Core + 37 Web).
- [x] **[TECH DEBT] `AuthService` doesn't follow the documented `ServiceResponse<T>` + try/catch pattern (found 2026-07-09, completed 2026-07-28)** — unified `AuthService` to return `ServiceResponse<T>` across all methods, added try/catch + logging to all methods, deleted `AuthResult`/`InviteResult` records. Updated 7 Razor components and test infrastructure. All 116 tests pass. (PR #17)
- [x] **Add a delete action to the People list and Person edit screens (found 2026-07-09, fixed 2026-07-26)** — `PersonDetailDrawer` now has full delete support. Added delete buttons to `People.razor` (per-row icon) and `PersonEdit.razor` (outlined button below form). Both route through `ConfirmDialog` with clear warnings. (PR #15)
- [x] **[SECURITY — Medium] No role-based authorization on high-leverage CRUD service methods (found 2026-07-09, completed 2026-07-29)** — implemented Admin vs Member role distinction; `UpdateAsync`/`DeleteAsync` on Person and Relationship gated on `IsSuperUser || IsAdmin`. (PR #18)
- [x] **Semantic duplicate detection with fuzzy name matching (completed 2026-07-29)** — PersonNameDuplicateMatcher upgraded from exact-match to Levenshtein-distance fuzzy matching with 80% similarity threshold. Catches typos and common variations while prioritizing exact matches first. (PR #19)
- [ ] **Gherkin/BDD test suite (pending)** — add SpecFlow or similar BDD framework for human-readable acceptance tests. Scope: cover the main user journeys (sign up, link to tree, add person, view tree) with Given-When-Then scenarios. Benefits: stakeholder-visible test documentation, regression safety as features grow.
- [ ] **Test coverage reporting in README (pending)** — integrate code coverage measurement (e.g., OpenCover or Codecov) into CI pipeline; display coverage badge and summary in README. Current status: 124 automated tests (75 Core + 49 Web) but no formal coverage metrics exposed yet.
- [x] **Mobile overhaul: touch/pinch-zoom on the tree canvas + combined mobile control panel (2026-08-08, on `feature/mobile-overhaul`, pending live-device verification before merge)** — production mobile was reported as unusable: couldn't scroll/pan the tree, navbar looked broken, toolbar was absent. Root cause for the pan/zoom issue was concrete: `canvas-interaction.js` was 100% mouse+wheel-driven with zero touch/pointer handling, while `.ft-viewport`'s `touch-action:none` blocked the browser's native touch fallback too — touching the canvas did nothing at all. Fixed by migrating the whole file to Pointer Events (single code path for mouse/touch/pen; `setPointerCapture` removes the old `window`-level mousemove/mouseup fallback; a second simultaneous pointer drives pinch-to-zoom via the existing `_applyZoomAt` zoom-toward-a-point math). Separately, while scoping the navbar/toolbar complaints, decided to consolidate the hero overlay (previously `display:none` on mobile) and the floating toolbar's inline expand into one `MobileControlPanel` (focus-person info + Zoom In/Out/Center/Reset), opened via the AppBar identity tap or the toolbar's mini pill — both routed through `TreeContextService` (extended with `RequestZoomIn`/`RequestZoomOut`/`RequestResetView`/`ToggleMobilePanel`/`CloseMobilePanel`, mirroring the pre-existing `RequestCenterTree` pattern). This also removed a confirmed dead affordance: `CustomAppBar`'s mobile identity block had `pointer-events:none` with an unwired `ToggleContext()`/`_contextExpanded` behind it — a real candidate for "the navbar looked broken." **Known gap**: the actual root cause of the navbar complaint (if it wasn't just the dead tap target) was never confirmed live — the available browser automation this session couldn't shrink its render viewport to actually trigger the `max-width:768px` breakpoint, so Phase 0 of the plan (reproduce-then-fix) couldn't run as intended. Needs a real device or real DevTools responsive-mode check before/shortly after merge. 12 new bUnit tests (`CustomAppBarTests`, `CustomToolbarTests`, `MobileControlPanelTests`); full suite green (75 Core + 60 Web, 4 pre-existing skips unrelated).
- [ ] **`ftDrag.js` touch/pointer support for repositioning the toolbar/hero (deprioritized 2026-08-08)** — `ftDrag.js`'s drag implementation is still mouse-only (`mousedown`/`mousemove`/`mouseup`). Zero live impact today: the draggable grip is hidden on mobile, and the mobile toolbar trigger's position is now CSS-anchored (not user-draggable) per the mobile-overhaul entry above. Only worth doing if mobile drag-to-reposition becomes an actual feature request.
- [ ] **Confirm the mobile navbar fix on a real device/DevTools (follow-up to mobile overhaul above)** — this session's browser automation couldn't emulate a real mobile viewport (`window.innerWidth` never actually shrank despite the tool reporting success), so the navbar/toolbar diagnosis in the mobile-overhaul entry above is unconfirmed. Load `/` at ≤768px width on a real phone or DevTools responsive mode and verify: hamburger menu, AppBar layout, `MobileControlPanel` opening from both the identity tap and the canvas mini-trigger, no console errors.

---

## Recently Completed

- [x] **Naming conventions reviewed (2026-06-17)** — audited table/column naming after adding `Stories`; kept PascalCase table names, plural table nouns (`People`, `Media`, `Stories`, etc.) with singular C# entity classes, and plain `Id` PKs. This already matches standard .NET/EF Core + SQL Server convention (lowercase-snake_case is Postgres/Rails advice, not applicable here; `TableNameId`-style PKs would conflict with ASP.NET Identity's own `Id` columns). No renames needed.
- [x] **Admin Imports tab** — replaced placeholder alert with full `ImportFormPanel` component; extracted import UI (GEDCOM/PDF/CSV/paste tabs + action bar) into shared `ImportFormPanel.razor`; used in both `/import` page and admin tab; import history table preserved below the form; Blazor stale-circuit reconnect modal also added
- [x] **Dashboard** — `/dashboard` hub with family stats (total/living/generations/photos), quick actions, recently added list, "Coming soon" export section, feature-request and contact-admin buttons
- [x] **Import family data** — `/import` page with GEDCOM / PDF / CSV / paste-text tabs; `IImportService` (`ClaudeImportService`) backend; `ImportBatch` model + `AddImportBatch` migration; preview-before-commit flow
- [x] **Feature request backend** — `UserMessage` DB model + `AddUserMessages` migration; `IUserMessageService.SubmitFeatureRequestAsync`; Admin panel "Messages" tab shows all submissions with type badge (Feature / Message)
- [x] **Password reset email** — `IEmailSender` abstraction; `SmtpEmailSender` (Gmail SMTP) + `LogEmailSender` (dev console fallback); `AuthService` sends reset link automatically; Gmail App Password configured in Azure
- [x] **Family scoping** — `ICurrentUserService` (interface in Core, impl in Web); `FamilyId` claim baked into auth cookie; all service queries scoped; `CreatedBy`/`UpdatedBy`/`DeletedBy` stamped on every write; super-users bypass scoping
- [x] **DB performance indexes** — filtered composite indexes on People, Relationships, AuditLogs via `AddPerformanceIndexes` migration
- [x] **Testing** — 11 xUnit tests with InMemory EF; covers create/audit stamping/family scoping/soft delete/restore/canonical ordering/duplicate prevention
- [x] **Auth** — ASP.NET Core Identity with cookie auth; Google OAuth + email/password login; invite-only registration (`Auth:RegistrationMode`); rate limiting on `/auth/do-login` (5 req/15 min/IP); account lockout after 5 failed attempts; super-user bootstrap on startup; `LoginOverlay`, `Register.razor` with `?invite=<id>` query param (opaque invite-row id, not the raw token); `DevAuth` bypass for dev; `Admin.razor` with dashboard, deleted people, audit log, users, and activity tabs
- [x] **SVG export — multi-style/theme** — `ExportDialog` updated with Style (Classic/Minimal/Dark), Color Theme (Forest/Ocean/Sepia/Mono), and Degrees of Separation slider; BFS filter to include only people within N hops of focus person; `SvgExportService` rewired with 12 hand-tuned palettes, radial gradients, drop shadows, decade bands (Classic), and flat rendering (Minimal/Dark)
- [x] **Focus persisted to DB** — `AppUser.FocusPersonId` column added (migration `20260609165520_AddUserFocusPerson`); `IAuthService.SaveFocusPersonAsync` / `GetFocusPersonIdAsync`; `ResolveFocusAsync` chains DB → localStorage → first person; login/Google OAuth redirects to `/?focus=<id>` using `FocusPersonId ?? PersonId`
- [x] **Search opens drawer without re-centering** — search now navigates to `/?view=<id>` instead of `/?focus=<id>`; `OnParametersSetAsync` handles `View` param (opens drawer only) separately from `Focus` param (re-centers tree + opens drawer)
- [x] **CI/CD split** — `deploy-web.yml` is now `workflow_dispatch` only (manual deploy); new `ci.yml` runs build + test on every push to `master`/`main`; `deploy-api.yml` deleted (leftover from old separate-API architecture — Core is now a class library, not a deployable)
- [x] **Pre-auth iteration** — soft delete on Person/Relationship/Medium (`DeletedAt`/`DeletedBy` + EF Global Query Filters); `AuditLog`, `UserActivity`, `AppUser`, `UserFamily`, `UserInvite` tables created; `IAuditLogService` writes on Create/Update/Delete/Restore; `PersonService.DeleteAsync` is now a soft delete; `PersonService.RestoreAsync` + `GetDeletedAsync` added
- [x] **Export dialog (initial)** — toolbar FileDownload button opens `ExportDialog` with scope (all/immediate/ancestors/descendants) and format (JSON/CSV); downloads via `ftDownloadFile` JS; RFC 4180-compliant CSV
- [x] `FamilyId` schema migration — `Family` table added; `Person.FamilyId` (nullable FK); seeder creates "My Family" and assigns all seeded people to it
- [x] Cross-root couple layout fix — children of two sibling-in-law families (e.g. Rose/Ray and Bud/Florence) no longer tangle horizontally; each partner placed as leaf under own parent group, children centered at couple midpoint
- [x] Former/divorced spouse support — `Relationship.EndDate` distinguishes active (null) from former (set); `PersonDto.FormerSpouseIds` added; dashed grey 💔 connector vs. solid green ❤ in canvas; full UI in `PersonForm`
- [x] Classic pedigree T-bar connectors — replaced bezier arcs with straight horizontal couple lines, vertical stems, T-bars, and vertical drops
- [x] Draggable toolbar and hero overlay — Blazor owns position state; JS calls `OnDragEnd` on mouseup; positions persisted to `localStorage`
- [x] Reset button on toolbar — clears drag positions, removes `localStorage` entries, centers tree
- [x] Focus persistence — `localStorage` saves the focused person's Id; survives page refresh; URL `?focus=<id>` overrides and re-saves
- [x] Shareable link — "Share" button copies `/?focus=<id>` URL to clipboard
- [x] Sibling inference dialog — after adding a sibling, offers to link that sibling's existing siblings
- [x] `QuestionDetector` — extracts questions from biography notes and surfaces them as toasts post-save
- [x] Blob storage — Azure Blob Storage integrated for photo uploads via `BlobStorageService`
- [x] Multi-photo upload with primary photo selection
- [x] All person fields saved (birthplace, gender, maiden name, biography, etc.)
- [x] `ChildIds` and `SiblingIds` persisted in relationship sync
- [x] Dark/light mode toggle with `localStorage` persistence

---

## Vision: A Family Tree App That Tells Stories

### Phase 1 — Core foundation ✅ (largely complete)
| Area | Status |
|------|--------|
| Data model — Person, relationships, notes, photos | ✅ done |
| CRUD UI — add/edit/delete with clean forms | ✅ done |
| Tree view — zoom, pan, focus, T-bar connectors | ✅ done |
| Theme — light/dark mode | ✅ done |
| Hosting — Azure App Service + Blob Storage | ✅ done |
| Accounts — sign in (Google, role-based) | ✅ done |
| Privacy — private tree by default | ✅ done |

---

### Phase 2 — Personalization & storytelling
| Area | Features 
|------|----------|
| Profile cards | Biography, photos, life events |
| Events table | Structured life events per person (bar mitzvah, immigration, military, etc.) — see `FutureFeatures/events-table.md` |
| Stories table | ✅ done — see `FutureFeatures/stories-table.md` |
| Timeline view | Chronological events + stories per person — see `FutureFeatures/person-timeline-view.md` |
| Media | ✅ Multi-person photo tagging (in backlog); Documents, voice clips (photos already done) |
| Design polish | Smooth transitions |
| Search & filter | By name, year, or relation |
| Responsive layout | ✅ done (2026-06-17) — mobile-friendly tree and forms |

---

### Phase 3 — Collaboration & sharing
| Area | Features |
|------|----------|
| Story invite flow | ✅ done — see `FutureFeatures/story-invite-flow.md` |
| Share a memory / Public profiles | Logged-in family members submit memories; optional public read-only profile URL — see `FutureFeatures/share-memory-public-profile.md` |
| Invites | Share tree with family (viewer/editor roles) |
| Change history | "Recently added/updated" feed |
| Comments | Collaborative memories on person profiles |
| Notifications | Birthday reminders, new photo alerts |
| Public view | Optional public tree with privacy controls |
| Real-time presence | See who else is browsing concurrently |

**Admin dashboard ideas (from 2026-06-06 brainstorm):**
- Track all changes with audit log
- Admin can disable features per user or lock out users
- Optional daily CRUD cap (e.g. 10 ops/day) with ability to request more
- Manual "donor" flag (e.g. Venmo confirmed) unlocking additional privileges
- Visibility limit by relationship depth (e.g. only see people within 3 links) — complex but possible via BFS on the graph

---

### Phase 4 — Intelligence & insights
| Area | Features |
|------|----------|
| Relationship inference | Auto-detect likely missing links |
| Duplicate detection | Merge similar people |
| Age & generation analytics | Oldest ancestor, average lifespan, etc. |
| AI suggestions | "Would you like to add Mary as Emma's grandmother?" |
| Export/import | GEDCOM, PDF, CSV |

---

### Phase 5 — Growth & polish
| Area | Features |
|------|----------|
| Themes | Family crest, color palette, custom fonts |
| Performance | Lazy loading for large trees |
| Localization | Multi-language support |
| Mobile layout | Improved canvas and form experience on phone |

---

## Optional "wow" features
- **Timeline slider** — drag to filter visible generations by year range
- **Animated connectors** — subtle pulse along parent lines when focusing
- **Photo avatars** — circular crops with soft shadows replacing initials
- **GEDCOM import/export** — interoperability with standard genealogy tools
- **AI-assisted suggestions** — relationship completion from biography text



- Introductory demo
- [x] Half-siblings (asked 2026-12-19, done 2026-12-20, `feat/half-sibling-bar`). The always-on dotted bar
      added 3,674 crossings across 500 generated families (limit 600), so it was dropped. Instead
      `FamilyTreeCanvas` draws a dotted green bracket, labelled "half-sibling", from the focused person
      to each half-sibling (one shared parent). Drawn in the canvas, so it works under every engine, adds no
      lines to the standing layout and needs no new layout version.
      Test: `FamilyTreeCanvasRenderTests.HalfSiblingBrackets_AreDrawnOnlyForTheFocusedPerson`.
      Still open: list half-siblings in the detail drawer.
- [x] Half-siblings always linked (asked 2026-12-20, `feat/half-sibling-link`): "I want a reasonable visual
      representation that half brothers are indeed siblings." `HalfSiblingLinks` draws a light grey
      dotted line (same dots as the sibling-only links) from circle edge to circle edge between half-siblings
      within 400px, as a left-to-right chain; skipped if full siblings, too far apart, or a person stands on
      the line. The green focus bracket remains for those the line doesn't reach. Drawn in the canvas: no
      engine change, no new layout version, nobody moves. Tests: `HalfSiblingLinksTests`. Live look: Ray to
      Morton gets a link; William joins through Morton (full brothers share one connector).
      Not tried: a half-sibling pair with an unusually crowded row (the blocked case just hides the line).
- [x] Half-sibling link moved onto the family lines (asked 2026-12-20 after seeing it live, with a marked
      screenshot; `feat/half-sibling-bus-link`). The circle-to-circle diagonal read as an afterthought. Now
      the dotted line runs along one brother's own connector bar (Ray's, at his bar height) across to the line
      from the other family's marriage (Louis and Libby) down to Morton and William, 100px on the live tree.
      Used when that line reaches the bar's height and the run is within 400px; otherwise the circle line.
      Test: `HalfSiblingLinksTests.LiveRay_...` uses the live numbers. Not tried on the live tree yet.

- [x] The ended-marriage mark is a small grey drawn broken heart, not the bright red emoji (asked
      2026-12-19; canvas and SVG export).
