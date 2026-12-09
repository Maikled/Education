using Contracts.DTOs;
using Contracts.Errors;
using Core.Departments.Interfaces;
using Core.Interfaces;
using CSharpFunctionalExtensions;

namespace Core.Departments.GetDepartmentRootTree
{
    internal class GetDepartmentsRootTreeHandler : ICommandHandler<IEnumerable<DepartmentTreeItemDto>, GetDepartmentsRootTreeCommand>
    {
        private readonly IDepartmentReadRepository _departmentReadRepository;

        public GetDepartmentsRootTreeHandler(IDepartmentReadRepository departmentReadRepository)
        {
            _departmentReadRepository = departmentReadRepository;
        }

        public async Task<Result<IEnumerable<DepartmentTreeItemDto>, AppError>> HandlerAsync(GetDepartmentsRootTreeCommand command, CancellationToken cancellationToken)
        {
            var departmentsRootTree = await _departmentReadRepository.GetDepartmentsRootTreeAsync(cancellationToken);
            return Result.Success<IEnumerable<DepartmentTreeItemDto>, AppError>(departmentsRootTree);
        }
    }
}
