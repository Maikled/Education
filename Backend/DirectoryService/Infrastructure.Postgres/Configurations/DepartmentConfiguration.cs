using Domain.Entities;
using Domain.Entities.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Postgres.Configurations
{
    internal sealed class DepartmentConfiguration : IEntityTypeConfiguration<Department>
    {
        public void Configure(EntityTypeBuilder<Department> builder)
        {
            builder.ToTable("departments");

            builder.HasKey(p => p.Id)
                .HasName("pk_department");

            builder.Property(p => p.ParentId)
                .IsRequired(false)
                .HasColumnName("parent_id");

            builder.HasOne<Department>()
                .WithMany()
                .IsRequired(false)
                .HasForeignKey(p => p.ParentId)
                .OnDelete(DeleteBehavior.SetNull)
                .HasConstraintName("fk_department_parent");

            builder.Property(p => p.Name)
                .HasConversion(p => p.Value, value => Name.Create(value).Value)
                .IsRequired()
                .HasMaxLength(Name.MAX_LENGTH)
                .HasColumnName("name");

            builder.Property(p => p.Slug)
                .HasConversion(p => p.Value, value => Slug.Create(value).Value)
                .IsRequired()
                .HasMaxLength(Slug.MAX_LENGTH)
                .HasColumnName("slug");

            builder.Property(p => p.Path)
                .HasColumnType("ltree")
                .HasConversion(p => p.Value, value => DepartmentPath.FromValue(value).Value)
                .IsRequired()
                .HasColumnName("path");

            builder.Property(p => p.Depth)
                .IsRequired()
                .HasColumnName("depth");

            builder.Property(p => p.CreatedAt)
                .IsRequired()
                .HasColumnName("created_at");

            builder.Property(p => p.UpdatedAt)
                .IsRequired(false)
                .HasColumnName("updated_at");

            builder.Property(p => p.IsDeleted)
                .IsRequired()
                .HasDefaultValue(false)
                .HasColumnName("is_deleted");

            builder.Property(p => p.DeletedAt)
                .IsRequired(false)
                .HasColumnName("deleted_at");

            builder.HasQueryFilter(p => !p.IsDeleted);

            builder.HasIndex(p => p.Name)
                .IsUnique()
                .HasFilter("is_deleted = false");

            builder.HasIndex(p => p.Path)
                .HasMethod("gist")
                .HasDatabaseName("ix_departments_path");

            builder.HasIndex(p => p.ParentId)
                .HasDatabaseName("ix_departments_parent_id");

            builder.HasIndex(p => p.Name, "ix_departments_name_trgm")
                .HasMethod("gin")
                .HasOperators("gin_trgm_ops");

            builder.HasIndex(p => p.Slug)
                .HasDatabaseName("ix_departments_slug")
                .IsUnique()
                .HasFilter("is_deleted = false");
        }
    }
}
