using Contracts.DTOs;
using Contracts.Errors;
using Core.Departments.Interfaces;
using Core.Interfaces;
using CSharpFunctionalExtensions;

namespace Core.Departments.GetDepartmentAncestors
{
    internal class GetDepartmentAncestorsHandler : ICommandHandler<IEnumerable<DepartmentTreeItemDto>, GetDepartmentAncestorsCommand>
    {
        private readonly IDepartmentReadRepository _departmentReadRepository;

        public GetDepartmentAncestorsHandler(IDepartmentReadRepository departmentReadRepository)
        {
            _departmentReadRepository = departmentReadRepository;
        }

        public async Task<Result<IEnumerable<DepartmentTreeItemDto>, AppError>> HandlerAsync(GetDepartmentAncestorsCommand command, CancellationToken cancellationToken)
        {
            var existDepartment = await _departmentReadRepository.GetByIdAsync(command.DepartmentId, cancellationToken);
            if (existDepartment == null)
                return AppError.NotFound("department", "Department not found.");

            var departmentAncestors = await _departmentReadRepository.GetDepartmentAncestorsAsync(command.DepartmentId, cancellationToken);
            return Result.Success<IEnumerable<DepartmentTreeItemDto>, AppError>(departmentAncestors);
        }
    }
}
