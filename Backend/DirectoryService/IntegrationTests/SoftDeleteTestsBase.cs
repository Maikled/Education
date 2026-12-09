using Contracts.DTOs;
using Infrastructure.Postgres;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;

namespace IntegrationTests
{
    /// <summary>
    /// Хелперы для тестов soft delete: создание данных через API и прямой доступ к БД в обход фильтра IsDeleted.
    /// </summary>
    public abstract class SoftDeleteTestsBase : ApiTestsBase
    {
        // Postgres хранит время с точностью до микросекунд, а DateTime — до 100 нс
        protected static readonly TimeSpan TimestampTolerance = TimeSpan.FromMilliseconds(1);

        protected SoftDeleteTestsBase(TestsFactory testsFactory) : base(testsFactory)
        {
        }

        #region Database helpers

        /// <summary>
        /// Выполняет действие с отдельным <see cref="AppDbContext"/>, чтобы не зависеть от кэша change tracker.
        /// </summary>
        protected async Task<TResult> WithDbContextAsync<TResult>(Func<AppDbContext, Task<TResult>> action)
        {
            await using var scope = TestsFactory.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            return await action(dbContext);
        }

        protected Task WithDbContextAsync(Func<AppDbContext, Task> action)
        {
            return WithDbContextAsync(async dbContext =>
            {
                await action(dbContext);
                return true;
            });
        }

        /// <summary>
        /// Сдвигает время удаления у всех помеченных записей в прошлое, имитируя удаление <paramref name="age"/> назад.
        /// </summary>
        protected Task BackdateDeletionAsync(TimeSpan age, IEnumerable<Guid> ids)
        {
            var deletedAt = DateTime.UtcNow - age;
            var idList = ids.ToList();

            return WithDbContextAsync(async dbContext =>
            {
                await dbContext.Locations.IgnoreQueryFilters()
                    .Where(p => p.IsDeleted && idList.Contains(p.Id))
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.DeletedAt, deletedAt), CancellationToken.None);

                await dbContext.Positions.IgnoreQueryFilters()
                    .Where(p => p.IsDeleted && idList.Contains(p.Id))
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.DeletedAt, deletedAt), CancellationToken.None);

                await dbContext.Departments.IgnoreQueryFilters()
                    .Where(p => p.IsDeleted && idList.Contains(p.Id))
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.DeletedAt, deletedAt), CancellationToken.None);

                await dbContext.DepartmentLocations.IgnoreQueryFilters()
                    .Where(p => p.IsDeleted && (idList.Contains(p.DepartmentId) || idList.Contains(p.LocationId)))
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.DeletedAt, deletedAt), CancellationToken.None);

                await dbContext.DepartmentPositions.IgnoreQueryFilters()
                    .Where(p => p.IsDeleted && (idList.Contains(p.DepartmentId) || idList.Contains(p.PositionId)))
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.DeletedAt, deletedAt), CancellationToken.None);
            });
        }

        protected static void AssertDeletedBetween(DateTime? deletedAt, DateTime before, DateTime after)
        {
            Assert.NotNull(deletedAt);
            Assert.InRange(deletedAt.Value, before - TimestampTolerance, after + TimestampTolerance);
        }

        #endregion

        #region Arrange helpers

        protected static CreateAddressDto CreateAddress(string street = "Lenina") => new("Russia", "Moscow region", "Moscow", street, "1");

        protected async Task<Guid> CreateDepartmentAsync(string name, string slug, Guid? parentId = null, IEnumerable<CreateDepartmentLocationDto>? locations = null)
        {
            var response = await PostAsync<Guid>("/departments/", new CreateDepartmentDto(name, slug, parentId, locations));
            var id = AssertSuccess(response, HttpStatusCode.Created);
            Assert.NotEqual(Guid.Empty, id);

            return id;
        }

        protected async Task<Guid> CreateLocationAsync(string name, CreateAddressDto? address = null)
        {
            var response = await PostAsync<Guid>("/locations/", new CreateLocationDto(name, address ?? CreateAddress()));
            var id = AssertSuccess(response, HttpStatusCode.Created);
            Assert.NotEqual(Guid.Empty, id);

            return id;
        }

        protected async Task<Guid> CreatePositionAsync(string name)
        {
            var response = await PostAsync<Guid>("/positions/", new CreatePositionDto(name));
            var id = AssertSuccess(response, HttpStatusCode.Created);
            Assert.NotEqual(Guid.Empty, id);

            return id;
        }

        protected async Task AttachLocationAsync(Guid departmentId, Guid locationId)
        {
            AssertSuccess(await PostAsync<object>($"/departments/{departmentId}/locations/{locationId}"));
        }

        protected async Task AttachPositionAsync(Guid departmentId, Guid positionId)
        {
            AssertSuccess(await PostAsync<object>($"/departments/{departmentId}/positions/{positionId}"));
        }

        #endregion
    }
}
