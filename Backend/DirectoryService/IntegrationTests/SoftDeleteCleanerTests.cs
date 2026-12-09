using Infrastructure.Postgres;
using Infrastructure.Postgres.Cleanup;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace IntegrationTests
{
    /// <summary>
    /// Физическое удаление записей, помеченных как удалённые дольше RetentionPeriod.
    /// </summary>
    [Collection(IntegrationTestsCollection.Name)]
    public class SoftDeleteCleanerTests : SoftDeleteTestsBase
    {
        private static readonly TimeSpan RetentionPeriod = TimeSpan.FromDays(30);
        private static readonly TimeSpan Expired = RetentionPeriod + TimeSpan.FromDays(1);
        private static readonly TimeSpan NotExpired = RetentionPeriod - TimeSpan.FromDays(1);

        public SoftDeleteCleanerTests(TestsFactory testsFactory) : base(testsFactory)
        {
        }

        [Fact]
        public async Task Cleaner_should_be_resolved_from_di_with_options_from_configuration()
        {
            await using var scope = TestsFactory.Services.CreateAsyncScope();

            var cleaner = scope.ServiceProvider.GetService<SoftDeleteCleaner>();
            var options = scope.ServiceProvider.GetRequiredService<IOptions<SoftDeleteCleanupOptions>>().Value;

            Assert.NotNull(cleaner);
            Assert.False(options.Enabled); // выключено в TestsFactory
            Assert.Equal(TimeSpan.FromDays(30), options.RetentionPeriod);
            Assert.Equal(500, options.BatchSize);
        }

        [Fact]
        public async Task CleanupAsync_should_purge_only_records_deleted_longer_than_retention_period()
        {
            var expiredId = await CreateLocationAsync("Expired office");
            var recentId = await CreateLocationAsync("Recent office");
            var activeId = await CreateLocationAsync("Active office");
            AssertSuccess(await DeleteAsync<object>($"/locations/{expiredId}"));
            AssertSuccess(await DeleteAsync<object>($"/locations/{recentId}"));
            await BackdateDeletionAsync(Expired, [expiredId]);
            await BackdateDeletionAsync(NotExpired, [recentId]);

            await RunCleanupAsync();

            var remaining = await WithDbContextAsync(db => db.Locations.IgnoreQueryFilters()
                .Select(p => p.Id).ToListAsync(CancellationToken.None));

            Assert.DoesNotContain(expiredId, remaining);
            Assert.Contains(recentId, remaining);
            Assert.Contains(activeId, remaining);
        }

        [Fact]
        public async Task CleanupAsync_should_not_purge_just_deleted_records()
        {
            var locationId = await CreateLocationAsync("Office");
            AssertSuccess(await DeleteAsync<object>($"/locations/{locationId}"));

            await RunCleanupAsync();

            var location = await WithDbContextAsync(db => db.Locations.IgnoreQueryFilters().AsNoTracking()
                .SingleOrDefaultAsync(p => p.Id == locationId, CancellationToken.None));
            Assert.NotNull(location);
            Assert.True(location.IsDeleted);
        }

        [Fact]
        public async Task CleanupAsync_should_purge_expired_records_of_all_soft_deletable_entities()
        {
            var locationId = await CreateLocationAsync("Office");
            var positionId = await CreatePositionAsync("Manager");
            var departmentId = await CreateDepartmentAsync("Sales", "sales", null, [new(locationId, true)]);
            await AttachPositionAsync(departmentId, positionId);

            // Подразделение удаляется вместе со связями, после этого локацию и позицию можно удалить
            AssertSuccess(await DeleteAsync<object>($"/departments/{departmentId}"));
            AssertSuccess(await DeleteAsync<object>($"/locations/{locationId}"));
            AssertSuccess(await DeleteAsync<object>($"/positions/{positionId}"));
            await BackdateDeletionAsync(Expired, [departmentId, locationId, positionId]);

            // Связи удаляются раньше родителей, иначе FK с Restrict не дал бы удалить подразделение
            await RunCleanupAsync();

            await WithDbContextAsync(async db =>
            {
                Assert.False(await db.Departments.IgnoreQueryFilters().AnyAsync(CancellationToken.None));
                Assert.False(await db.Locations.IgnoreQueryFilters().AnyAsync(CancellationToken.None));
                Assert.False(await db.Positions.IgnoreQueryFilters().AnyAsync(CancellationToken.None));
                Assert.False(await db.DepartmentLocations.IgnoreQueryFilters().AnyAsync(CancellationToken.None));
                Assert.False(await db.DepartmentPositions.IgnoreQueryFilters().AnyAsync(CancellationToken.None));
            });
        }

        [Fact]
        public async Task CleanupAsync_should_purge_removed_relation_and_keep_department()
        {
            var departmentId = await CreateDepartmentAsync("Sales", "sales");
            var locationId = await CreateLocationAsync("Office");
            await AttachLocationAsync(departmentId, locationId);
            AssertSuccess(await DeleteAsync<object>($"/departments/{departmentId}/locations/{locationId}"));
            await BackdateDeletionAsync(Expired, [departmentId]);

            await RunCleanupAsync();

            await WithDbContextAsync(async db =>
            {
                Assert.False(await db.DepartmentLocations.IgnoreQueryFilters().AnyAsync(CancellationToken.None));
                Assert.True(await db.Departments.AnyAsync(p => p.Id == departmentId, CancellationToken.None));
                Assert.True(await db.Locations.AnyAsync(p => p.Id == locationId, CancellationToken.None));
            });
        }

        [Fact]
        public async Task CleanupAsync_should_purge_parent_and_child_departments()
        {
            var parentId = await CreateDepartmentAsync("Sales", "sales");
            var childId = await CreateDepartmentAsync("Sales east", "sales-east", parentId);
            AssertSuccess(await DeleteAsync<object>($"/departments/{childId}"));
            AssertSuccess(await DeleteAsync<object>($"/departments/{parentId}"));
            await BackdateDeletionAsync(Expired, [parentId, childId]);

            await RunCleanupAsync();

            Assert.False(await WithDbContextAsync(db => db.Departments.IgnoreQueryFilters().AnyAsync(CancellationToken.None)));
        }

        [Fact]
        public async Task CleanupAsync_with_batch_size_smaller_than_count_should_purge_all_expired_records()
        {
            var ids = new List<Guid>();
            for (var i = 0; i < 5; i++)
            {
                var id = await CreateLocationAsync($"Office {i}");
                AssertSuccess(await DeleteAsync<object>($"/locations/{id}"));
                ids.Add(id);
            }

            await BackdateDeletionAsync(Expired, ids);

            await RunCleanupAsync(batchSize: 2);

            Assert.False(await WithDbContextAsync(db => db.Locations.IgnoreQueryFilters().AnyAsync(CancellationToken.None)));
        }

        [Fact]
        public async Task CleanupAsync_without_deleted_records_should_not_change_data()
        {
            await CreateLocationAsync("Office");
            await CreatePositionAsync("Manager");
            await CreateDepartmentAsync("Sales", "sales");

            await RunCleanupAsync();

            await WithDbContextAsync(async db =>
            {
                Assert.Equal(1, await db.Locations.IgnoreQueryFilters().CountAsync(CancellationToken.None));
                Assert.Equal(1, await db.Positions.IgnoreQueryFilters().CountAsync(CancellationToken.None));
                Assert.Equal(1, await db.Departments.IgnoreQueryFilters().CountAsync(CancellationToken.None));
            });
        }

        private async Task RunCleanupAsync(int batchSize = 500)
        {
            await using var scope = TestsFactory.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var options = Options.Create(new SoftDeleteCleanupOptions
            {
                RetentionPeriod = RetentionPeriod,
                BatchSize = batchSize,
            });

            var cleaner = new SoftDeleteCleaner(dbContext, options, NullLogger<SoftDeleteCleaner>.Instance);

            await cleaner.CleanupAsync(CancellationToken.None);
        }
    }
}
