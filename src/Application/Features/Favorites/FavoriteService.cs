using Microsoft.EntityFrameworkCore;
using SkillProof.Application.Abstractions;
using SkillProof.Application.Common.Exceptions;
using SkillProof.Application.Common.Models;
using SkillProof.Application.Features.Search;
using SkillProof.Domain.Entities;
using SkillProof.Domain.Enums;

namespace SkillProof.Application.Features.Favorites;

internal sealed record FavoriteRow(string? Note, DateTime AddedAt, CandidateCardRow Card);

internal sealed class FavoriteService(IAppDbContext db, ICurrentUser currentUser) : IFavoriteService
{
    public async Task<PagedResult<FavoriteDto>> GetAsync(PagedQuery paging, CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId();
        // Кандидаты, закрывшие профиль после добавления в избранное, из списка скрываются.
        var page = await db.FavoriteCandidates.AsNoTracking()
            .Where(f => f.EmployerUserId == userId && f.CandidateProfile.Visibility != ProfileVisibility.Private && f.CandidateProfile.User.IsActive)
            .OrderByDescending(f => f.CreatedAt)
            .Select(f => new FavoriteRow(f.Note, f.CreatedAt, new CandidateCardRow(
                f.CandidateProfile.Id, f.CandidateProfile.User.FirstName + " " + f.CandidateProfile.User.LastName,
                f.CandidateProfile.Headline, f.CandidateProfile.Profession != null ? f.CandidateProfile.Profession.Name : null,
                f.CandidateProfile.Country, f.CandidateProfile.City, f.CandidateProfile.EducationLevel,
                f.CandidateProfile.ExperienceYears, f.CandidateProfile.OpenToWork, f.CandidateProfile.VerifiedScore,
                f.CandidateProfile.VerifiedSkillsCount, true)))
            .ToPagedAsync(paging, ct);

        var top = await CandidateCards.TopSkillsAsync(db, page.Items.Select(i => i.Card.ProfileId), ct);
        var items = page.Items.Select(r => new FavoriteDto(r.Card.ProfileId, r.Note, r.AddedAt, CandidateCards.ToItem(r.Card, top))).ToList();
        return new PagedResult<FavoriteDto>(items, page.Page, page.PageSize, page.TotalCount);
    }

    public async Task<FavoriteDto> AddAsync(Guid candidateProfileId, FavoriteNoteRequest r, CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId();
        var visible = await db.CandidateProfiles.AnyAsync(p => p.Id == candidateProfileId
            && p.Visibility != ProfileVisibility.Private && p.User.IsActive, ct);
        if (!visible) throw new NotFoundException("Candidate", candidateProfileId);
        if (await db.FavoriteCandidates.AnyAsync(f => f.EmployerUserId == userId && f.CandidateProfileId == candidateProfileId, ct))
            throw new ConflictException("The candidate is already in your favorites.");

        db.FavoriteCandidates.Add(new FavoriteCandidate { EmployerUserId = userId, CandidateProfileId = candidateProfileId, Note = r.Note?.Trim() });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { throw new ConflictException("The candidate is already in your favorites."); }
        return await LoadAsync(userId, candidateProfileId, ct);
    }

    public async Task<FavoriteDto> UpdateNoteAsync(Guid candidateProfileId, FavoriteNoteRequest r, CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId();
        var fav = await db.FavoriteCandidates.FirstOrDefaultAsync(f => f.EmployerUserId == userId && f.CandidateProfileId == candidateProfileId, ct)
                  ?? throw new NotFoundException("Favorite", candidateProfileId);
        fav.Note = r.Note?.Trim();
        await db.SaveChangesAsync(ct);
        return await LoadAsync(userId, candidateProfileId, ct);
    }

    public async Task RemoveAsync(Guid candidateProfileId, CancellationToken ct)
    {
        var userId = currentUser.RequiredUserId();
        var fav = await db.FavoriteCandidates.FirstOrDefaultAsync(f => f.EmployerUserId == userId && f.CandidateProfileId == candidateProfileId, ct)
                  ?? throw new NotFoundException("Favorite", candidateProfileId);
        db.FavoriteCandidates.Remove(fav);
        await db.SaveChangesAsync(ct);
    }

    private async Task<FavoriteDto> LoadAsync(Guid userId, Guid candidateProfileId, CancellationToken ct)
    {
        var page = await GetAsync(new PagedQuery { PageSize = PagedQuery.MaxPageSize }, ct);
        return page.Items.FirstOrDefault(f => f.CandidateProfileId == candidateProfileId)
               ?? throw new NotFoundException("Favorite", candidateProfileId);
    }
}
