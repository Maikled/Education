using Contracts;
using Contracts.DTOs;
using Core.Departments.GetDepartments.Enums;
using Core.Departments.Interfaces;
using Core.Enums;
using Dapper;
using System.Data;
using System.Diagnostics.CodeAnalysis;

namespace Infrastructure.Postgres.Departments.Repositories
{
    internal class DepartmentReadRepository : IDepartmentReadRepository
    {
        private readonly DapperContextFactory _contextFactory;

        // Общая проекция узла дерева. hasChildren/childrenCount считаются в том же запросе
        // через LATERAL-подзапрос, поэтому на список узлов уходит ровно один SQL-запрос (без N+1).
        private const string TREE_ITEM_COLUMNS = """
                    d."Id"              AS "Id",
                    d.name              AS "Name",
                    d.slug              AS "Slug",
                    d.path::text        AS "Path",
                    d.parent_id         AS "ParentId",
                    d.depth             AS "Depth",
                    c.children_count > 0 AS "HasChildren",
                    c.children_count    AS "ChildrenCount"
            """;

        private const string CHILDREN_COUNT_JOIN = """
                LEFT JOIN LATERAL (
                    SELECT COUNT(*)::int AS children_count
                    FROM departments child
                    WHERE child.parent_id = d."Id" AND child.is_deleted = false
                ) c ON true
            """;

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
                    d.path::text AS Path,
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
                parameters.Add("Search", EscapeLikePattern(search), DbType.String);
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
                    d.path::text         AS Path,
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

        public async Task<IEnumerable<DepartmentTreeItemDto>> GetDepartmentsRootTreeAsync(CancellationToken cancellationToken)
        {
            const string sql = $"""
                SELECT
                {TREE_ITEM_COLUMNS}
                FROM departments d
                {CHILDREN_COUNT_JOIN}
                WHERE d.depth = 0 AND d.is_deleted = false
                ORDER BY d.name;
                """;

            using var connection = await _contextFactory.GetConnection(cancellationToken);

            return await connection.QueryAsync<DepartmentTreeItemDto>(
                new CommandDefinition(sql, cancellationToken: cancellationToken));
        }

        public async Task<IEnumerable<DepartmentTreeItemDto>> GetDepartmentChildrenAsync(Guid departmentId, CancellationToken cancellationToken)
        {
            // Прямые дети: потомки по ltree ровно на один уровень глубже родителя
            const string sql = $"""
                SELECT
                {TREE_ITEM_COLUMNS}
                FROM departments p
                JOIN departments d
                    ON d.path <@ p.path
                   AND d.depth = p.depth + 1
                   AND d.is_deleted = false
                {CHILDREN_COUNT_JOIN}
                WHERE p."Id" = @DepartmentId AND p.is_deleted = false
                ORDER BY d.name;
                """;

            using var connection = await _contextFactory.GetConnection(cancellationToken);

            return await connection.QueryAsync<DepartmentTreeItemDto>(
                new CommandDefinition(sql, new { DepartmentId = departmentId }, cancellationToken: cancellationToken));
        }

        public async Task<IEnumerable<DepartmentTreeItemDto>> GetDepartmentAncestorsAsync(Guid departmentId, CancellationToken cancellationToken)
        {
            // Предки от корня до прямого родителя, сам узел не включается
            const string sql = $"""
                SELECT
                {TREE_ITEM_COLUMNS}
                FROM departments n
                JOIN departments d
                    ON d.path @> n.path
                   AND d.path <> n.path
                   AND d.is_deleted = false
                {CHILDREN_COUNT_JOIN}
                WHERE n."Id" = @DepartmentId AND n.is_deleted = false
                ORDER BY d.depth;
                """;

            using var connection = await _contextFactory.GetConnection(cancellationToken);

            return await connection.QueryAsync<DepartmentTreeItemDto>(
                new CommandDefinition(sql, new { DepartmentId = departmentId }, cancellationToken: cancellationToken));
        }

        public async Task<IReadOnlyList<DepartmentSearchItemDto>> GetDepartmentsTreeBySearchAsync(string search, int limit, CancellationToken cancellationToken)
        {
            // Один запрос: найденные узлы + вся их цепочка (сам узел и предки) через ltree.
            // Строки группируются по MatchId в памяти; узел с d.Id = MatchId — само совпадение.
            const string sql = $"""
                WITH matched AS (
                    SELECT m."Id", m.name, m.path
                    FROM departments m
                    WHERE m.is_deleted = false
                      AND m.name ILIKE '%' || @Search || '%'
                    ORDER BY m.name, m."Id"
                    LIMIT @Limit
                )
                SELECT
                    m."Id" AS "MatchId",
                {TREE_ITEM_COLUMNS}
                FROM matched m
                JOIN departments d
                    ON d.path @> m.path
                   AND d.is_deleted = false
                {CHILDREN_COUNT_JOIN}
                ORDER BY m.name, m."Id", d.depth;
                """;

            using var connection = await _contextFactory.GetConnection(cancellationToken);

            // Multi-mapping: колонка MatchId читается как Guid, остальные (начиная с "Id") — в DepartmentTreeItemDto
            var rows = await connection.QueryAsync<Guid, DepartmentTreeItemDto, (Guid MatchId, DepartmentTreeItemDto Node)>(
                new CommandDefinition(sql, new { Search = EscapeLikePattern(search), Limit = limit }, cancellationToken: cancellationToken),
                (matchId, node) => (matchId, node),
                splitOn: "Id");

            return rows
                .GroupBy(r => r.MatchId, r => r.Node)
                .Select(group =>
                {
                    var department = group.Single(d => d.Id == group.Key);
                    var ancestors = group.Where(d => d.Id != group.Key).ToList();

                    return new DepartmentSearchItemDto(department, ancestors);
                })
                .ToList();
        }

        private static string EscapeLikePattern(string value)
        {
            return value
                .Replace(@"\", @"\\", StringComparison.Ordinal)
                .Replace("%", @"\%", StringComparison.Ordinal)
                .Replace("_", @"\_", StringComparison.Ordinal);
        }
    }
}
