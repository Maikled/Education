using Core.Interfaces;

namespace Core.Departments.GetSearchDepartmentsTree
{
    public record GetSearchDepartmentsTreeCommand(string Search) : ICommand;
}
