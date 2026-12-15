using Domain.Entities;
using Domain.Entities.AssociativeEntities;

namespace Core.Departments.Interfaces
{
    public interface IDepartmentsRepository
    {
        public Task<Guid> AddAsync(Department department, CancellationToken cancellationToken);
        public Task<Guid> AddWithLocationsAsync(Department department, IEnumerable<DepartmentLocation> departmentLocations, CancellationToken cancellationToken);
        public Task<Department?> GetByIdAsync(Guid departmentId, CancellationToken cancellationToken);
        public Task<bool> ExistChildrenAsync(Guid departmentId, CancellationToken cancellationToken);

        /// <summary>
        /// Переносит поддерево: у всех потомков узла заменяет префикс пути oldPath на newPath и сдвигает depth на depthDelta.
        /// Выполняется сразу одним UPDATE в текущей транзакции.
        /// </summary>
        public Task<int> MoveDescendantsAsync(Guid departmentId, string oldPath, string newPath, int depthDelta, CancellationToken cancellationToken);
    }
}
