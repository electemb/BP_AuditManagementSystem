using System.Security.Cryptography;
using Crm.Infrastructure.Common.Persistence;
using Crm.SharedKernel.Files;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Crm.Infrastructure.Common.Files;

/// <summary>The register entry for one stored file.</summary>
public sealed class StoredFile
{
    private StoredFile()
    {
    }

    public Guid Id { get; private set; }

    public string StorageKey { get; private set; } = string.Empty;

    public string FileName { get; private set; } = string.Empty;

    public string ContentType { get; private set; } = string.Empty;

    public long Size { get; private set; }

    public string Sha256 { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public static StoredFile Create(Guid id, string storageKey, string fileName, string contentType, long size, string sha256, DateTimeOffset now) =>
        new() { Id = id, StorageKey = storageKey, FileName = fileName, ContentType = contentType, Size = size, Sha256 = sha256, CreatedAt = now };

    public StoredFileInfo ToInfo() => new(Id, FileName, ContentType, Size);
}

public sealed class FileStorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>Folder the files are written to. Relative paths start at the application's content root.</summary>
    public string LocalRoot { get; init; } = "App_Data/files";
}

/// <summary>
/// Stores files on the server's disk, under a name that reveals nothing about the upload.
/// Production swaps this for object storage behind the same interface.
/// </summary>
internal sealed class LocalFileStore(SharedDbContext db, IOptions<FileStorageOptions> options, TimeProvider clock) : IFileStore
{
    private string Root => Path.GetFullPath(options.Value.LocalRoot);

    public async Task<StoredFileInfo> SaveAsync(Stream content, string fileName, string contentType, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var id = Guid.CreateVersion7(now);
        var key = Path.Combine(now.ToString("yyyy-MM"), id.ToString("N"));
        var path = Path.Combine(Root, key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long size = 0;
        await using (var target = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            var buffer = new byte[81920];
            int read;
            while ((read = await content.ReadAsync(buffer, cancellationToken)) > 0)
            {
                hash.AppendData(buffer, 0, read);
                await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                size += read;
            }
        }

        var file = StoredFile.Create(
            id, key, Path.GetFileName(fileName), contentType, size, Convert.ToHexStringLower(hash.GetHashAndReset()), now);
        db.StoredFiles.Add(file);
        await db.SaveChangesAsync(cancellationToken);
        return file.ToInfo();
    }

    public async Task<StoredFileContent?> OpenAsync(Guid fileId, CancellationToken cancellationToken)
    {
        var file = await db.StoredFiles.AsNoTracking().SingleOrDefaultAsync(f => f.Id == fileId, cancellationToken);
        var path = file is null ? null : Path.Combine(Root, file.StorageKey);
        return file is null || !File.Exists(path)
            ? null
            : new StoredFileContent(file.ToInfo(), new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true));
    }

    public async Task DeleteAsync(Guid fileId, CancellationToken cancellationToken)
    {
        var file = await db.StoredFiles.SingleOrDefaultAsync(f => f.Id == fileId, cancellationToken);
        if (file is null)
        {
            return;
        }

        db.StoredFiles.Remove(file);
        await db.SaveChangesAsync(cancellationToken);
        File.Delete(Path.Combine(Root, file.StorageKey));
    }
}
