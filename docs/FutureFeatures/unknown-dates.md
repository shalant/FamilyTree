# "Has died, date unknown" and year-only dates

**Update 2026-12-24:** the year-only half was built differently, as a stored precision (`KnownDate`, see CLAUDE.md, "Dates carry how exact they are"). "Has died, date unknown" is still only a plan.

Plan, 2026-12-22. **Not approved.** Fixes UX/UI finding B1 (High) and N3 (Medium), and the "enter just a year" request (`docs/TodoList.md`, 2026-12-19).

## The two problems

1. `PersonDto.IsDeceased` is `DeathDate.HasValue`, so anyone without a death date counts as living: on People, the Dashboard, the birthday bird and the SVG export. The facts banner alone already excludes ages over `PlausibilityRules.MaxLifespan`.
2. A date needs a day and month. People who know only the year appear to have typed 1 January, which the app then shows as fact.

## Proposed model

Three new columns on `Person`, all `bool`, default false:

| Column | Meaning |
|---|---|
| `IsMarkedDeceased` | Has died. Needed only when there is no death date. |
| `BirthYearOnly` | Only the year of `BirthDate` is known. |
| `DeathYearOnly` | Only the year of `DeathDate` is known. |

A year-only date is stored as 1 January of that year with its flag set. Sorting, the tree's year axis and both layout engines keep working unchanged. The risk is that some display path forgets the flag and shows "1 January", so all date text goes through one formatter and a test scans for direct formatting of these two fields.

*Alternative:* separate `BirthYear`/`DeathYear` integer columns. Nothing invented is ever stored, but every reader of a date (rules, layout, export, age) needs a second path. Not recommended.

`IsDeceased` becomes: has a death date, **or** is marked deceased, **or** was born more than `MaxLifespan` years ago.

## What changes

- **Form:** an "Only the year is known" tick beside each date, and a "Has died" tick shown when there is no death date.
- **Display:** drawer, People, tree label, tooltip, export: "1889", not "1 Jan 1889". A dead person with no dates reads "Deceased".
- **Age:** with either date year-only, show "about 52". No birthday bird for a year-only birth date.
- **Rules:** `PlausibilityRules` compares by year when either side is year-only.
- **Writes:** `PersonUpsertDto`, `PersonMapper.ToUpsertDto` (or a later save wipes the flags), `AuditChanges`, delete and restore.
- **Export:** GEDCOM writes `DATE 1889`, and `DEAT Y` for died-date-unknown. CSV follows.
- **Layout:** the dates it reads are unchanged, so no engine changes.

## Existing data

Nothing is converted automatically: a real 1 January birthday looks the same as a typed year. Data check gains a list, "dates on 1 January: is only the year known?", and a list of undated people who count as living.

## Delivery

Two PRs, each with a migration: (1) has died, which fixes the High finding on its own; (2) year-only dates.

## Decisions needed

1. An undated person with no tick: keep counting as living (proposed), or show as "unknown", a third state on People and the Dashboard?
2. Should "born over `MaxLifespan` years ago" mark someone deceased by itself (proposed), or only flag them in Data check?
3. May Members set "has died" on records they can't otherwise edit? Proposed: no, the usual edit rules apply.
