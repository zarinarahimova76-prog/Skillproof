using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace SkillProof.Api.Infrastructure;

/// <summary>
/// Добавляет в Swagger успешный ответ по типу <c>ActionResult&lt;T&gt;</c>: общий атрибут ProducesResponseType(401) на базовом контроллере
/// отключает автоматический вывод типа, из-за чего клиенты (в т.ч. сгенерированный TypeScript-клиент) не видели типов ответов.
/// </summary>
public sealed class SuccessResponseTypeFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (context.ApiDescription.ActionDescriptor is not ControllerActionDescriptor action) return;
        if (operation.Responses is null) return;
        if (operation.Responses.Keys.Any(k => k.StartsWith('2'))) return;

        var type = action.MethodInfo.ReturnType;
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>)) type = type.GetGenericArguments()[0];
        if (!type.IsGenericType || type.GetGenericTypeDefinition() != typeof(ActionResult<>))
        {
            if (type == typeof(IActionResult) || type == typeof(ActionResult)) return;
            operation.Responses["200"] = new OpenApiResponse { Description = "OK" };
            return;
        }

        var payload = type.GetGenericArguments()[0];
        var schema = context.SchemaGenerator.GenerateSchema(payload, context.SchemaRepository);
        operation.Responses["200"] = new OpenApiResponse
        {
            Description = "OK",
            Content = new Dictionary<string, OpenApiMediaType> { ["application/json"] = new OpenApiMediaType { Schema = schema } }
        };
    }
}

/// <summary>Читаемые идентификаторы схем: Features.X.Dto, а для generic — PagedResultOfTaskListItemDto.</summary>
public static class SwaggerSchemaIds
{
    public static string For(Type t)
    {
        if (t.IsGenericType)
        {
            var name = t.Name[..t.Name.IndexOf('`')];
            return name + "Of" + string.Join("And", t.GetGenericArguments().Select(a => For(a).Split('.').Last()));
        }
        return (t.FullName ?? t.Name).Replace("SkillProof.Application.Features.", "").Replace("SkillProof.Domain.Enums.", "Enums.").Replace('+', '.');
    }
}

/// <summary>
/// Помечает в схеме обязательными все свойства, не допускающие null (по аннотациям nullable C#),
/// чтобы сгенерированный клиент не считал все поля необязательными.
/// </summary>
public sealed class NonNullableRequiredSchemaFilter : ISchemaFilter
{
    private static readonly System.Reflection.NullabilityInfoContext Nullability = new();

    public void Apply(IOpenApiSchema schema, SchemaFilterContext context)
    {
        if (schema is not OpenApiSchema concrete || concrete.Properties is null || concrete.Properties.Count == 0) return;
        var type = context.Type;
        if (type.IsEnum || type.IsPrimitive || type == typeof(string)) return;

        foreach (var prop in type.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
        {
            var name = System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(prop.Name);
            if (!concrete.Properties.ContainsKey(name)) continue;
            var nullable = Nullable.GetUnderlyingType(prop.PropertyType) is not null
                           || (!prop.PropertyType.IsValueType && Nullability.Create(prop).ReadState != System.Reflection.NullabilityState.NotNull);
            if (!nullable) (concrete.Required ??= new HashSet<string>()).Add(name);
        }
    }
}
