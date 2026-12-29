using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

namespace FamilyTree.Web.Modules.Components;

/// <summary>The bytes to upload for a chosen photo: shrunk in the browser where it can be.</summary>
public static class PhotoUpload
{
    public const long MaxBytes = 8L * 1024 * 1024;

    public static async Task<(byte[] Bytes, string Mime, string FileName)> ReadAsync(
        IJSRuntime js, IBrowserFile file, string? inputId, int fileIndex)
    {
        if (inputId is not null && file.ContentType.StartsWith("image/"))
        {
            try
            {
                var base64 = await js.InvokeAsync<string?>("ftCompressImage", inputId, fileIndex, 1400, 0.82);
                if (base64 is not null)
                    return (Convert.FromBase64String(base64), "image/jpeg", Path.ChangeExtension(file.Name, ".jpg"));
            }
            catch { }
        }

        using var ms = new MemoryStream();
        await file.OpenReadStream(MaxBytes).CopyToAsync(ms);
        var name = file.ContentType == "image/jpeg" ? Path.ChangeExtension(file.Name, ".jpg") : file.Name;
        return (ms.ToArray(), file.ContentType, name);
    }
}
