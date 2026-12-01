using System.Data;
using System.Diagnostics.CodeAnalysis;
using Contracts;
using Contracts.DTOs;
using Core.Departments.GetDepartments.Enums;
using Core.Departments.Interfaces;
using Core.Enums;
using Dapper;

namespace Infrastructure.Postgres.Departments.Repositories
{
    internal class DepartmentReadRepository : IDepartmentReadRepository
    {
        private readonly DapperContextFactory _contextFactory;

        public DepartmentReadRepository(DapperContextFactory contextFactory)
        {
            _contextFactory = contextFactory;
        }

        public async Task<DepartmentDto?> GetByIdAsync(Guid departmentId, CancellationToken cancellationToken)
        {
            const string sql = """
                SELECT
                    d."Id"       AS Id,
                    d.name       AS Name,
                    d.slug       AS Slug,
                    d.path       AS Path,
                    d.parent_id  AS ParentId,
                    d.created_at AS CreatedAt,
                    d.updated_at AS UpdatedAt
                FROM departments d
                WHERE d."Id" = @DepartmentId AND d.is_deleted = false
                """;

            using var connection = await _contextFactory.GetConnection(cancellationToken);

            return await connection.QuerySingleOrDefaultAsync<DepartmentDto>(
                new CommandDefinition(sql, new { DepartmentId = departmentId }, cancellationToken: cancellationToken));
        }

        [SuppressMessage(
            "Security",
            "S2077:Formatting SQL queries is security-sensitive",
            Justification = "WHERE and ORDER BY are assembled only from constant fragments chosen by enum/flags; all user values are passed as parameters.")]
        public async Task<PagedResult<DepartmentListItemDto>> GetDepartmentsAsync(string? search, DepartmentSortFields? sortFields, SortDirection sortDirection, int page, int pageSize, CancellationToken cancellationToken)
        {
            var parameters = new DynamicParameters();
            var conditions = new List<string>()
            {
                "d.is_deleted = false",
            };

            if (!string.IsNullOrWhiteSpace(search))
            {
                conditions.Add("d.name ILIKE '%' || @Search || '%'");
                parameters.Add("Search", search, DbType.String);
            }

            parameters.Add("PageSize", pageSize, DbType.Int32);
            parameters.Add("Offset", (page - 1) * pageSize, DbType.Int32);

            var whereClause = "WHERE " + string.Join(" AND ", conditions);

            var column = sortFields switch
            {
                DepartmentSortFields.Name => "d.name",
                DepartmentSortFields.Slug => "d.slug",
                DepartmentSortFields.ParentId => "d.parent_id",
                _ => "d.created_at"
            };

            var direction = sortDirection == SortDirection.Descending ? "DESC" : "ASC";

            var orderByClause = $"ORDER BY {column} {direction}, d.\"Id\"";

            var sql = $"""
                SELECT
                    d."Id"               AS Id,
                    d.name               AS Name,
                    d.slug               AS Slug,
                    d.path               AS Path,
                    d.created_at         AS CreatedAt,
                    COUNT(*) OVER()::int AS TotalCount
                FROM departments d
                {whereClause}
                {orderByClause}
                LIMIT @PageSize OFFSET @Offset
                """;

            using var connection = await _contextFactory.GetConnection(cancellationToken);

            var totalCount = 0;

            var items = await connection.QueryAsync<DepartmentListItemDto, int, DepartmentListItemDto>(
                new CommandDefinition(sql, parameters, cancellationToken: cancellationToken),
                map: (department, total) =>
                {
                    totalCount = total;
                    return department;
                },
                splitOn: "TotalCount");

            return new PagedResult<DepartmentListItemDto>(items.ToList(), totalCount, page, pageSize);
        }
    }
}
