namespace SkillProof.Domain.Common;

/// <summary>Базовый класс сущности: ключ и аудит-метки времени (UTC).</summary>
public abstract class BaseEntity
{
    /// <summary>Ключ генерируется EF Core при добавлении (пустое значение = «новая» сущность).</summary>
    public Guid Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
