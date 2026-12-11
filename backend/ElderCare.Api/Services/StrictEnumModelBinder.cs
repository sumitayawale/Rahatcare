using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace ElderCare.Api.Services;

/// <summary>
/// CR-017: enum values in query strings and routes (e.g. /api/services?category=Bathing) must be one of the defined
/// names, written exactly. MVC's default binder also accepts numbers ("99", "2") and any letter case, so undefined
/// or numeric values would slip through. Invalid values become a model error, which [ApiController] turns into 400.
/// JSON bodies are already strict (JsonStringEnumConverter without integers, CR-001).
/// </summary>
public class StrictEnumModelBinder(Type enumType, bool nullable) : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext ctx)
    {
        var result = ctx.ValueProvider.GetValue(ctx.ModelName);
        if (result == ValueProviderResult.None) return Task.CompletedTask; // not supplied: default / null
        ctx.ModelState.SetModelValue(ctx.ModelName, result);
        var text = result.FirstValue?.Trim();
        if (string.IsNullOrEmpty(text) && nullable)
        {
            ctx.Result = ModelBindingResult.Success(null);
            return Task.CompletedTask;
        }
        var name = Enum.GetNames(enumType).FirstOrDefault(n => n == text); // exact, defined names only
        if (name is null)
        {
            ctx.ModelState.TryAddModelError(ctx.ModelName,
                $"'{text}' is not a valid {ctx.ModelName}. Use one of: {string.Join(", ", Enum.GetNames(enumType))}.");
            return Task.CompletedTask;
        }
        ctx.Result = ModelBindingResult.Success(Enum.Parse(enumType, name));
        return Task.CompletedTask;
    }
}

public class StrictEnumModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context)
    {
        if (context.BindingInfo.BindingSource is { } source && source != BindingSource.Query && source != BindingSource.Path)
            return null;
        var type = context.Metadata.ModelType;
        var underlying = Nullable.GetUnderlyingType(type);
        if ((underlying ?? type).IsEnum) return new StrictEnumModelBinder(underlying ?? type, underlying is not null);
        return null;
    }
}
