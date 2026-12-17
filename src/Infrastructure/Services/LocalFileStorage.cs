using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Common.Exceptions;

namespace SkillProof.Infrastructure.Services;

/// <summary>
/// Безопасное локальное хранилище: белый список расширений, лимит размера, проверка сигнатуры (magic bytes),
/// серверное имя файла (GUID), защита от path traversal. Тип содержимого определяется по расширению, а не по заголовку клиента.
/// </summary>
internal sealed partial class LocalFileStorage : IFileStorage
{
    private static readonly Dictionary<string, (string ContentType, byte[][] Signatures)> Allowed = new()
    {
        [".pdf"] = ("application/pdf", [[0x25, 0x50, 0x44, 0x46]]),
        [".png"] = ("image/png", [[0x89, 0x50, 0x4E, 0x47]]),
        [".jpg"] = ("image/jpeg", [[0xFF, 0xD8, 0xFF]]),
        [".jpeg"] = ("image/jpeg", [[0xFF, 0xD8, 0xFF]]),
        [".gif"] = ("image/gif", [[0x47, 0x49, 0x46, 0x38]]),
        [".zip"] = ("application/zip", [[0x50, 0x4B, 0x03, 0x04]]),
        [".docx"] = ("application/vnd.openxmlformats-officedocument.wordprocessingml.document", [[0x50, 0x4B, 0x03, 0x04]]),
        [".xlsx"] = ("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", [[0x50, 0x4B, 0x03, 0x04]]),
        [".txt"] = ("text/plain", []),
        [".md"] = ("text/markdown", []),
        [".json"] = ("application/json", []),
        [".csv"] = ("text/csv", [])
    };

    private readonly string _root;
    private readonly long _maxSize;

    public LocalFileStorage(IOptions<FileStorageOptions> options)
    {
        _root = Path.GetFullPath(options.Value.RootPath);
        _maxSize = options.Value.MaxFileSizeBytes;
        Directory.CreateDirectory(_root);
    }

    public async Task<StoredFile> SaveAsync(Stream content, string originalFileName, string declaredContentType, CancellationToken ct = default)
    {
        var cleanName = SanitizeName(originalFileName);
        var ext = Path.GetExtension(cleanName).ToLowerInvariant();
        if (!Allowed.TryGetValue(ext, out var rule))
            throw new ValidationFailedException("file", $"File type '{ext}' is not allowed. Allowed: {string.Join(", ", Allowed.Keys)}.");

        var storedName = $"{Guid.NewGuid():N}{ext}";
        var path = Path.Combine(_root, storedName);
        long total = 0;
        var buffer = new byte[81920];
        var head = new List<byte>(4096);

        try
        {
            await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            int read;
            while ((read = await content.ReadAsync(buffer, ct)) > 0)
            {
                total += read;
                if (total > _maxSize)
                    throw new ValidationFailedException("file", $"File is too large. Maximum size is {_maxSize / 1024 / 1024} MB.");
                if (head.Count < 4096) head.AddRange(buffer.Take(Math.Min(read, 4096 - head.Count)));
                await output.WriteAsync(buffer.AsMemory(0, read), ct);
            }

            if (total == 0) throw new ValidationFailedException("file", "File is empty.");
            if (!MatchesContent(head, rule.Signatures))
                throw new ValidationFailedException("file", "File content does not match its extension.");
        }
        catch
        {
            if (File.Exists(path)) File.Delete(path);
            throw;
        }

        return new StoredFile(storedName, cleanName, rule.ContentType, total);
    }

    public Task<Stream> OpenReadAsync(string storedName, CancellationToken ct = default)
    {
        var path = ResolvePath(storedName);
        if (!File.Exists(path)) throw new NotFoundException("File was not found.");
        return Task.FromResult<Stream>(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true));
    }

    public Task DeleteAsync(string storedName, CancellationToken ct = default)
    {
        var path = ResolvePath(storedName);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }

    private string ResolvePath(string storedName)
    {
        if (!StoredNameRegex().IsMatch(storedName)) throw new NotFoundException("File was not found.");
        var full = Path.GetFullPath(Path.Combine(_root, storedName));
        if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal)) throw new NotFoundException("File was not found.");
        return full;
    }

    private static bool MatchesContent(List<byte> head, byte[][] signatures)
    {
        if (signatures.Length > 0)
            return signatures.Any(sig => head.Count >= sig.Length && head.Take(sig.Length).SequenceEqual(sig));
        return !head.Contains(0); // текстовые форматы не должны содержать нулевых байтов
    }

    private static string SanitizeName(string name)
    {
        var fileName = Path.GetFileName(name.Replace('\\', '/'));
        fileName = new string(fileName.Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (fileName.Length is 0 or > 255 || fileName.StartsWith('.'))
            throw new ValidationFailedException("file", "Invalid file name.");
        return fileName;
    }

    [GeneratedRegex(@"^[0-9a-f]{32}\.[a-z0-9]{2,5}$")]
    private static partial Regex StoredNameRegex();
}
