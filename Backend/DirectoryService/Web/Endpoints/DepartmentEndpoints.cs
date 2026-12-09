using Contracts;
using Contracts.DTOs;
using Core.Departments.AddDepartmentLocation;
using Core.Departments.AddDepartmentPosition;
using Core.Departments.CreateDepartment;
using Core.Departments.DeleteDepartment;
using Core.Departments.GetDepartment;
using Core.Departments.GetDepartmentAncestors;
using Core.Departments.GetDepartmentChildren;
using Core.Departments.GetDepartmentRootTree;
using Core.Departments.GetDepartments;
using Core.Departments.GetSearchDepartmentsTree;
using Core.Departments.RemoveDepartmentLocation;
using Core.Departments.RemoveDepartmentPosition;
using Core.Departments.UpdateDepartment;
using Core.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Web.Endpoints.Models;
using Web.Interfaces;

namespace Web.Endpoints
{
    internal sealed class DepartmentEndpoints : IEndpoint
    {
        public void Register(IEndpointRouteBuilder endpointsBuilder)
        {
            var group = endpointsBuilder.MapGroup("/departments");

            group.MapPost("/", CreateAsync);
            group.MapGet("/", GetAllAsync);
            group.MapGet("/{id:guid}", GetByIdAsync);
            group.MapPatch("/{id:guid}", UpdateAsync);
            group.MapDelete("/{id:guid}", DeleteAsync);
            group.MapGet("/{id:guid}/children", GetDepartmentChildrenAsync);
            group.MapGet("/{id:guid}/ancestors", GetDepartmentAncestorsAsync);
            group.MapPost("/{departmentId:guid}/locations/{locationId:guid}", AddLocationToDepartmentAsync);
            group.MapDelete("/{departmentId:guid}/locations/{locationId:guid}", RemoveLocationFromDepartmentAsync);
            group.MapPost("/{departmentId:guid}/positions/{positionId:guid}", AddPositionToDepartmentAsync);
            group.MapDelete("/{departmentId:guid}/positions/{positionId:guid}", RemovePositionFromDepartmentAsync);
            group.MapGet("/tree", GetDepartmentsTreeAsync);
            group.MapGet("/tree/search", GetSearchDepartmentsTreeAsync);
        }

        private static async Task<EndpointResult<PagedResult<DepartmentListItemDto>>> GetAllAsync([AsParameters] GetDepartmentsDto getDepartmentsDto, [FromServices] ICommandHandler<PagedResult<DepartmentListItemDto>, GetDepartmentsCommand> handler, CancellationToken cancellationToken)
        {
            return await handler.HandlerAsync(new GetDepartmentsCommand(getDepartmentsDto.Search, getDepartmentsDto.SortField, getDepartmentsDto.SortDirection, getDepartmentsDto.Page, getDepartmentsDto.PageSize), cancellationToken);
        }

        private static async Task<EndpointResult<DepartmentDto>> GetByIdAsync([FromRoute] Guid id, [FromServices] ICommandHandler<DepartmentDto, GetDepartmentCommand> handler, CancellationToken cancellationToken)
        {
            return await handler.HandlerAsync(new GetDepartmentCommand(id), cancellationToken);
        }

        private static async Task<CreatedEndpointResult<Guid>> CreateAsync([FromBody] CreateDepartmentDto departmentDto, [FromServices] ICommandHandler<Guid, CreateDepartmentCommand> handler, CancellationToken cancellationToken)
        {
            return await handler.HandlerAsync(new CreateDepartmentCommand(departmentDto), cancellationToken);
        }

        private static async Task<EndpointResult> UpdateAsync([FromRoute] Guid id, [FromBody] UpdateDepartmentDto departmentDto, [FromServices] ICommandHandler<UpdateDepartmentCommand> handler, CancellationToken cancellationToken)
        {
            return await handler.HandlerAsync(new UpdateDepartmentCommand(departmentDto, id), cancellationToken);
        }

        private static async Task<EndpointResult> DeleteAsync([FromRoute] Guid id, [FromServices] ICommandHandler<DeleteDepartmentCommand> handler, CancellationToken cancellationToken)
        {
            return await handler.HandlerAsync(new DeleteDepartmentCommand(id), cancellationToken);
        }

        private static async Task<EndpointResult> AddLocationToDepartmentAsync([FromRoute] Guid departmentId, [FromRoute] Guid locationId, [FromServices] ICommandHandler<AddDepartmentLocationCommand> handler, CancellationToken cancellationToken)
        {
            return await handler.HandlerAsync(new AddDepartmentLocationCommand(departmentId, locationId), cancellationToken);
        }

        private static async Task<EndpointResult> RemoveLocationFromDepartmentAsync([FromRoute] Guid departmentId, [FromRoute] Guid locationId, [FromServices] ICommandHandler<RemoveDepartmentLocationCommand> handler, CancellationToken cancellationToken)
        {
            return await handler.HandlerAsync(new RemoveDepartmentLocationCommand(departmentId, locationId), cancellationToken);
        }

        private static async Task<EndpointResult> AddPositionToDepartmentAsync([FromRoute] Guid departmentId, [FromRoute] Guid positionId, [FromServices] ICommandHandler<AddDepartmentPositionCommand> handler, CancellationToken cancellationToken)
        {
            return await handler.HandlerAsync(new AddDepartmentPositionCommand(departmentId, positionId), cancellationToken);
        }

        private static async Task<EndpointResult> RemovePositionFromDepartmentAsync([FromRoute] Guid departmentId, [FromRoute] Guid positionId, [FromServices] ICommandHandler<RemoveDepartmentPositionCommand> handler, CancellationToken cancellationToken)
        {
            return await handler.HandlerAsync(new RemoveDepartmentPositionCommand(departmentId, positionId), cancellationToken);
        }

        private static async Task<EndpointResult<IEnumerable<DepartmentTreeItemDto>>> GetDepartmentsTreeAsync([FromServices] ICommandHandler<IEnumerable<DepartmentTreeItemDto>, GetDepartmentsRootTreeCommand> handler, CancellationToken cancellationToken)
        {
            return await handler.HandlerAsync(new GetDepartmentsRootTreeCommand(), cancellationToken);
        }

        private static async Task<EndpointResult<IEnumerable<DepartmentTreeItemDto>>> GetDepartmentChildrenAsync([FromRoute] Guid id, [FromServices] ICommandHandler<IEnumerable<DepartmentTreeItemDto>, GetDepartmentChildrenCommand> handler, CancellationToken cancellationToken)
        {
            return await handler.HandlerAsync(new GetDepartmentChildrenCommand(id), cancellationToken);
        }

        private static async Task<EndpointResult<IEnumerable<DepartmentTreeItemDto>>> GetDepartmentAncestorsAsync([FromRoute] Guid id, [FromServices] ICommandHandler<IEnumerable<DepartmentTreeItemDto>, GetDepartmentAncestorsCommand> handler, CancellationToken cancellationToken)
        {
            return await handler.HandlerAsync(new GetDepartmentAncestorsCommand(id), cancellationToken);
        }

        private static async Task<EndpointResult<IReadOnlyList<DepartmentSearchItemDto>>> GetSearchDepartmentsTreeAsync([FromQuery(Name = "q")] string? search, [FromServices] ICommandHandler<IReadOnlyList<DepartmentSearchItemDto>, GetSearchDepartmentsTreeCommand> handler, CancellationToken cancellationToken)
        {
            return await handler.HandlerAsync(new GetSearchDepartmentsTreeCommand(search ?? string.Empty), cancellationToken);
        }
    }
}
