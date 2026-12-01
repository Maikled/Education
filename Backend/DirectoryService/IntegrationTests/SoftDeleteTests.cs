using Contracts;
using Contracts.DTOs;
using Contracts.Errors.Enums;
using Microsoft.EntityFrameworkCore;
using System.Net;

namespace IntegrationTests
{
    /// <summary>
    /// Удаление через API не стирает строку, а помечает её: IsDeleted = true и DeletedAt = момент удаления.
    /// </summary>
    [Collection(IntegrationTestsCollection.Name)]
    public class SoftDeleteTests : SoftDeleteTestsBase
    {
        public SoftDeleteTests(TestsFactory testsFactory) : base(testsFactory)
        {
        }

        #region Location

        [Fact]
        public async Task DeleteLocation_should_keep_row_marked_as_deleted_with_deletion_time()
        {
            var locationId = await CreateLocationAsync("Main office");

            var before = DateTime.UtcNow;
            AssertSuccess(await DeleteAsync<object>($"/locations/{locationId}"));
            var after = DateTime.UtcNow;

            var location = await WithDbContextAsync(db => db.Locations.IgnoreQueryFilters().AsNoTracking()
                .SingleOrDefaultAsync(p => p.Id == locationId, CancellationToken.None));

            Assert.NotNull(location);
            Assert.True(location.IsDeleted);
            AssertDeletedBetween(location.DeletedAt, before, after);
        }

        [Fact]
        public async Task DeleteLocation_should_hide_location_from_queries()
        {
            var locationId = await CreateLocationAsync("Main office");
            await CreateLocationAsync("Warehouse");

            AssertSuccess(await DeleteAsync<object>($"/locations/{locationId}"));

            AssertError(await GetAsync<LocationDto>($"/locations/{locationId}"), HttpStatusCode.NotFound, AppErrorType.NotFound, "location");

            var locations = AssertSuccess(await GetAsync<PagedResult<LocationListItemDto>>("/locations"));
            Assert.Equal("Warehouse", Assert.Single(locations.Items).Name);
            Assert.Equal(1, locations.TotalCount);

            var top = AssertSuccess(await GetAsync<List<TopLocationDto>>("/locations/top"));
            Assert.DoesNotContain(top, p => p.Id == locationId);

            var isFilteredByEf = await WithDbContextAsync(db => db.Locations.AnyAsync(p => p.Id == locationId, CancellationToken.None));
            Assert.False(isFilteredByEf);
        }

        [Fact]
        public async Task DeleteLocation_twice_should_return_not_found_and_keep_first_deletion_time()
        {
            var locationId = await CreateLocationAsync("Main office");
            AssertSuccess(await DeleteAsync<object>($"/locations/{locationId}"));

            var firstDeletedAt = await WithDbContextAsync(db => db.Locations.IgnoreQueryFilters()
                .Where(p => p.Id == locationId).Select(p => p.DeletedAt).SingleAsync(CancellationToken.None));

            AssertError(await DeleteAsync<object>($"/locations/{locationId}"), HttpStatusCode.NotFound, AppErrorType.NotFound, "location");

            var secondDeletedAt = await WithDbContextAsync(db => db.Locations.IgnoreQueryFilters()
                .Where(p => p.Id == locationId).Select(p => p.DeletedAt).SingleAsync(CancellationToken.None));
            Assert.Equal(firstDeletedAt, secondDeletedAt);
        }

        [Fact]
        public async Task CreateLocation_with_name_of_deleted_location_should_succeed()
        {
            var deletedId = await CreateLocationAsync("Main office");
            AssertSuccess(await DeleteAsync<object>($"/locations/{deletedId}"));

            var newId = await CreateLocationAsync("Main office");

            Assert.NotEqual(deletedId, newId);
            var count = await WithDbContextAsync(db => db.Locations.IgnoreQueryFilters().CountAsync(CancellationToken.None));
            Assert.Equal(2, count);
        }

        #endregion

        #region Position

        [Fact]
        public async Task DeletePosition_should_keep_row_marked_as_deleted_with_deletion_time()
        {
            var positionId = await CreatePositionAsync("Developer");

            var before = DateTime.UtcNow;
            AssertSuccess(await DeleteAsync<object>($"/positions/{positionId}"));
            var after = DateTime.UtcNow;

            var position = await WithDbContextAsync(db => db.Positions.IgnoreQueryFilters().AsNoTracking()
                .SingleOrDefaultAsync(p => p.Id == positionId, CancellationToken.None));

            Assert.NotNull(position);
            Assert.True(position.IsDeleted);
            AssertDeletedBetween(position.DeletedAt, before, after);
        }

        #endregion

        #region Department

        [Fact]
        public async Task DeleteDepartment_should_mark_department_and_its_relations_as_deleted()
        {
            var locationId = await CreateLocationAsync("Office");
            var positionId = await CreatePositionAsync("Manager");
            var departmentId = await CreateDepartmentAsync("Sales", "sales", null, [new(locationId, true)]);
            await AttachPositionAsync(departmentId, positionId);

            var before = DateTime.UtcNow;
            AssertSuccess(await DeleteAsync<object>($"/departments/{departmentId}"));
            var after = DateTime.UtcNow;

            var department = await WithDbContextAsync(db => db.Departments.IgnoreQueryFilters().AsNoTracking()
                .SingleOrDefaultAsync(p => p.Id == departmentId, CancellationToken.None));
            Assert.NotNull(department);
            Assert.True(department.IsDeleted);
            AssertDeletedBetween(department.DeletedAt, before, after);

            var departmentLocation = await WithDbContextAsync(db => db.DepartmentLocations.IgnoreQueryFilters().AsNoTracking()
                .SingleAsync(p => p.DepartmentId == departmentId, CancellationToken.None));
            Assert.True(departmentLocation.IsDeleted);
            AssertDeletedBetween(departmentLocation.DeletedAt, before, after);

            var departmentPosition = await WithDbContextAsync(db => db.DepartmentPositions.IgnoreQueryFilters().AsNoTracking()
                .SingleAsync(p => p.DepartmentId == departmentId, CancellationToken.None));
            Assert.True(departmentPosition.IsDeleted);
            AssertDeletedBetween(departmentPosition.DeletedAt, before, after);

            // Сами локация и позиция не удаляются вместе с подразделением
            var location = await WithDbContextAsync(db => db.Locations.IgnoreQueryFilters().AsNoTracking()
                .SingleAsync(p => p.Id == locationId, CancellationToken.None));
            Assert.False(location.IsDeleted);
            Assert.Null(location.DeletedAt);
        }

