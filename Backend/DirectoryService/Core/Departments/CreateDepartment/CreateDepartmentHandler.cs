using Contracts.DTOs;
using Contracts.Errors;
using Core.Departments.Interfaces;
using Core.Interfaces;
using Core.Locations.Interfaces;
using CSharpFunctionalExtensions;
using Domain.Entities;
using Domain.Entities.AssociativeEntities;
using Domain.Entities.ValueObjects;
using Microsoft.Extensions.Logging;

namespace Core.Departments.CreateDepartment
{
    internal partial class CreateDepartmentHandler : ICommandHandler<Guid, CreateDepartmentCommand>
    {
        private readonly IDepartmentsRepository _departmentsRepository;
        private readonly ILocationsRepository _locationsRepository;
        private readonly ITransactionManager _transactionManager;
        private readonly ILogger<CreateDepartmentHandler> _logger;

        public CreateDepartmentHandler(IDepartmentsRepository departmentsRepository, ILocationsRepository locationsRepository, ITransactionManager transactionManager, ILogger<CreateDepartmentHandler> logger)
        {
            _departmentsRepository = departmentsRepository;
            _locationsRepository = locationsRepository;
            _transactionManager = transactionManager;
            _logger = logger;
        }

        public async Task<Result<Guid, AppError>> HandlerAsync(CreateDepartmentCommand command, CancellationToken cancellationToken)
        {
            var departmentNameResult = Name.Create(command.CreateDepartmentDto.Name);
            if (departmentNameResult.IsFailure)
                return departmentNameResult.Error;

            var departmentsSlugResult = Slug.Create(command.CreateDepartmentDto.Slug);
            if (departmentsSlugResult.IsFailure)
                return departmentsSlugResult.Error;

            var locationsValidationResult = ValidateLocations(command.CreateDepartmentDto.Locations);
            if (locationsValidationResult.IsFailure)
                return locationsValidationResult.Error;

            var beginTransactionResult = await _transactionManager.BeginTransactionAsync(cancellationToken);
            if (beginTransactionResult.IsFailure)
                return beginTransactionResult.Error;

            await using var transaction = beginTransactionResult.Value;

            Result<Department, AppError> departmentResult;
            if (command.CreateDepartmentDto.ParentId.HasValue)
            {
                var parentDepartment = await _departmentsRepository.GetByIdAsync(command.CreateDepartmentDto.ParentId.Value, cancellationToken);
                if (parentDepartment == null)
                    return AppError.NotFound("department", "Parent department not found.");

                departmentResult = Department.CreateChild(parentDepartment, departmentNameResult.Value, departmentsSlugResult.Value);
            }
            else
            {
                var departmentsPathResult = DepartmentPath.Create(departmentsSlugResult.Value);
                if (departmentsPathResult.IsFailure)
                    return departmentsPathResult.Error;

                departmentResult = Department.Create(departmentNameResult.Value, departmentsSlugResult.Value, departmentsPathResult.Value, null, 0);
            }

            if (departmentResult.IsFailure)
                return departmentResult.Error;

            var locations = command.CreateDepartmentDto.Locations?.ToList();
            if (locations != null)
            {
                var locationsExists = await _locationsRepository.ExistAll(locations.Select(p => p.LocationId), cancellationToken);
                if (!locationsExists)
                    return AppError.NotFound("locations", "One or more locations not found.");

                var departmentLocationResults = locations.Select(p => DepartmentLocation.Create(departmentResult.Value.Id, p.LocationId, p.IsPrimary)).ToList();
                if (departmentLocationResults.Any(p => p.IsFailure))
                    return AppError.FromErrors(departmentLocationResults.Where(p => p.IsFailure).Select(p => p.Error).ToArray());


                await _departmentsRepository.AddWithLocationsAsync(departmentResult.Value, departmentLocationResults.Select(p => p.Value), cancellationToken);
            }
            else
            {
                await _departmentsRepository.AddAsync(departmentResult.Value, cancellationToken);
            }

            var saveChangesResult = await _transactionManager.SaveChangesAsync(cancellationToken);
            if (saveChangesResult.IsFailure)
                return saveChangesResult.Error;

            var commitResult = await transaction.CommitAsync(cancellationToken);
            if (commitResult.IsFailure)
                return commitResult.Error;

            LogDepartmentCreated(departmentResult.Value.Id, command.CreateDepartmentDto.ParentId);

            return departmentResult.Value.Id;
        }

        /// <summary>
        /// Основной может быть не более одна локация подразделения (ux_department_location_primary),
        /// а одна и та же локация не может быть привязана дважды (ux_department_location_department_location).
        /// </summary>
        private static UnitResult<AppError> ValidateLocations(IEnumerable<CreateDepartmentLocationDto>? locations)
        {
            if (locations == null)
                return UnitResult.Success<AppError>();

            var locationsList = locations.ToList();

            if (locationsList.Count(p => p.IsPrimary) > 1)
                return AppError.Validation("department.locations", "Only one location can be primary.");

            if (locationsList.Select(p => p.LocationId).Distinct().Count() != locationsList.Count)
                return AppError.Validation("department.locations", "Locations must not contain duplicates.");

            return UnitResult.Success<AppError>();
        }

        [LoggerMessage(Level = LogLevel.Information, Message = "Department {DepartmentId} created with parent {ParentId}")]
        private partial void LogDepartmentCreated(Guid departmentId, Guid? parentId);
    }
}
