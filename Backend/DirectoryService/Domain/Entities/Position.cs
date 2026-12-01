using Contracts.Errors;
using CSharpFunctionalExtensions;
using Domain.Entities.ValueObjects;
using Domain.Interfaces;

namespace Domain.Entities
{
    public class Position : ISoftDeletable
    {
        public Guid Id { get; private set; }
        public Name Name { get; private set; }
        public DateTime CreatedAt { get; private set; }
        public DateTime? UpdatedAt { get; private set; }
        public bool IsDeleted { get; private set; }
        public DateTime? DeletedAt { get; private set; }

        private Position(Name name)
        {
            Id = Guid.CreateVersion7();
            Name = name;
            CreatedAt = DateTime.UtcNow;
        }

        public static Result<Position, AppError> Create(Name name)
        {
            var validationResult = Validate(name);
            if (validationResult.IsFailure)
                return validationResult.ConvertFailure<Position>();

            return new Position(name);
        }

        public UnitResult<AppError> Update(Name name)
        {
            var validationResult = Validate(name);
            if (validationResult.IsFailure)
                return validationResult;

            Name = name;
            UpdatedAt = DateTime.UtcNow;

            return UnitResult.Success<AppError>();
        }

        public static UnitResult<AppError> Validate(Name name)
        {
            return ValidateName(name);
        }

        private static UnitResult<AppError> ValidateName(Name name)
        {
            return UnitResult.FailureIf(name == null, AppError.Validation("position.name", "Position name cannot be null."));
        }

        public UnitResult<AppError> Delete()
        {
            if (IsDeleted)
                return UnitResult.Failure(AppError.Validation("position", "Position is already deleted."));

            IsDeleted = true;
            DeletedAt = DateTime.UtcNow;

            return UnitResult.Success<AppError>();
        }
    }
}
