namespace Crm.SharedKernel.Files;

public sealed record StoredFileInfo(Guid Id, string FileName, string ContentType, long Size);

public sealed record StoredFileContent(StoredFileInfo Info, Stream Content);

/// <summary>
/// Keeps uploaded files. A business record stores only the file id, never a path or the bytes.
/// </summary>
public interface IFileStore
{
    Task<StoredFileInfo> SaveAsync(Stream content, string fileName, string contentType, CancellationToken cancellationToken);

    /// <summary>The file and a stream over its bytes, or null when it does not exist. The caller disposes the stream.</summary>
    Task<StoredFileContent?> OpenAsync(Guid fileId, CancellationToken cancellationToken);

    Task DeleteAsync(Guid fileId, CancellationToken cancellationToken);
}
