using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class AddDepartmentTree : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:ltree", ",,");

            // Старый формат пути "root/child" -> формат ltree "root.child", затем смена типа колонки
            migrationBuilder.Sql("""
                UPDATE departments SET path = replace(path, '/', '.');

                ALTER TABLE departments
                    ALTER COLUMN path TYPE ltree USING path::ltree;
                """);

            migrationBuilder.AddColumn<int>(
                name: "depth",
                table: "departments",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Backfill: корень имеет глубину 0, поэтому depth = nlevel(path) - 1
            migrationBuilder.Sql("UPDATE departments SET depth = nlevel(path) - 1;");

            migrationBuilder.CreateIndex(
                name: "ix_departments_path",
                table: "departments",
                column: "path",
                filter: "is_deleted = false")
                .Annotation("Npgsql:IndexMethod", "gist");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_departments_path",
                table: "departments");

            migrationBuilder.DropColumn(
                name: "depth",
                table: "departments");

            migrationBuilder.Sql("""
                ALTER TABLE departments
                    ALTER COLUMN path TYPE text USING replace(path::text, '.', '/');
                """);

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:ltree", ",,");
        }
    }
}