        [Fact]
        public async Task DeleteDepartment_should_hide_department_from_queries()
        {
            var departmentId = await CreateDepartmentAsync("Sales", "sales");
            await CreateDepartmentAsync("Support", "support");

            AssertSuccess(await DeleteAsync<object>($"/departments/{departmentId}"));

            AssertError(await GetAsync<DepartmentDto>($"/departments/{departmentId}"), HttpStatusCode.NotFound, AppErrorType.NotFound, "department");

            var departments = AssertSuccess(await GetAsync<PagedResult<DepartmentListItemDto>>("/departments"));
            Assert.Equal("Support", Assert.Single(departments.Items).Name);
            Assert.Equal(1, departments.TotalCount);
        }

        [Fact]
        public async Task DeleteDepartment_with_deleted_child_should_succeed()
        {
            var parentId = await CreateDepartmentAsync("Sales", "sales");
            var childId = await CreateDepartmentAsync("Sales east", "sales-east", parentId);

            AssertSuccess(await DeleteAsync<object>($"/departments/{childId}"));
            AssertSuccess(await DeleteAsync<object>($"/departments/{parentId}"));

            var deletedCount = await WithDbContextAsync(db => db.Departments.IgnoreQueryFilters()
                .CountAsync(p => p.IsDeleted, CancellationToken.None));
            Assert.Equal(2, deletedCount);
        }

        #endregion

        #region Department relations

        [Fact]
        public async Task RemoveDepartmentLocation_should_mark_only_requested_relation_as_deleted()
        {
            var departmentId = await CreateDepartmentAsync("Sales", "sales");
            var removedLocationId = await CreateLocationAsync("Office North");
            var keptLocationId = await CreateLocationAsync("Office South");
            await AttachLocationAsync(departmentId, removedLocationId);
            await AttachLocationAsync(departmentId, keptLocationId);

            var before = DateTime.UtcNow;
            AssertSuccess(await DeleteAsync<object>($"/departments/{departmentId}/locations/{removedLocationId}"));
            var after = DateTime.UtcNow;

            var relations = await WithDbContextAsync(db => db.DepartmentLocations.IgnoreQueryFilters().AsNoTracking()
                .Where(p => p.DepartmentId == departmentId).ToListAsync(CancellationToken.None));

            var removed = Assert.Single(relations, p => p.LocationId == removedLocationId);
            Assert.True(removed.IsDeleted);
            AssertDeletedBetween(removed.DeletedAt, before, after);

            var kept = Assert.Single(relations, p => p.LocationId == keptLocationId);
            Assert.False(kept.IsDeleted);
            Assert.Null(kept.DeletedAt);
        }

        [Fact]
        public async Task RemoveDepartmentPosition_should_mark_only_requested_relation_as_deleted()
        {
            var departmentId = await CreateDepartmentAsync("Development", "development");
            var removedPositionId = await CreatePositionAsync("Developer");
            var keptPositionId = await CreatePositionAsync("Tester");
            await AttachPositionAsync(departmentId, removedPositionId);
            await AttachPositionAsync(departmentId, keptPositionId);

            var before = DateTime.UtcNow;
            AssertSuccess(await DeleteAsync<object>($"/departments/{departmentId}/positions/{removedPositionId}"));
            var after = DateTime.UtcNow;

            var relations = await WithDbContextAsync(db => db.DepartmentPositions.IgnoreQueryFilters().AsNoTracking()
                .Where(p => p.DepartmentId == departmentId).ToListAsync(CancellationToken.None));

            var removed = Assert.Single(relations, p => p.PositionId == removedPositionId);
            Assert.True(removed.IsDeleted);
            AssertDeletedBetween(removed.DeletedAt, before, after);

            var kept = Assert.Single(relations, p => p.PositionId == keptPositionId);
            Assert.False(kept.IsDeleted);
            Assert.Null(kept.DeletedAt);
        }

        [Fact]
        public async Task AttachLocation_after_relation_was_removed_should_succeed()
        {
            var departmentId = await CreateDepartmentAsync("Sales", "sales");
            var locationId = await CreateLocationAsync("Office");
            await AttachLocationAsync(departmentId, locationId);
            AssertSuccess(await DeleteAsync<object>($"/departments/{departmentId}/locations/{locationId}"));

            await AttachLocationAsync(departmentId, locationId);

            var relations = await WithDbContextAsync(db => db.DepartmentLocations.IgnoreQueryFilters().AsNoTracking()
                .Where(p => p.DepartmentId == departmentId && p.LocationId == locationId).ToListAsync(CancellationToken.None));
            Assert.Equal(2, relations.Count);
            Assert.Single(relations, p => !p.IsDeleted);
        }

        #endregion
    }
}
