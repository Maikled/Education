using Core.Departments.Interfaces;
using Domain.Entities.AssociativeEntities;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Infrastructure.Postgres.Departments.Repositories
{
    internal class DepartmentPositionsRepository : IDepartmentPositionsRepository
    {
        private readonly AppDbContext _dbContext;

        public DepartmentPositionsRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<IEnumerable<DepartmentPosition>> GetByAsync(Expression<Func<DepartmentPosition, bool>> predicate, CancellationToken cancellationToken)
        {
            return await _dbContext.DepartmentPositions.Where(predicate).ToListAsync(cancellationToken);
        }

        public async Task AddAsync(DepartmentPosition departmentPosition, CancellationToken cancellationToken)
        {
            await _dbContext.DepartmentPositions.AddAsync(departmentPosition, cancellationToken);
        }

        public async Task<DepartmentPosition?> GetAsync(Guid departmentId, Guid positionId, CancellationToken cancellationToken)
        {
            return await _dbContext.DepartmentPositions.Where(p => p.DepartmentId == departmentId && p.PositionId == positionId).FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<bool> ExistByPositionIdAsync(Guid positionId, CancellationToken cancellationToken)
        {
            return await _dbContext.DepartmentPositions.Where(p => p.PositionId == positionId).AnyAsync(cancellationToken);
        }
    }
}
