using Domain.Entities.AssociativeEntities;
using System.Linq.Expressions;

namespace Core.Departments.Interfaces
{
    public interface IDepartmentPositionsRepository
    {
        public Task<IEnumerable<DepartmentPosition>> GetByAsync(Expression<Func<DepartmentPosition, bool>> predicate, CancellationToken cancellationToken);
        public Task<DepartmentPosition?> GetAsync(Guid departmentId, Guid positionId, CancellationToken cancellationToken);
        public Task<bool> ExistByPositionIdAsync(Guid positionId, CancellationToken cancellationToken);
        public Task AddAsync(DepartmentPosition departmentPosition, CancellationToken cancellationToken);
    }
}
