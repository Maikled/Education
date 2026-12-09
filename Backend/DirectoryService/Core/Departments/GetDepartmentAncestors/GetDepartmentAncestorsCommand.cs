using Core.Interfaces;

namespace Core.Departments.GetDepartmentAncestors
{
    public record GetDepartmentAncestorsCommand(Guid DepartmentId) : ICommand;
}
