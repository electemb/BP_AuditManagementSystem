using Crm.SharedKernel.Results;

namespace Crm.Scheduling.Application;

/// <summary>A file that arrived with a request.</summary>
public sealed record UploadFile(Stream Content, string FileName, string ContentType, long Size);

internal static class UploadRules
{
    public const long MaxFileBytes = 10 * 1024 * 1024;
    private static readonly string[] AllowedExtensions = [".pdf", ".jpg", ".jpeg", ".png"];

    /// <returns>What is wrong with the file, or null when it can be stored.</returns>
    public static Error? Check(UploadFile file, string field)
    {
        if (file.Size is 0 or > MaxFileBytes)
        {
            return SchedulingErrors.Field("files.size", field, "The file must be 10 MB or smaller, and not empty.");
        }

        return AllowedExtensions.Contains(Path.GetExtension(file.FileName).ToLowerInvariant())
            ? null
            : SchedulingErrors.Field("files.type", field, "Upload a PDF, JPG or PNG file.");
    }
}
