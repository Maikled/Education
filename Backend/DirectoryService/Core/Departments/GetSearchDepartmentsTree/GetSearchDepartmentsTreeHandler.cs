using Contracts.DTOs;
using Contracts.Errors;
using Core.Departments.Interfaces;
using Core.Interfaces;
using CSharpFunctionalExtensions;

namespace Core.Departments.GetSearchDepartmentsTree
{
    internal class GetSearchDepartmentsTreeHandler : ICommandHandler<IReadOnlyList<DepartmentSearchItemDto>, GetSearchDepartmentsTreeCommand>
    {
        public const int MIN_SEARCH_LENGTH = 2;
        public const int MAX_RESULTS = 100;

        private readonly IDepartmentReadRepository _departmentReadRepository;

        public GetSearchDepartmentsTreeHandler(IDepartmentReadRepository departmentReadRepository)
        {
            _departmentReadRepository = departmentReadRepository;
        }

        public async Task<Result<IReadOnlyList<DepartmentSearchItemDto>, AppError>> HandlerAsync(GetSearchDepartmentsTreeCommand command, CancellationToken cancellationToken)
        {
            var normalizedSearch = command.Search.Trim();
            if (normalizedSearch.Length < MIN_SEARCH_LENGTH)
                return AppError.Validation("search", $"Search query must be at least {MIN_SEARCH_LENGTH} characters long.");

            var searchResults = await _departmentReadRepository.GetDepartmentsTreeBySearchAsync(normalizedSearch, MAX_RESULTS, cancellationToken);
            return Result.Success<IReadOnlyList<DepartmentSearchItemDto>, AppError>(searchResults);
        }
    }
}
