using Domain.Entities;
using Domain.Entities.AssociativeEntities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Postgres.Configurations
{
    internal sealed class DepartmentLocationsConfiguration : IEntityTypeConfiguration<DepartmentLocation>
    {
        public void Configure(EntityTypeBuilder<DepartmentLocation> builder)
        {
            builder.ToTable("department_locations");

            builder.HasKey(p => p.Id).HasName("pk_department_location");

            builder.Property(p => p.DepartmentId)
                .IsRequired()
                .HasColumnName("department_id");

            builder.Property(p => p.LocationId)
                .IsRequired()
                .HasColumnName("location_id");

            builder.Property(p => p.IsPrimary)
                .IsRequired()
                .HasColumnName("is_primary");

            builder.HasOne<Department>()
                .WithMany()
                .HasForeignKey(p => p.DepartmentId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_department_location_department");
                
            builder.HasOne<Location>()
                .WithMany()
                .HasForeignKey(p => p.LocationId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("fk_department_location_location");

            builder.Property(p => p.IsDeleted)
                .IsRequired()
                .HasDefaultValue(false)
                .HasColumnName("is_deleted");

            builder.Property(p => p.DeletedAt)
                .IsRequired(false)
                .HasColumnName("deleted_at");

            builder.HasQueryFilter(p => !p.IsDeleted);

            builder.HasIndex(p => new { p.DepartmentId, p.LocationId })
                .IsUnique()
                .HasFilter("is_deleted = false")
                .HasDatabaseName("ux_department_location_department_location");

            builder.HasIndex(p => p.DepartmentId)
                .IsUnique()
                .HasFilter("is_primary = true AND is_deleted = false")
                .HasDatabaseName("ux_department_location_primary");

            // Подсчёт активных подразделений по локации (топ и список локаций) — Index Only Scan.
            // Индекс по FK location_id (IX_department_locations_location_id) остаётся: он нужен для проверок FK
            // при физическом удалении локации, а там участвуют и soft-deleted строки.
            // Объявлен явно: иначе EF посчитает FK покрытым частичным индексом ниже и удалит этот.
            builder.HasIndex(p => p.LocationId);

            builder.HasIndex(p => p.LocationId, "ix_department_locations_location_active")
                .HasFilter("is_deleted = false");
        }
    }
}
