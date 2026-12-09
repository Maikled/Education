using Contracts.Errors;
using CSharpFunctionalExtensions;

namespace Domain.Interfaces
{
    public interface ISoftDeletable
    {
        public bool IsDeleted { get; }
        public DateTime? DeletedAt { get; }

        public UnitResult<AppError> Delete();
    }
}
