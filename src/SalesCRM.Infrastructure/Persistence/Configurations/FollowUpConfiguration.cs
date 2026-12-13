using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SalesCRM.Domain.Entities;

namespace SalesCRM.Infrastructure.Persistence.Configurations;

public sealed class FollowUpConfiguration : IEntityTypeConfiguration<FollowUp>
{
    public void Configure(EntityTypeBuilder<FollowUp> builder)
    {
        builder.ToTable("FollowUps");

        builder.HasKey(f => f.Id);

        builder.Property(f => f.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(f => f.Description)
            .HasMaxLength(2000);

        builder.Property(f => f.Type)
            .IsRequired();

        builder.Property(f => f.Status)
            .IsRequired();

        builder.Property(f => f.ScheduledAt)
            .IsRequired();

        builder.Property(f => f.OutcomeNotes)
            .HasMaxLength(2000);

        builder.Property(f => f.CreatedAt)
            .IsRequired();

        builder.HasIndex(f => new { f.AssignedAgentId, f.ScheduledAt });
        builder.HasIndex(f => new { f.LeadId, f.Status });
        builder.HasIndex(f => f.Status);

        builder.HasOne(f => f.Lead)
            .WithMany(l => l.FollowUps)
            .HasForeignKey(f => f.LeadId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(f => f.AssignedAgent)
            .WithMany(u => u.AssignedFollowUps)
            .HasForeignKey(f => f.AssignedAgentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
