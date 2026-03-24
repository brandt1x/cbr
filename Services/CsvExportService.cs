using System.Reflection;
using System.Text;

namespace FleetOps.Services;

public sealed class CsvExportService
{
    public async Task<string> ExportAsync<T>(string filePrefix, IEnumerable<T> items)
    {
        var exportDirectory = Path.Combine(AppContext.BaseDirectory, "Exports");
        Directory.CreateDirectory(exportDirectory);

        var fileName = $"{filePrefix}_{DateTime.Now:yyyyMMdd_HHmmss}.csv";
        var filePath = Path.Combine(exportDirectory, fileName);
        var rows = items.ToList();
        var properties = typeof(T)
            .GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(p => p.CanRead && IsSimpleType(p.PropertyType))
            .ToList();

        var builder = new StringBuilder();
        builder.AppendLine(string.Join(",", properties.Select(p => Escape(p.Name))));

        foreach (var row in rows)
        {
            builder.AppendLine(string.Join(",", properties.Select(p => Escape(p.GetValue(row)))));
        }

        await File.WriteAllTextAsync(filePath, builder.ToString());
        return filePath;
    }

    private static bool IsSimpleType(Type type)
    {
        var targetType = Nullable.GetUnderlyingType(type) ?? type;
        return targetType.IsPrimitive
               || targetType.IsEnum
               || targetType == typeof(string)
               || targetType == typeof(decimal)
               || targetType == typeof(DateTime)
               || targetType == typeof(Guid);
    }

    private static string Escape(object? value)
    {
        var text = value?.ToString() ?? string.Empty;
        return $"\"{text.Replace("\"", "\"\"")}\"";
    }
}
