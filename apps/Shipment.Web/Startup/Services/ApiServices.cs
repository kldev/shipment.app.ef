using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.OpenApi;
using Shipment.Application.Http;
using Shipment.Domain.Common;

namespace Shipment.Web.Startup.Services;

internal static class ApiServices
{
    extension(WebApplicationBuilder builder)
    {
        /// <summary>Refusals as ProblemDetails, enums as their snake_case names.</summary>
        public void AddJson()
        {
            builder.Services.AddProblemDetails();
            builder.Services.ConfigureHttpJsonOptions(o =>
            {
                // Sizes as people write them and as they are stored (S, M, L, XL); the first converter that fits wins.
                o.SerializerOptions.Converters.Add(
                    new JsonStringEnumConverter<SizeClass>(allowIntegerValues: false)
                );
                o.SerializerOptions.Converters.Add(
                    new JsonStringEnumConverter(
                        JsonNamingPolicy.SnakeCaseLower,
                        allowIntegerValues: false
                    )
                );
            });
        }

        /// <summary>The REST API's OpenAPI document (/openapi/v1.json).</summary>
        public void AddApiDocs()
        {
            builder.Services.AddOpenApi(ApiRoutes.Document, o =>
            {
                // The types of a slice are nested (CreatePartner.Command): name the schema after the slice, or every
                // slice's Command and Request would collapse into one schema.
                o.CreateSchemaReferenceId = type =>
                    type.Type is { IsNested: true, DeclaringType: { } slice }
                        ? slice.Name + type.Type.Name
                        : OpenApiOptions.CreateDefaultSchemaReferenceId(type);
                o.AddDocumentTransformer(
                    (document, _, _) =>
                    {
                        document.Info.Title = "Shipment API";
                        document.Info.Version = ApiRoutes.Document;
                        document.Info.Description =
                            "The back office of a delivery operator: partners and their pickup points, customers, catalogs, couriers and their documents, orders and picking, dispatch, tracking and billing. Every call needs the session cookie of a signed-in admin.";
                        return Task.CompletedTask;
                    }
                );
            });
        }
    }
}
