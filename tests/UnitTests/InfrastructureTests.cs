using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using SkillProof.Application.Common.Exceptions;
using SkillProof.Domain.Entities;
using SkillProof.Infrastructure.Services;

namespace SkillProof.UnitTests;

public sealed class LocalFileStorageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "skillproof-tests-" + Guid.NewGuid().ToString("N"));
    private readonly LocalFileStorage _storage;

    public LocalFileStorageTests() =>
        _storage = new LocalFileStorage(Options.Create(new FileStorageOptions { RootPath = _root, MaxFileSizeBytes = 1024 }));

    public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

    private static MemoryStream Bytes(params byte[] b) => new(b);

    [Fact]
    public async Task SavesValidPdf_WithServerGeneratedName()
    {
        var stored = await _storage.SaveAsync(Bytes(0x25, 0x50, 0x44, 0x46, 0x2D, 0x31), "../../etc/My Report.PDF", "text/html");

        Assert.Equal("My Report.PDF", stored.OriginalName);            // путь отброшен
        Assert.Equal("application/pdf", stored.ContentType);            // тип по расширению, а не по заголовку клиента
        Assert.Matches(@"^[0-9a-f]{32}\.pdf$", stored.StoredName);
        Assert.True(File.Exists(Path.Combine(_root, stored.StoredName)));
    }

    [Theory]
    [InlineData("virus.exe")]
    [InlineData("page.html")]
    [InlineData("script.js")]
    [InlineData("noextension")]
    public async Task RejectsDisallowedExtensions(string name) =>
        await Assert.ThrowsAsync<ValidationFailedException>(() => _storage.SaveAsync(Bytes(1, 2, 3), name, "application/octet-stream"));

    [Fact]
    public async Task RejectsContentThatDoesNotMatchExtension()
    {
        await Assert.ThrowsAsync<ValidationFailedException>(() => _storage.SaveAsync(Bytes(0x4D, 0x5A, 0x90, 0x00), "fake.png", "image/png"));
        Assert.Empty(Directory.GetFiles(_root)); // частично записанный файл удалён
    }

    [Fact]
    public async Task RejectsBinaryDisguisedAsText() =>
        await Assert.ThrowsAsync<ValidationFailedException>(() => _storage.SaveAsync(Bytes(0x41, 0x00, 0x42), "notes.txt", "text/plain"));

    [Fact]
    public async Task RejectsFilesOverSizeLimit()
    {
        var big = new MemoryStream(Enumerable.Repeat((byte)'a', 2048).ToArray());
        await Assert.ThrowsAsync<ValidationFailedException>(() => _storage.SaveAsync(big, "big.txt", "text/plain"));
        Assert.Empty(Directory.GetFiles(_root));
    }

    [Fact]
    public async Task RejectsEmptyFile() =>
        await Assert.ThrowsAsync<ValidationFailedException>(() => _storage.SaveAsync(Bytes(), "empty.txt", "text/plain"));

    [Theory]
    [InlineData("../secret.txt")]
    [InlineData("..\\secret.txt")]
    [InlineData("/etc/passwd")]
    [InlineData("abc.txt")]
    public async Task OpenAndDeleteRejectForeignNames(string name)
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _storage.OpenReadAsync(name));
        await Assert.ThrowsAsync<NotFoundException>(() => _storage.DeleteAsync(name));
    }

    [Fact]
    public async Task RoundTripAndDelete()
    {
        var stored = await _storage.SaveAsync(new MemoryStream(Encoding.UTF8.GetBytes("hello")), "a.txt", "text/plain");
        await using (var read = await _storage.OpenReadAsync(stored.StoredName))
            Assert.Equal("hello", await new StreamReader(read).ReadToEndAsync());

        await _storage.DeleteAsync(stored.StoredName);
        await Assert.ThrowsAsync<NotFoundException>(() => _storage.OpenReadAsync(stored.StoredName));
    }
}

public class TokenServiceTests
{
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow() => now; }

    [Fact]
    public void AccessTokenContainsSubjectRolesAndExpiry()
    {
        var now = new DateTimeOffset(2026, 3, 1, 10, 0, 0, TimeSpan.Zero);
        var options = Options.Create(new JwtOptions { SigningKey = new string('k', 40), AccessTokenMinutes = 15 });
        var service = new TokenService(options, new FixedClock(now));
        var user = new ApplicationUser { Id = Guid.NewGuid(), Email = "u@test.com", FirstName = "A", LastName = "B" };

        var token = service.CreateAccessToken(user, ["Candidate", "Admin"]);
        var jwt = new JsonWebToken(token.Token);

        Assert.Equal(now.UtcDateTime.AddMinutes(15), token.ExpiresAt);
        Assert.Equal(user.Id.ToString(), jwt.Subject);
        Assert.Equal(["Admin", "Candidate"], jwt.Claims.Where(c => c.Type == "role").Select(c => c.Value).Order());
        Assert.Equal("SkillProof", jwt.Issuer);
    }

    [Fact]
    public void RefreshTokensAreRandomAndLong()
    {
        var service = new TokenService(Options.Create(new JwtOptions { SigningKey = new string('k', 40) }), TimeProvider.System);
        var tokens = Enumerable.Range(0, 50).Select(_ => service.GenerateRefreshToken()).ToList();
        Assert.Equal(50, tokens.Distinct().Count());
        Assert.All(tokens, t => Assert.True(t.Length >= 80));
    }
}
