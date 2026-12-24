using System.ComponentModel.DataAnnotations;
using System.Text.Json.Nodes;
using CastIronAndCursive.Family;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace CastIronAndCursive.Web;

internal static class CookbookApi
{
    private const string WriteHeader = "X-Cast-Iron-Cursive";

    public static async Task ExportContractAsync(this WebApplication app, string file)
    {
        app.UseRouting();
        app.UseEndpoints(_ => { });
        var provider = app.Services.GetRequiredKeyedService<IOpenApiDocumentProvider>("v1");
        var document = await provider.GetOpenApiDocumentAsync();
        if (document.Paths.Count == 0)
            throw new InvalidOperationException("No API endpoints discovered.");
        var json = await document.SerializeAsJsonAsync(OpenApiSpecVersion.OpenApi3_2);
        await File.WriteAllTextAsync(file, json + Environment.NewLine);
    }

    public static void AddCookbookApi(this IServiceCollection services, bool preview)
    {
        services.AddOpenApi("v1", options =>
        {
            options.AddSchemaTransformer((schema, context, _) =>
            {
                if (context.JsonTypeInfo.Type == typeof(Member))
                    schema.Required?.Add("canReview");
                if (context.JsonTypeInfo.Type == typeof(SessionResponse))
                    schema.Required?.Add("googleEnabled");
                if (context.JsonPropertyInfo?.AttributeProvider?.GetCustomAttributes(typeof(AllowedValuesAttribute), true)
                    .SingleOrDefault() is AllowedValuesAttribute allowed)
                    schema.Enum = allowed.Values.Select(value => (JsonNode)JsonValue.Create((string)value!)!).ToList();
                return Task.CompletedTask;
            });
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "Cast Iron & Cursive";
                document.Info.Description = "Keep the sign-in or invitation session cookie. Send X-Cookbook-Member with the current member ID on scoped requests to reject stale tabs after a cookbook switch.";
                document.Servers = [];
                document.Components ??= new();
                document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
                {
                    ["Session"] = new OpenApiSecurityScheme
                    {
                        Type = SecuritySchemeType.ApiKey,
                        In = ParameterLocation.Cookie,
                        Name = FamilyModule.SessionCookie(preview)
                    }
                };
                foreach (var path in document.Paths.Values)
                foreach (var operation in path.Operations!.Values)
                    if (operation.Responses?.ContainsKey("401") == true)
                    {
                        operation.Security = [new OpenApiSecurityRequirement
                        {
                            [new OpenApiSecuritySchemeReference("Session", document)] = []
                        }];
                        operation.Parameters ??= [];
                        operation.Parameters.Add(new OpenApiParameter
                        {
                            In = ParameterLocation.Header,
                            Name = "X-Cookbook-Member",
                            Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uuid" }
                        });
                    }
                return Task.CompletedTask;
            });
            options.AddOperationTransformer((operation, context, _) =>
            {
                if (context.Description.HttpMethod is "POST" or "PUT" or "DELETE" or "PATCH")
                {
                    operation.Parameters ??= [];
                    operation.Parameters.Add(new OpenApiParameter
                    {
                        In = ParameterLocation.Header,
                        Name = WriteHeader,
                        Required = true,
                        Schema = new OpenApiSchema { Type = JsonSchemaType.String, Enum = ["1"] }
                    });
                }
                return Task.CompletedTask;
            });
        });
    }

    public static void UseCookbookApi(this WebApplication app, bool preview)
    {
        app.Use(async (context, next) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            var request = context.Request;
            if (preview && !FamilyModule.IsLocal(context))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
            if (request.Path.StartsWithSegments("/api") &&
                !HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method) &&
                request.Headers[WriteHeader] != "1")
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
            await next();
        });
    }
}
