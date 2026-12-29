using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SkillProof.Domain.Entities;

namespace SkillProof.Infrastructure.Persistence.Configurations;

internal sealed class PracticalTaskConfiguration : IEntityTypeConfiguration<PracticalTask>
{
    public void Configure(EntityTypeBuilder<PracticalTask> b)
    {
        b.ToTable("practical_tasks");
        b.Property(t => t.Title).HasMaxLength(200).IsRequired();
        b.Property(t => t.Description).HasMaxLength(8000).IsRequired();
        b.Property(t => t.Instructions).HasMaxLength(8000);
        b.HasIndex(t => new { t.Status, t.Difficulty });
        b.HasIndex(t => t.AuthorId);
        b.HasIndex(t => t.ProfessionId);
        b.HasOne(t => t.Author).WithMany().HasForeignKey(t => t.AuthorId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(t => t.Profession).WithMany().HasForeignKey(t => t.ProfessionId).OnDelete(DeleteBehavior.SetNull);
        b.ToTable(t => t.HasCheckConstraint("ck_task_duration", "\"DurationDays\" > 0"));
    }
}

internal sealed class TaskTranslationConfiguration : IEntityTypeConfiguration<TaskTranslation>
{
    public void Configure(EntityTypeBuilder<TaskTranslation> b)
    {
        b.ToTable("task_translations");
        b.HasKey(x => new { x.TaskId, x.Language });
        b.Property(x => x.Language).HasMaxLength(2);
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(8000).IsRequired();
        b.Property(x => x.Instructions).HasMaxLength(8000);
        b.Property(x => x.Criteria).HasConversion(
            v => JsonSerializer.Serialize(v, JsonSerializerOptions.Web),
            v => JsonSerializer.Deserialize<List<CriterionText>>(v, JsonSerializerOptions.Web) ?? new List<CriterionText>(),
            new ValueComparer<List<CriterionText>>((x, y) => x!.SequenceEqual(y!), v => v.Count, v => v.ToList()));
        b.HasOne(x => x.Task).WithMany(t => t.Translations).HasForeignKey(x => x.TaskId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class TaskSkillConfiguration : IEntityTypeConfiguration<TaskSkill>
{
    public void Configure(EntityTypeBuilder<TaskSkill> b)
    {
        b.ToTable("task_skills");
        b.HasKey(x => new { x.TaskId, x.SkillId });
        b.HasIndex(x => x.SkillId);
        b.HasOne(x => x.Task).WithMany(t => t.Skills).HasForeignKey(x => x.TaskId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Skill).WithMany().HasForeignKey(x => x.SkillId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class AssessmentCriterionConfiguration : IEntityTypeConfiguration<AssessmentCriterion>
{
    public void Configure(EntityTypeBuilder<AssessmentCriterion> b)
    {
        b.ToTable("assessment_criteria");
        b.Property(c => c.Name).HasMaxLength(200).IsRequired();
        b.Property(c => c.Description).HasMaxLength(2000);
        b.HasIndex(c => new { c.TaskId, c.Order });
        b.HasOne(c => c.Task).WithMany(t => t.Criteria).HasForeignKey(c => c.TaskId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(c => c.Skill).WithMany().HasForeignKey(c => c.SkillId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("ck_criterion_max_score", "\"MaxScore\" > 0"));
    }
}

internal sealed class TaskAssignmentConfiguration : IEntityTypeConfiguration<TaskAssignment>
{
    public void Configure(EntityTypeBuilder<TaskAssignment> b)
    {
        b.ToTable("task_assignments");
        b.HasIndex(a => new { a.TaskId, a.CandidateProfileId }).IsUnique();
        b.HasIndex(a => new { a.CandidateProfileId, a.Status });
        b.HasOne(a => a.Task).WithMany().HasForeignKey(a => a.TaskId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(a => a.CandidateProfile).WithMany().HasForeignKey(a => a.CandidateProfileId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class SubmissionConfiguration : IEntityTypeConfiguration<Submission>
{
    public void Configure(EntityTypeBuilder<Submission> b)
    {
        b.ToTable("submissions");
        b.Property(s => s.Content).HasMaxLength(20000);
        b.HasIndex(s => new { s.AssignmentId, s.Version }).IsUnique();
        b.HasIndex(s => new { s.Status, s.SubmittedAt });
        b.HasOne(s => s.Assignment).WithMany(a => a.Submissions).HasForeignKey(s => s.AssignmentId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class SubmissionAttachmentConfiguration : IEntityTypeConfiguration<SubmissionAttachment>
{
    public void Configure(EntityTypeBuilder<SubmissionAttachment> b)
    {
        b.ToTable("submission_attachments");
        b.Property(a => a.Url).HasMaxLength(1000);
        b.Property(a => a.FileName).HasMaxLength(255);
        b.Property(a => a.StoredName).HasMaxLength(100);
        b.Property(a => a.ContentType).HasMaxLength(150);
        b.HasIndex(a => a.SubmissionId);
        b.HasOne(a => a.Submission).WithMany(s => s.Attachments).HasForeignKey(a => a.SubmissionId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class AssessmentConfiguration : IEntityTypeConfiguration<Assessment>
{
    public void Configure(EntityTypeBuilder<Assessment> b)
    {
        b.ToTable("assessments");
        b.Property(a => a.Comment).HasMaxLength(4000);
        // Одна проверка на одну версию отправки: страховка от одновременного взятия на проверку.
        b.HasIndex(a => a.SubmissionId).IsUnique();
        b.HasIndex(a => new { a.EvaluatorId, a.Status });
        b.HasOne(a => a.Submission).WithOne(s => s.Assessment).HasForeignKey<Assessment>(a => a.SubmissionId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(a => a.Evaluator).WithMany().HasForeignKey(a => a.EvaluatorId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("ck_assessment_percent", "\"Percent\" >= 0 AND \"Percent\" <= 100"));
    }
}

internal sealed class AssessmentScoreConfiguration : IEntityTypeConfiguration<AssessmentScore>
{
    public void Configure(EntityTypeBuilder<AssessmentScore> b)
    {
        b.ToTable("assessment_scores");
        b.Property(s => s.CriterionName).HasMaxLength(200).IsRequired();
        b.Property(s => s.Comment).HasMaxLength(2000);
        b.HasIndex(s => new { s.AssessmentId, s.CriterionId }).IsUnique();
        b.HasOne(s => s.Assessment).WithMany(a => a.Scores).HasForeignKey(s => s.AssessmentId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(s => s.Criterion).WithMany().HasForeignKey(s => s.CriterionId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint("ck_assessment_score_range", "\"Score\" >= 0 AND \"Score\" <= \"MaxScore\""));
    }
}

internal sealed class AssessmentSkillScoreConfiguration : IEntityTypeConfiguration<AssessmentSkillScore>
{
    public void Configure(EntityTypeBuilder<AssessmentSkillScore> b)
    {
        b.ToTable("assessment_skill_scores");
        b.HasKey(s => new { s.AssessmentId, s.SkillId });
        b.HasIndex(s => s.SkillId);
        b.HasOne(s => s.Assessment).WithMany(a => a.SkillScores).HasForeignKey(s => s.AssessmentId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(s => s.Skill).WithMany().HasForeignKey(s => s.SkillId).OnDelete(DeleteBehavior.Restrict);
    }
}
