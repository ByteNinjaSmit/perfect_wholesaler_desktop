using System.Reflection;

namespace POS.Client.Tests.Views;

/// <summary>Builds a row of any model type for layout tests: every settable property gets a sample value.</summary>
internal static class SampleRows
{
    /// <param name="valueFor">Sample for a property, given its owner type, name and (non-nullable) type; null leaves it.</param>
    public static object Fill(Type type, Func<Type, string, Type, object?> valueFor, int depth = 0)
    {
        var item = Activator.CreateInstance(type)!;
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.SetMethod is not { IsPublic: true } || property.GetIndexParameters().Length > 0) continue;
            var kind = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
            var value = valueFor(type, property.Name, kind);
            if (value == null && depth < 1 && kind.IsClass && !kind.IsAbstract && kind.Namespace == "POS.Client.Models"
                && kind.GetConstructor(Type.EmptyTypes) != null)
                value = Fill(kind, valueFor, depth + 1);
            if (value != null) property.SetValue(item, value);
        }
        return item;
    }
}
