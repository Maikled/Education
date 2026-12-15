using Contracts.DTOs;
using Contracts.Errors;
using Core.Departments.Interfaces;
using Core.Interfaces;
using CSharpFunctionalExtensions;

namespace Core.Departments.GetDepartmentChildren
{
    internal class GetDepartmentChildrenHandler : ICommandHandler<IEnumerable<DepartmentTreeItemDto>, GetDepartmentChildrenCommand>
    {
        private readonly IDepartmentReadRepository _departmentReadRepository;

        public GetDepartmentChildrenHandler(IDepartmentReadRepository departmentReadRepository)
        {
            _departmentReadRepository = departmentReadRepository;
        }

        public async Task<Result<IEnumerable<DepartmentTreeItemDto>, AppError>> HandlerAsync(GetDepartmentChildrenCommand command, CancellationToken cancellationToken)
        {
            var existDepartment = await _departmentReadRepository.GetByIdAsync(command.DepartmentId, cancellationToken);
            if (existDepartment == null)
                return AppError.NotFound("department", "Department not found.");

            var departmentsChildren = await _departmentReadRepository.GetDepartmentChildrenAsync(command.DepartmentId, cancellationToken);
            return Result.Success<IEnumerable<DepartmentTreeItemDto>, AppError>(departmentsChildren);
        }
    }
}
