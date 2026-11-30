using System.Security.Claims;
using Clutch.API.Application.Categories;

namespace Clutch.API.Api.Endpoints;

public static class CategoryNodeEndpoints
{
    public static IEndpointRouteBuilder MapCategoryNodeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/category-nodes")
            .WithTags("Categories")
            .RequireAuthorization()
            .WithRequestBodyLimit(RequestBodyLimit.SmallJsonRequestBytes);

        group.MapGet("", async (
            ClaimsPrincipal principal,
            CategoryNodeService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var items = await service.GetTreeAsync(ownerUserId, cancellationToken);
            return Results.Ok(items.Select(CategoryNodeResponse.FromItem));
        });

        group.MapPost("", async (
            HttpRequest request,
            ClaimsPrincipal principal,
            CategoryNodeService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var body = await JsonBody.ReadAsync(request, cancellationToken);
            var name = body.Text("name");
            var parentId = body.Identifier("parentId");
            body.ThrowIfWrongTypes();

            var item = await service.CreateAsync(
                ownerUserId,
                parentId,
                name,
                cancellationToken);
            return Results.Created(
                $"/api/category-nodes/{item.Node.Id}",
                CategoryNodeResponse.FromItem(item));
        })
        .Accepts<CreateCategoryNodeRequest>("application/json");

        group.MapPatch("/{id:guid}", async (
            Guid id,
            HttpRequest request,
            ClaimsPrincipal principal,
            CategoryNodeService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var body = await JsonBody.ReadAsync(request, cancellationToken);
            var name = body.Text("name");
            body.ThrowIfWrongTypes();

            var item = await service.RenameAsync(ownerUserId, id, name, cancellationToken);
            return Results.Ok(CategoryNodeResponse.FromItem(item));
        })
        .Accepts<RenameCategoryNodeRequest>("application/json");

        group.MapGet("/{id:guid}/deletion-impact", async (
            Guid id,
            ClaimsPrincipal principal,
            CategoryNodeService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            var count = await service.GetDeletionImpactAsync(ownerUserId, id, cancellationToken);
            return Results.Ok(new DeletionImpactResponse(count));
        });

        group.MapDelete("/{id:guid}", async (
            Guid id,
            ClaimsPrincipal principal,
            CategoryNodeService service,
            CancellationToken cancellationToken) =>
        {
            if (principal.FindFirstValue(ClaimTypes.NameIdentifier) is not { } ownerUserId)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized);
            }

            await service.DeleteAsync(ownerUserId, id, cancellationToken);
            return Results.NoContent();
        });

        return endpoints;
    }

    // The bodies' shapes, for the API description; the endpoints read them.
    private sealed record CreateCategoryNodeRequest(string? Name, Guid? ParentId);

    private sealed record RenameCategoryNodeRequest(string? Name);

    private sealed record DeletionImpactResponse(int ItemCount);

    private sealed record CategoryNodeResponse(Guid Id, Guid? ParentId, string Name, int Depth)
    {
        public static CategoryNodeResponse FromItem(CategoryNodeItem item) =>
            new(item.Node.Id, item.Node.ParentId, item.Node.Name, item.Depth);
    }
}
