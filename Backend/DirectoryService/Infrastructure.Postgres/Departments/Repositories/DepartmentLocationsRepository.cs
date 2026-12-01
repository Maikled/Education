using Core.Departments.Interfaces;
using Domain.Entities.AssociativeEntities;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace Infrastructure.Postgres.Departments.Repositories
{
    internal class DepartmentLocationsRepository : IDepartmentLocationsRepository
    {
        private readonly AppDbContext _dbContext;

        public DepartmentLocationsRepository(AppDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<IEnumerable<DepartmentLocation>> GetByAsync(Expression<Func<DepartmentLocation, bool>> predicate, CancellationToken cancellationToken)
        {
            return await _dbContext.DepartmentLocations.Where(predicate).ToListAsync(cancellationToken);
        }

        public async Task AddAsync(DepartmentLocation departmentLocation, CancellationToken cancellationToken)
        {
            await _dbContext.DepartmentLocations.AddAsync(departmentLocation, cancellationToken);
        }

        public async Task<DepartmentLocation?> GetAsync(Guid departmentId, Guid locationId, CancellationToken cancellationToken)
        {
            return await _dbContext.DepartmentLocations.Where(p => p.DepartmentId == departmentId && p.LocationId == locationId).FirstOrDefaultAsync(cancellationToken);
        }

        public async Task<bool> ExistByLocationIdAsync(Guid locationId, CancellationToken cancellationToken)
        {
            return await _dbContext.DepartmentLocations.Where(p => p.LocationId == locationId).AnyAsync(cancellationToken);
        }
    }
}
