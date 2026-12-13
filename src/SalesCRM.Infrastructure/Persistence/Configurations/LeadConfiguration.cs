using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SalesCRM.Domain.Entities;

namespace SalesCRM.Infrastructure.Persistence.Configurations;

public sealed class LeadConfiguration : IEntityTypeConfiguration<Lead>
{
    public void Configure(EntityTypeBuilder<Lead> builder)
    {
        builder.ToTable("Leads");

        builder.HasKey(l => l.Id);

        builder.Property(l => l.FirstName)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(l => l.LastName)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(l => l.Email)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(l => l.Phone)
            .HasMaxLength(30);

        builder.Property(l => l.CompanyName)
            .HasMaxLength(200);

        builder.Property(l => l.JobTitle)
            .HasMaxLength(150);

        builder.Property(l => l.Source)
            .IsRequired();

        builder.Property(l => l.Status)
            .IsRequired();

        builder.Property(l => l.EstimatedValue)
            .HasPrecision(18, 2);

        builder.Property(l => l.Notes)
            .HasMaxLength(2000);

        builder.Property(l => l.IsConverted)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(l => l.CreatedAt)
            .IsRequired();

        builder.HasIndex(l => l.Email);
        builder.HasIndex(l => l.Status);
        builder.HasIndex(l => l.AssignedAgentId);
        builder.HasIndex(l => new { l.AssignedAgentId, l.Status });

        builder.HasOne(l => l.AssignedAgent)
            .WithMany(u => u.AssignedLeads)
            .HasForeignKey(l => l.AssignedAgentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
