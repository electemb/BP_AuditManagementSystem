using System.Globalization;
using Crm.Auditors.Application;
using Microsoft.AspNetCore.Http;

namespace Crm.Auditors.Endpoints;

/// <summary>Reads uploaded files and form values the same way on every endpoint that takes them.</summary>
internal static class Uploads
{
    public static IResult NotMultipart() =>
        Results.Problem("Send this as multipart form data.", statusCode: StatusCodes.Status415UnsupportedMediaType);

    public static DateOnly? ReadDate(string? value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    public static UploadFile ToUpload(IFormFile file, Stream content) => new(content, file.FileName, ContentTypeOf(file), file.Length);

    /// <summary>Decided from the file name, because the browser's claim about the type is not to be trusted.</summary>
    private static string ContentTypeOf(IFormFile file) => Path.GetExtension(file.FileName).ToLowerInvariant() switch
    {
        ".pdf" => "application/pdf",
        ".png" => "image/png",
        ".jpg" or ".jpeg" => "image/jpeg",
        _ => "application/octet-stream",
    };
}
