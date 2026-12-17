using FluentValidation;
using SkillProof.Application.Common.Models;
using SkillProof.Application.Features.Search;

namespace SkillProof.Application.Features.Favorites;

public sealed record FavoriteDto(Guid CandidateProfileId, string? Note, DateTime AddedAt, CandidateSearchItemDto Candidate);
public sealed record FavoriteNoteRequest(string? Note);

public sealed class FavoriteNoteRequestValidator : AbstractValidator<FavoriteNoteRequest>
{
    public FavoriteNoteRequestValidator() => RuleFor(x => x.Note).MaximumLength(1000);
}

public interface IFavoriteService
{
    Task<PagedResult<FavoriteDto>> GetAsync(PagedQuery paging, CancellationToken ct);
    Task<FavoriteDto> AddAsync(Guid candidateProfileId, FavoriteNoteRequest request, CancellationToken ct);
    Task<FavoriteDto> UpdateNoteAsync(Guid candidateProfileId, FavoriteNoteRequest request, CancellationToken ct);
    Task RemoveAsync(Guid candidateProfileId, CancellationToken ct);
}
