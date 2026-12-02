using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi.Models;

namespace ChoppBook.Api.Infrastructure;

/// <summary>Documenta o esquema de autenticação Bearer (JWT) no OpenAPI.</summary>
public sealed class BearerSecuritySchemeTransformer : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        document.Info.Title = "ChoppBook API";
        document.Info.Description = "API do clube do livro ChoppBook.";

        var scheme = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            In = ParameterLocation.Header,
            Description = "Informe o access token retornado por /api/auth/login."
        };

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes["Bearer"] = scheme;

        var requirement = new OpenApiSecurityRequirement
        {
            [new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }] = []
        };
        document.SecurityRequirements.Add(requirement);
        return Task.CompletedTask;
    }
}
