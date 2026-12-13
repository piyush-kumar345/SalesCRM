using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SalesCRM.Domain.Entities;

namespace SalesCRM.Infrastructure.Persistence.Configurations;

public sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customers");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.FullName)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(c => c.Email)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(c => c.Phone)
            .HasMaxLength(30);

        builder.Property(c => c.CompanyName)
            .HasMaxLength(200);

        builder.Property(c => c.Address)
            .HasMaxLength(500);

        builder.Property(c => c.CreatedAt)
            .IsRequired();

        builder.HasIndex(c => c.Email)
            .IsUnique();

        builder.HasIndex(c => c.AssignedAgentId);

        // Enforce 1-to-0..1 conversion from a Lead without blocking multiple direct Customers (LeadId = NULL).
        builder.HasIndex(c => c.LeadId)
            .IsUnique()
            .HasFilter("[LeadId] IS NOT NULL");

        builder.HasOne(c => c.OriginLead)
            .WithOne(l => l.ConvertedCustomer)
            .HasForeignKey<Customer>(c => c.LeadId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(c => c.AssignedAgent)
            .WithMany(u => u.AssignedCustomers)
            .HasForeignKey(c => c.AssignedAgentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
