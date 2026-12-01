using Domain.Entities.AssociativeEntities;
using System.Linq.Expressions;

namespace Core.Departments.Interfaces
{
    public interface IDepartmentLocationsRepository
    {
        public Task<IEnumerable<DepartmentLocation>> GetByAsync(Expression<Func<DepartmentLocation, bool>> predicate, CancellationToken cancellationToken);
        public Task<DepartmentLocation?> GetAsync(Guid departmentId, Guid locationId, CancellationToken cancellationToken);
        public Task AddAsync(DepartmentLocation departmentLocation, CancellationToken cancellationToken);
        public Task<bool> ExistByLocationIdAsync(Guid locationId, CancellationToken cancellationToken);
    }
}
