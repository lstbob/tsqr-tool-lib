using System.Text.Json;

namespace TSQR.ToolLibrary.E2E.Support;

public static class JsonValues
{
    public static bool TryResolve(JsonElement root, string path, out JsonElement element)
    {
        element = root;
        if (path == "$")
        {
            return true;
        }

        foreach (var segment in path.Split('.'))
        {
            if (element.ValueKind == JsonValueKind.Object && element.TryGetProperty(segment, out var child))
            {
                element = child;
            }
            else if (element.ValueKind == JsonValueKind.Array
                     && int.TryParse(segment, out var index)
                     && index >= 0
                     && index < element.GetArrayLength())
            {
                element = element[index];
            }
            else
            {
                return false;
            }
        }

        return true;
    }

    public static int ReadId(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Number)
        {
            return element.GetInt32();
        }

        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (string.Equals(property.Name, "value", StringComparison.OrdinalIgnoreCase))
                {
                    return ReadId(property.Value);
                }
            }
        }

        throw new InvalidOperationException($"The JSON value {element.GetRawText()} is not an id.");
    }

    public static string AsText(JsonElement element) =>
        element.ValueKind == JsonValueKind.String ? element.GetString()! : element.GetRawText();
}
