using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;

namespace Clutch.API.Api.Endpoints;

public static class RequestBodyLimit
{
    public const int SecurityRequestBytes = 4 * 1024;
    public const int SmallJsonRequestBytes = 16 * 1024;
    public const int AllocationRequestBytes = 32 * 1024;

    /// <summary>Declares the largest body an endpoint or group accepts.</summary>
    public static TBuilder WithRequestBodyLimit<TBuilder>(this TBuilder builder, long maximumBytes)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(new RequestSizeLimitAttribute(maximumBytes));

    // Rejects oversized POST, PUT and PATCH bodies (413, never 500) for endpoints that declare a
    // limit, before anything binds them. A declared length is checked at once; an undeclared one is
    // buffered up to the limit and no further. Routing has already matched the endpoint here.
    public static IApplicationBuilder UseRequestBodyLimits(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var request = context.Request;
            var maximumBytes = context.GetEndpoint()?.Metadata
                .GetMetadata<IRequestSizeLimitMetadata>()?.MaxRequestBodySize;
            if (maximumBytes is null
                || !(HttpMethods.IsPost(request.Method)
                    || HttpMethods.IsPut(request.Method)
                    || HttpMethods.IsPatch(request.Method)))
            {
                await next();
                return;
            }

            if (request.ContentLength > maximumBytes)
            {
                await TooLargeAsync(context);
                return;
            }

            if (request.ContentLength is null)
            {
                var buffer = new MemoryStream();
                var chunk = new byte[4096];
                int read;
                while ((read = await request.Body.ReadAsync(chunk, context.RequestAborted)) > 0)
                {
                    await buffer.WriteAsync(chunk.AsMemory(0, read), context.RequestAborted);
                    if (buffer.Length > maximumBytes)
                    {
                        await TooLargeAsync(context);
                        return;
                    }
                }

                context.Response.RegisterForDispose(buffer);
                buffer.Position = 0;
                request.Body = buffer;
            }

            await next();
        });

    private static Task TooLargeAsync(HttpContext context) =>
        Results.Problem(
            title: "The request is too large.",
            statusCode: StatusCodes.Status413PayloadTooLarge).ExecuteAsync(context);
}
