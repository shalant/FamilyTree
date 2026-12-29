using FamilyTree.Core.Data;
using FamilyTree.Core.Models;
using FamilyTree.Shared;
using FamilyTree.Shared.DTOs.Medium;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Gif;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;

namespace FamilyTree.Core.Services;

public class MediumService(
    IDbContextFactory<AppDbContext> dbFactory,
    IBlobStorageService blobStorage,
    ILogger<MediumService> logger,
    IAuditLogService auditLog,
    ICurrentUserService currentUser) : IMediumService
{
    // Media belong to whoever owns the person. Same rule as PersonService.ScopedPeople:
    // super-user sees all, everyone else only their own family, no FamilyId sees nothing
    // (findings S3/S4/S6, docs/security.md, 2026-10-10).
    private IQueryable<Guid> VisiblePersonIds(AppDbContext ctx)
    {
        var familyId = currentUser.FamilyId;
        var isSuperUser = currentUser.IsSuperUser;
        return ctx.People
            .Where(p => isSuperUser || (familyId.HasValue && p.FamilyId == familyId))
            .Select(p => p.Id);
    }

    // A photo is visible when a living person tagged in it is visible. Everyone tagged is in
    // one family (CheckSameFamilyAsync), so this never exposes a photo across families, and a
    // photo outlives its owner being deleted while anyone else in it remains.
    // docs/FutureFeatures/photo-multiple-people.md
    private IQueryable<Medium> VisibleMedia(AppDbContext ctx)
    {
        var visible = VisiblePersonIds(ctx);
        return ctx.Media.Where(m => ctx.MediaPeople.Any(t => t.MediumId == m.Id && visible.Contains(t.PersonId)));
    }

    private static async Task<Dictionary<Guid, List<Guid>>> LoadTagsAsync(
        AppDbContext ctx, IReadOnlyCollection<Guid> mediumIds, CancellationToken ct)
    {
        var tags = await ctx.MediaPeople.AsNoTracking()
            .Where(t => mediumIds.Contains(t.MediumId))
            .Select(t => new { t.MediumId, t.PersonId })
            .ToListAsync(ct);
        return tags.GroupBy(t => t.MediumId).ToDictionary(g => g.Key, g => g.Select(t => t.PersonId).ToList());
    }

    private static List<Guid> TagsOf(Dictionary<Guid, List<Guid>> tags, Medium m) =>
        tags.TryGetValue(m.Id, out var ids) ? ids : new List<Guid>();

    // Everyone in one photo must be in one family, so a tag can never hand a photo to another
    // family. Returns an error message, or null when the people are acceptable. A person not
    // visible to the caller gets the same "not found" as one that doesn't exist.
    private async Task<string?> CheckSameFamilyAsync(
        AppDbContext ctx, IReadOnlyCollection<Guid> personIds, CancellationToken ct)
    {
        var visible = VisiblePersonIds(ctx);
        var found = await ctx.People.AsNoTracking()
            .Where(p => personIds.Contains(p.Id) && visible.Contains(p.Id))
            .Select(p => new { p.Id, p.FamilyId })
            .ToListAsync(ct);
        var missing = personIds.FirstOrDefault(id => found.All(p => p.Id != id));
        if (missing != Guid.Empty) return $"Person {missing} not found.";
        if (found.Select(p => p.FamilyId).Distinct().Count() > 1)
            return "Everyone in a photo must be in the same family.";
        return null;
    }

    // ─────────────────────────────────────────────────────────────
    //  GET ALL
    // ─────────────────────────────────────────────────────────────
    public async Task<ServiceResponse<List<MediumDto>>> GetAllAsync(CancellationToken ct = default)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            var media = await VisibleMedia(ctx)
                .AsNoTracking()
                .OrderByDescending(m => m.CreatedAt)
                .ToListAsync(ct);

            var tags = await LoadTagsAsync(ctx, media.Select(m => m.Id).ToList(), ct);
            var dtos = media.Select(m => MapToDto(m, TagsOf(tags, m))).ToList();
            return ServiceResponse<List<MediumDto>>.Ok(dtos);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error loading all media");
            return ServiceResponse<List<MediumDto>>.Fail(
                "An error occurred loading media.");
        }
    }

    public async Task<ServiceResponse<PhotoPage>> GetPhotosAsync(PhotoQuery query, CancellationToken ct = default)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);
            var photos = VisibleMedia(ctx).AsNoTracking().Where(m => m.Type == "photo");

            if (query.PersonId is { } personId)
                photos = photos.Where(m => ctx.MediaPeople.Any(t => t.MediumId == m.Id && t.PersonId == personId));
            if (query.WithoutCaption)
                photos = photos.Where(m => m.Caption == null || m.Caption == "");

            var words = (query.Search ?? "").ToLower().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            foreach (var word in words.Take(5))
                photos = photos.Where(m => (m.Caption != null && m.Caption.ToLower().Contains(word))
                    || ctx.MediaPeople.Any(t => t.MediumId == m.Id && ctx.People.Any(p => p.Id == t.PersonId
                        && (p.FirstName.ToLower().Contains(word) || p.LastName.ToLower().Contains(word)))));

            var total = await photos.CountAsync(ct);
            var ordered = query.OldestFirst
                ? photos.OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
                : photos.OrderByDescending(m => m.CreatedAt).ThenBy(m => m.Id);
            var page = await ordered.Skip(Math.Max(0, query.Skip)).Take(Math.Clamp(query.Take, 1, 200)).ToListAsync(ct);

            var tags = await LoadTagsAsync(ctx, page.Select(m => m.Id).ToList(), ct);
            return ServiceResponse<PhotoPage>.Ok(new PhotoPage(page.Select(m => MapToDto(m, TagsOf(tags, m))).ToList(), total));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error loading a page of photos");
            return ServiceResponse<PhotoPage>.Fail("An error occurred loading the photos.");
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  GET BY PERSON ID
    // ─────────────────────────────────────────────────────────────
    public async Task<ServiceResponse<List<MediumDto>>> GetByPersonIdAsync(
        Guid personId, CancellationToken ct = default)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            var media = await VisibleMedia(ctx)
                .AsNoTracking()
                .Where(m => ctx.MediaPeople.Any(t => t.MediumId == m.Id && t.PersonId == personId))
                .OrderByDescending(m => m.CreatedAt)
                .ToListAsync(ct);

            var tags = await LoadTagsAsync(ctx, media.Select(m => m.Id).ToList(), ct);
            var dtos = media.Select(m => MapToDto(m, TagsOf(tags, m))).ToList();
            return ServiceResponse<List<MediumDto>>.Ok(dtos);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error loading media for person {PersonId}", personId);
            return ServiceResponse<List<MediumDto>>.Fail(
                "An error occurred loading media for this person.");
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  GET BY ID
    // ─────────────────────────────────────────────────────────────
    public async Task<ServiceResponse<MediumDto>> GetByIdAsync(
        Guid id, CancellationToken ct = default)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            var medium = await VisibleMedia(ctx)
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == id, ct);

            if (medium is null)
                return ServiceResponse<MediumDto>.Fail($"Medium {id} not found.");

            var tags = await LoadTagsAsync(ctx, new[] { id }, ct);
            return ServiceResponse<MediumDto>.Ok(MapToDto(medium, TagsOf(tags, medium)));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error loading medium {Id}", id);
            return ServiceResponse<MediumDto>.Fail(
                "An error occurred loading this media.");
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  CREATE
    // ─────────────────────────────────────────────────────────────
    public async Task<ServiceResponse<MediumDto>> CreateAsync(
        MediumUpsertDto dto, Stream fileStream, CancellationToken ct = default)
    {
        try
        {
            var dtoValidation = ValidationHelper.ValidateDtoNonGeneric(dto);
            if (!dtoValidation.Success)
                return ServiceResponse<MediumDto>.Fail(dtoValidation.Message);

            var fileError = ValidateMediumFile(fileStream, dto);
            if (fileError != null)
                return ServiceResponse<MediumDto>.Fail(fileError);

            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            // Scoped: another family's person (or any person, for an anonymous caller)
            // gets the same "not found" as a GUID that doesn't exist.
            var everyone = dto.PersonIds.Append(dto.PersonId).Distinct().ToList();
            var peopleError = await CheckSameFamilyAsync(ctx, everyone, ct);
            if (peopleError != null)
                return ServiceResponse<MediumDto>.Fail(peopleError);

            var formatError = await ValidateDetectedFormatAsync(fileStream, ct);
            if (formatError != null)
                return ServiceResponse<MediumDto>.Fail(formatError);

            var fileName = $"{dto.Type}-{Guid.NewGuid()}{Path.GetExtension(dto.FileName)}";
            var uploadStream = await ResizeIfOversizedAsync(fileStream, dto.MimeType, ct);
            var url = await blobStorage.UploadAsync(uploadStream, fileName, dto.MimeType, ct);
            // Only dispose if ResizeIfOversizedAsync actually created a new stream — the
            // original fileStream is caller-owned.
            if (!ReferenceEquals(uploadStream, fileStream))
                await uploadStream.DisposeAsync();

            var userId = currentUser.UserId;
            var medium = new Medium
            {
                Id = Guid.NewGuid(),
                PersonId = dto.PersonId,
                FileName = dto.FileName,
                Caption = dto.Caption,
                MimeType = dto.MimeType,
                Type = dto.Type,
                Url = url,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId,
            };

            ctx.Media.Add(medium);
            foreach (var personId in everyone)
                ctx.MediaPeople.Add(new MediumPerson { MediumId = medium.Id, PersonId = personId });
            await ctx.SaveChangesAsync(ct);

            _ = auditLog.LogAsync("Create", "Medium", medium.Id, userId: userId);

            return ServiceResponse<MediumDto>.Ok(MapToDto(medium, everyone));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error creating medium with file upload");
            return ServiceResponse<MediumDto>.Fail(
                "An error occurred uploading and creating this media.");
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  UPDATE
    // ─────────────────────────────────────────────────────────────
    public async Task<ServiceResponse<MediumDto>> UpdateAsync(
        Guid id, MediumUpsertDto dto, CancellationToken ct = default)
    {
        try
        {
            var dtoValidation = ValidationHelper.ValidateDtoNonGeneric(dto);
            if (!dtoValidation.Success)
                return ServiceResponse<MediumDto>.Fail(dtoValidation.Message);

            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            var medium = await VisibleMedia(ctx).FirstOrDefaultAsync(m => m.Id == id, ct);
            if (medium is null)
                return ServiceResponse<MediumDto>.Fail($"Medium {id} not found.");

            var userId = currentUser.UserId;
            medium.Caption = dto.Caption;
            medium.Type = dto.Type;
            medium.UpdatedAt = DateTime.UtcNow;
            medium.UpdatedBy = userId;

            ctx.Media.Update(medium);
            await ctx.SaveChangesAsync(ct);

            _ = auditLog.LogAsync("Update", "Medium", id, userId: userId);

            var tags = await LoadTagsAsync(ctx, new[] { id }, ct);
            return ServiceResponse<MediumDto>.Ok(MapToDto(medium, TagsOf(tags, medium)));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error updating medium {Id}", id);
            return ServiceResponse<MediumDto>.Fail(
                "An error occurred updating this media.");
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  DELETE
    // ─────────────────────────────────────────────────────────────
    public async Task<ServiceResponse> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            var medium = await VisibleMedia(ctx).FirstOrDefaultAsync(m => m.Id == id, ct);
            if (medium is null)
                return ServiceResponse.Fail($"Medium {id} not found.");

            if (!CanDelete(medium))
                return ServiceResponse.Fail("Only the person who added this, or an admin, can delete it.");

            foreach (var url in new[] { medium.Url, medium.OriginalUrl }.OfType<string>())
            {
                _ = await blobStorage.DeleteAsync(url, ct);
                await DeleteThumbnailAsync(url, ct);
            }

            // A profile photo that no longer exists must not stay on anyone. Done here
            // because a Member can't call PersonService.UpdateAsync to clear it.
            await ClearProfilePhotoAsync(ctx, medium, ct);

            ctx.Media.Remove(medium);
            await ctx.SaveChangesAsync(ct);

            _ = auditLog.LogAsync("Delete", "Medium", id, userId: currentUser.UserId);

            return ServiceResponse.Ok();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error deleting medium {Id}", id);
            return ServiceResponse.Fail(
                "An error occurred deleting this media.");
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  EDIT AND REVERT
    // ─────────────────────────────────────────────────────────────
    // Same people as may delete it, since it changes what everyone sees. The upload is never
    // overwritten: the first edit remembers it in OriginalUrl, and each edit is a new file (so
    // no browser shows a stale copy).
    public async Task<ServiceResponse<MediumDto>> EditAsync(Guid id, PhotoEdit edit, CancellationToken ct = default)
    {
        try
        {
            if (edit.ChangesNothing || !IsUsable(edit))
                return ServiceResponse<MediumDto>.Fail("There is no change to save.");

            await using var ctx = await dbFactory.CreateDbContextAsync(ct);
            var medium = await VisibleMedia(ctx).FirstOrDefaultAsync(m => m.Id == id, ct);
            if (medium is null)
                return ServiceResponse<MediumDto>.Fail($"Medium {id} not found.");
            if (!CanDelete(medium))
                return ServiceResponse<MediumDto>.Fail("Only the person who added this, or an admin, can edit it.");

            using var source = new MemoryStream();
            await using (var stored = await blobStorage.DownloadAsync(medium.Url, ct))
                await stored.CopyToAsync(source, ct);
            source.Position = 0;

            // Checked against the bytes before decoding, as on upload.
            IImageFormat? format = null;
            try { format = await Image.DetectFormatAsync(source, ct); }
            catch (UnknownImageFormatException) { }
            if (format is null || !DecodableFormats.Contains(format))
                return ServiceResponse<MediumDto>.Fail("This file can't be edited. Only JPEG, PNG, WebP and GIF photos can.");

            source.Position = 0;
            using var image = await Image.LoadAsync(source, ct);
            Apply(image, edit);

            using var output = new MemoryStream();
            var encoder = format == JpegFormat.Instance
                ? new JpegEncoder { Quality = 92 }
                : image.Configuration.ImageFormatsManager.GetEncoder(format);
            await image.SaveAsync(output, encoder, ct);
            output.Position = 0;

            var name = $"{medium.Type}-{Guid.NewGuid()}.{format.FileExtensions.First()}";
            var url = await blobStorage.UploadAsync(output, name, format.DefaultMimeType, ct);
            medium.OriginalUrl ??= medium.Url;
            return await ReplaceFileAsync(ctx, medium, url, format.DefaultMimeType, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error editing medium {Id}", id);
            return ServiceResponse<MediumDto>.Fail("An error occurred editing this photo.");
        }
    }

    public async Task<ServiceResponse<MediumDto>> RevertAsync(Guid id, CancellationToken ct = default)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);
            var medium = await VisibleMedia(ctx).FirstOrDefaultAsync(m => m.Id == id, ct);
            if (medium is null)
                return ServiceResponse<MediumDto>.Fail($"Medium {id} not found.");
            if (!CanDelete(medium))
                return ServiceResponse<MediumDto>.Fail("Only the person who added this, or an admin, can edit it.");
            if (medium.OriginalUrl is null)
                return ServiceResponse<MediumDto>.Fail("This photo hasn't been edited.");

            var original = medium.OriginalUrl;
            medium.OriginalUrl = null;
            // The extension is the one the upload was stored with.
            var mime = Path.GetExtension(original).ToLowerInvariant() switch
            {
                ".png" => "image/png",
                ".webp" => "image/webp",
                ".gif" => "image/gif",
                _ => "image/jpeg",
            };
            return await ReplaceFileAsync(ctx, medium, original, mime, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error reverting medium {Id}", id);
            return ServiceResponse<MediumDto>.Fail("An error occurred restoring this photo.");
        }
    }

    // Points the photo, and anyone using it as their profile photo, at another file, then removes
    // the file it replaced unless that is the upload.
    private async Task<ServiceResponse<MediumDto>> ReplaceFileAsync(
        AppDbContext ctx, Medium medium, string url, string mimeType, CancellationToken ct)
    {
        var previous = medium.Url;
        foreach (var person in await ctx.People.Where(p => p.ProfilePhotoUrl == previous).ToListAsync(ct))
        {
            person.ProfilePhotoUrl = url;
            person.UpdatedAt = DateTime.UtcNow;
            person.UpdatedBy = currentUser.UserId;
        }
        medium.Url = url;
        medium.MimeType = mimeType;
        medium.UpdatedAt = DateTime.UtcNow;
        medium.UpdatedBy = currentUser.UserId;
        await ctx.SaveChangesAsync(ct);

        if (previous != medium.OriginalUrl)
        {
            // The change is saved; a leftover file must not report it as failed.
            try { _ = await blobStorage.DeleteAsync(previous, ct); }
            catch (Exception ex) { logger.LogWarning(ex, "Couldn't delete a replaced photo file"); }
            await DeleteThumbnailAsync(previous, ct);
        }

        _ = auditLog.LogAsync("Update", "Medium", medium.Id, userId: currentUser.UserId);

        var tags = await LoadTagsAsync(ctx, new[] { medium.Id }, ct);
        return ServiceResponse<MediumDto>.Ok(MapToDto(medium, TagsOf(tags, medium)));
    }

    // A leftover small copy does no harm, so failing to remove one is never reported as a failure.
    private async Task DeleteThumbnailAsync(string url, CancellationToken ct)
    {
        if (Thumbnails.NameForUrl(url) is not { } name) return;
        try { _ = await blobStorage.DeleteAsync(name, ct); }
        catch (Exception ex) { logger.LogWarning(ex, "Couldn't delete a photo's small copy"); }
    }

    private static bool IsUsable(PhotoEdit e) =>
        e.QuarterTurns is >= 0 and <= 3 &&
        e.CropX >= 0 && e.CropY >= 0 && e.CropWidth > 0 && e.CropHeight > 0 &&
        e.CropX + e.CropWidth <= 1.0001 && e.CropY + e.CropHeight <= 1.0001 &&
        e.Brightness is >= 0.5 and <= 1.5 && e.Contrast is >= 0.5 and <= 1.5;

    private static void Apply(Image image, PhotoEdit edit)
    {
        // A phone photo says which way up it is in its metadata; browsers obey it, so do that first.
        image.Mutate(x => x.AutoOrient());
        image.Mutate(x =>
        {
            if (edit.QuarterTurns > 0) x.Rotate((RotateMode)(edit.QuarterTurns * 90));
            if (edit.Mirrored) x.Flip(FlipMode.Horizontal);
        });
        image.Mutate(x =>
        {
            if (edit.Crops)
            {
                var size = x.GetCurrentSize();
                var left = Math.Clamp((int)Math.Round(edit.CropX * size.Width), 0, size.Width - 1);
                var top = Math.Clamp((int)Math.Round(edit.CropY * size.Height), 0, size.Height - 1);
                x.Crop(new Rectangle(left, top,
                    Math.Clamp((int)Math.Round(edit.CropWidth * size.Width), 1, size.Width - left),
                    Math.Clamp((int)Math.Round(edit.CropHeight * size.Height), 1, size.Height - top)));
            }
            if (edit.Brightness != 1) x.Brightness((float)edit.Brightness);
            if (edit.Contrast != 1) x.Contrast((float)edit.Contrast);
            if (edit.BlackAndWhite) x.Grayscale();
        });
    }

    // ─────────────────────────────────────────────────────────────
    //  SET PEOPLE (who is in the photo)
    // ─────────────────────────────────────────────────────────────
    // Same people as may delete it: the uploader or an admin. Whoever is dropped loses the
    // photo as their profile photo. At least one person stays; if the owner is dropped,
    // ownership moves to the first person left.
    public async Task<ServiceResponse<MediumDto>> SetPeopleAsync(
        Guid id, IReadOnlyCollection<Guid> personIds, CancellationToken ct = default)
    {
        try
        {
            await using var ctx = await dbFactory.CreateDbContextAsync(ct);

            var medium = await VisibleMedia(ctx).FirstOrDefaultAsync(m => m.Id == id, ct);
            if (medium is null)
                return ServiceResponse<MediumDto>.Fail($"Medium {id} not found.");

            if (!CanDelete(medium))
                return ServiceResponse<MediumDto>.Fail("Only the person who added this, or an admin, can change who is in it.");

            var wanted = personIds.Distinct().ToList();
            if (wanted.Count == 0)
                return ServiceResponse<MediumDto>.Fail("A photo needs at least one person in it.");

            var peopleError = await CheckSameFamilyAsync(ctx, wanted, ct);
            if (peopleError != null)
                return ServiceResponse<MediumDto>.Fail(peopleError);

            var current = await ctx.MediaPeople.Where(t => t.MediumId == id).ToListAsync(ct);
            // A tag whose person is deleted isn't loaded (query filter) and is left alone.
            var dropped = current.Where(t => !wanted.Contains(t.PersonId)).ToList();
            foreach (var tag in dropped)
            {
                var person = await ctx.People.FirstOrDefaultAsync(
                    p => p.Id == tag.PersonId && p.ProfilePhotoUrl == medium.Url, ct);
                if (person is not null)
                {
                    person.ProfilePhotoUrl = null;
                    person.UpdatedAt = DateTime.UtcNow;
                    person.UpdatedBy = currentUser.UserId;
                }
            }
            ctx.MediaPeople.RemoveRange(dropped);
            foreach (var personId in wanted.Where(w => current.All(t => t.PersonId != w)))
                ctx.MediaPeople.Add(new MediumPerson { MediumId = id, PersonId = personId });

            if (!wanted.Contains(medium.PersonId))
                medium.PersonId = wanted[0];
            medium.UpdatedAt = DateTime.UtcNow;
            medium.UpdatedBy = currentUser.UserId;
            await ctx.SaveChangesAsync(ct);

            _ = auditLog.LogAsync("Update", "Medium", id, userId: currentUser.UserId);

            var tags = await LoadTagsAsync(ctx, new[] { id }, ct);
            return ServiceResponse<MediumDto>.Ok(MapToDto(medium, TagsOf(tags, medium)));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error setting the people in medium {Id}", id);
            return ServiceResponse<MediumDto>.Fail("An error occurred changing who is in this photo.");
        }
    }

    private async Task ClearProfilePhotoAsync(AppDbContext ctx, Medium medium, CancellationToken ct)
    {
        var holders = await ctx.People.Where(p => p.ProfilePhotoUrl == medium.Url).ToListAsync(ct);
        foreach (var person in holders)
        {
            person.ProfilePhotoUrl = null;
            person.UpdatedAt = DateTime.UtcNow;
            person.UpdatedBy = currentUser.UserId;
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  IMAGE RESIZE (backstop for whatever the client didn't already shrink)
    // ─────────────────────────────────────────────────────────────
    // Both real upload paths (PersonForm's profile photo, PersonMedia's gallery) already
    // downscale to 1400px client-side via ftCompressImage before the bytes ever leave the
    // browser — so this almost never fires on the common path. It exists for the fallback:
    // when client-side compression fails (canvas can't decode the file, e.g. some HEIC
    // photos in browsers without native HEIC decoding), both callers silently fall back to
    // uploading the original, unresized file. Without a server-side backstop, that fallback
    // is a real path to a raw, full-resolution phone photo landing in blob storage.
    private const int MaxImageDimension = 2000;

    private static async Task<Stream> ResizeIfOversizedAsync(
        Stream fileStream, string? mimeType, CancellationToken ct)
    {
        if (mimeType is null || !mimeType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) || !fileStream.CanSeek)
            return fileStream;

        try
        {
            fileStream.Position = 0;
            var format = await Image.DetectFormatAsync(fileStream, ct);
            fileStream.Position = 0;
            if (format is null || !DecodableFormats.Contains(format))
                return fileStream;

            using var image = await Image.LoadAsync(fileStream, ct);
            if (image.Width <= MaxImageDimension && image.Height <= MaxImageDimension)
            {
                fileStream.Position = 0;
                return fileStream;
            }

            image.Mutate(x => x.Resize(new ResizeOptions
            {
                Mode = ResizeMode.Max,
                Size = new Size(MaxImageDimension, MaxImageDimension),
            }));

            var encoder = image.Configuration.ImageFormatsManager.GetEncoder(format);
            var output = new MemoryStream();
            await image.SaveAsync(output, encoder, ct);
            output.Position = 0;
            return output;
        }
        catch
        {
            // Not a decodable raster image, or decoding failed for any other reason —
            // upload the original bytes unchanged rather than fail the whole upload.
            // ValidateMediumFile has already gated size and MIME type.
            fileStream.Position = 0;
            return fileStream;
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  VALIDATION & HELPERS
    // ─────────────────────────────────────────────────────────────
    private static readonly HashSet<string> AllowedMimeTypes = new()
    {
        "image/jpeg",
        "image/png",
        "image/webp",
        "image/gif",
    };

    // The formats ImageSharp may decode, checked against the file's actual bytes, not the
    // MIME type the browser sent: a TIFF labelled image/jpeg passes AllowedMimeTypes but
    // would still reach ImageSharp's TIFF decoder, which has open advisories in 3.1.x
    // (docs/security.md, A03).
    private static readonly HashSet<IImageFormat> DecodableFormats = new()
    {
        JpegFormat.Instance,
        PngFormat.Instance,
        WebpFormat.Instance,
        GifFormat.Instance,
    };

    // Rejects a file whose bytes are a recognised image format other than DecodableFormats.
    // Bytes ImageSharp doesn't recognise at all are left alone: they're stored unchanged and
    // never decoded (see ResizeIfOversizedAsync).
    private static async Task<string?> ValidateDetectedFormatAsync(Stream fileStream, CancellationToken ct)
    {
        if (!fileStream.CanSeek)
            return null;

        fileStream.Position = 0;
        IImageFormat? format;
        try
        {
            format = await Image.DetectFormatAsync(fileStream, ct);
        }
        catch (UnknownImageFormatException)
        {
            format = null;
        }
        fileStream.Position = 0;

        if (format is null || DecodableFormats.Contains(format))
            return null;

        return $"{format.Name} images aren't supported. Please upload a JPEG, PNG, WebP or GIF.";
    }

    private static readonly long MaxFileSizeBytes = 8 * 1024 * 1024; // 8 MB (images compressed client-side before upload)

    private static string? ValidateMediumFile(Stream fileStream, MediumUpsertDto dto)
    {
        if (fileStream.Length > MaxFileSizeBytes)
            return $"File size exceeds 50 MB limit. Uploaded file is {fileStream.Length / (1024 * 1024)} MB.";

        if (!string.IsNullOrEmpty(dto.MimeType) && !AllowedMimeTypes.Contains(dto.MimeType))
            return $"File type '{dto.MimeType}' is not allowed. Allowed types: {string.Join(", ", AllowedMimeTypes)}";

        return null;
    }

    // Family photos are hard to replace, so a Member deletes only what they added
    // (decided 2026-11-26). Rows with no recorded uploader are for admins.
    private bool CanDelete(Medium medium) =>
        currentUser.IsSuperUser || currentUser.IsAdmin ||
        (currentUser.UserId.HasValue && medium.CreatedBy == currentUser.UserId);

    private MediumDto MapToDto(Medium medium, List<Guid> personIds) => new()
    {
        CanDelete = CanDelete(medium),
        IsEdited = medium.OriginalUrl is not null,
        Id = medium.Id,
        PersonId = medium.PersonId,
        PersonIds = personIds,
        // Served through the app, never the blob URL (S8): MediaPaths.
        Url = MediaPaths.ToAppPath(medium.Url)!,
        FileName = medium.FileName,
        Caption = medium.Caption,
        MimeType = medium.MimeType,
        Type = medium.Type,
        CreatedAt = medium.CreatedAt,
        RowVersion = medium.RowVersion,
    };
}
