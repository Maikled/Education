using Core.Interfaces;

namespace Core.Departments.GetDepartmentChildren
{
    public record GetDepartmentChildrenCommand(Guid DepartmentId) : ICommand;
}
