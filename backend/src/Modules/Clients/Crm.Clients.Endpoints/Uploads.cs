using System.Globalization;
using Crm.Clients.Application.Companies;
using Crm.Clients.Domain.Enrollments;
using Microsoft.AspNetCore.Http;

namespace Crm.Clients.Endpoints;

/// <summary>Reads uploaded files and form values the same way on every endpoint that takes them.</summary>
internal static class Uploads
{
    public static IResult NotMultipart() =>
        Results.Problem("Send this as multipart form data.", statusCode: StatusCodes.Status415UnsupportedMediaType);

    public static DateOnly? ReadDate(string? value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    public static int? ReadInt(string? value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : null;

    /// <summary>Where a request from someone with no account came from, kept as evidence of what they agreed to.</summary>
    public static ConsentOrigin OriginOf(HttpContext http) => new(
        http.Connection.RemoteIpAddress?.ToString(),
        http.Request.Headers.UserAgent.ToString() is { Length: > 0 } userAgent ? userAgent : null);

    public static KycUploadFile ToUpload(IFormFile file, Stream content) => new(content, file.FileName, ContentTypeOf(file), file.Length);

    /// <summary>Decided from the file name, because the browser's claim about the type is not to be trusted.</summary>
    private static string ContentTypeOf(IFormFile file) => Path.GetExtension(file.FileName).ToLowerInvariant() switch
    {
        ".pdf" => "application/pdf",
        ".png" => "image/png",
        ".jpg" or ".jpeg" => "image/jpeg",
        _ => "application/octet-stream",
    };
}
