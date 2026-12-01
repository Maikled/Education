using Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infrastructure.Postgres.Cleanup
{
    internal partial class SoftDeleteCleaner
    {
        private readonly AppDbContext _dbContext;
        private readonly IOptions<SoftDeleteCleanupOptions> _options;
        private readonly ILogger<SoftDeleteCleaner> _logger;

        public SoftDeleteCleaner(AppDbContext dbContext, IOptions<SoftDeleteCleanupOptions> options, ILogger<SoftDeleteCleaner> logger)
        {
            _dbContext = dbContext;
            _options = options;
            _logger = logger;
        }

        public async Task CleanupAsync(CancellationToken cancellationToken)
        {
            var threshold = DateTime.UtcNow - _options.Value.RetentionPeriod;

            await DeleteExpiredAsync(_dbContext.DepartmentLocations, threshold, "department_locations", cancellationToken);
            await DeleteExpiredAsync(_dbContext.DepartmentPositions, threshold, "department_positions", cancellationToken);
            await DeleteExpiredAsync(_dbContext.Locations, threshold, "locations", cancellationToken);
            await DeleteExpiredAsync(_dbContext.Positions, threshold, "positions", cancellationToken);
            await DeleteExpiredAsync(_dbContext.Departments, threshold, "departments", cancellationToken);
        }

        private async Task DeleteExpiredAsync<T>(DbSet<T> set, DateTime threshold, string table, CancellationToken cancellationToken) where T : class, ISoftDeletable
        {
            await DeleteInBatchesAsync(set.IgnoreQueryFilters().Where(e => e.IsDeleted && e.DeletedAt < threshold), table, cancellationToken);
        }

        private async Task DeleteInBatchesAsync<T>(IQueryable<T> query, string table, CancellationToken cancellationToken)
        {
            int total = 0, deleted;
            do
            {
                // DELETE ... WHERE id IN (SELECT ... LIMIT n): короткие транзакции, без долгих блокировок
                deleted = await query.Take(_options.Value.BatchSize).ExecuteDeleteAsync(cancellationToken);
                total += deleted;
            }
            while (deleted == _options.Value.BatchSize);

            if (total > 0)
                LogPurged(total, table);
        }

        [LoggerMessage(Level = LogLevel.Information, Message = "Purged {Count} soft-deleted rows from {Table}")]
        private partial void LogPurged(int count, string table);
    }
}
