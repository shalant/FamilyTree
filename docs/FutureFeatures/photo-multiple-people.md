# A photo can show more than one person

Status: built on `feat/photo-multiple-people` (2026-12-15), not yet merged or deployed. Doug confirmed the
rules below on 2026-12-15 and walked the media page by hand locally (tag, untag, profile-photo clear).

## Design

- `Medium.PersonId` stays as the photo's **owner** (who it was uploaded for). A new join table
  `MediumPeople` (`MediumId`, `PersonId`) lists everyone **in** the photo, owner included.
  The migration backfills one row per existing photo, so every photo has at least one person.
- **Everyone tagged must be in the same family.** A photo is never shared across families, so the
  existing family scoping (super-user sees all, anyone else only their family, no `FamilyId` sees
  nothing) is unchanged in meaning: a photo is visible when a tagged person who is not deleted
  is visible. This is the rule `MediumService` and `MediaAccessService` now both use.
- **Who may tag or untag:** the uploader or an Admin (the same people who may delete it), from "Who's in it"
  on each photo tile of the person's media page. `MediumService.CreateAsync` also accepts `PersonIds` at
  upload, but the upload screen doesn't offer a picker yet (a photo is tagged after it is uploaded).
- **A person deleted:** the photo stays for everyone still tagged (people are soft-deleted, so the
  deleted person's tag drops out of every query and returns with them on restore). If nobody
  tagged is left, the photo is simply not shown, as before.
- **Untagging or deleting** clears the profile photo of anyone whose profile photo it was.
- **Owner:** if the owner is untagged, ownership moves to the first remaining person.
- At least one person must stay tagged.
