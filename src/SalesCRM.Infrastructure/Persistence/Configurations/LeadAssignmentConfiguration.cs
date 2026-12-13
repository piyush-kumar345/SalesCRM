using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SalesCRM.Domain.Entities;

namespace SalesCRM.Infrastructure.Persistence.Configurations;

public sealed class LeadAssignmentConfiguration : IEntityTypeConfiguration<LeadAssignment>
{
    public void Configure(EntityTypeBuilder<LeadAssignment> builder)
    {
        builder.ToTable("LeadAssignments");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.Reason)
            .HasMaxLength(500);

        builder.Property(a => a.AssignedAt)
            .IsRequired();

        builder.Property(a => a.CreatedAt)
            .IsRequired();

        builder.HasIndex(a => new { a.LeadId, a.AssignedAt });
        builder.HasIndex(a => a.AssignedToUserId);
        builder.HasIndex(a => a.AssignedByUserId);
        builder.HasIndex(a => a.PreviousAgentId);

        builder.HasOne(a => a.Lead)
            .WithMany(l => l.Assignments)
            .HasForeignKey(a => a.LeadId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.PreviousAgent)
            .WithMany(u => u.PreviousAssignments)
            .HasForeignKey(a => a.PreviousAgentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.AssignedToUser)
            .WithMany(u => u.AssignmentsReceived)
            .HasForeignKey(a => a.AssignedToUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.AssignedByUser)
            .WithMany(u => u.AssignmentsMade)
            .HasForeignKey(a => a.AssignedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
