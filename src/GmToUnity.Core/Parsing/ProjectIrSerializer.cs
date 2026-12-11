using System.Text.Json;
using System.Text.Json.Serialization;
using GmToUnity.Core.Models.IR;

namespace GmToUnity.Core.Parsing;

public static class ProjectIrSerializer
{
    public static JsonSerializerOptions Options { get; } = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static string Serialize(ProjectIr project) =>
        JsonSerializer.Serialize(project, Options);

    public static void WriteToFile(ProjectIr project, string outputPath)
    {
        var fullPath = Path.GetFullPath(outputPath);
        var dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllText(fullPath, Serialize(project));
    }

    public static ProjectIr Deserialize(string json) =>
        JsonSerializer.Deserialize<ProjectIr>(json, Options)
        ?? throw new InvalidDataException("Failed to deserialize ProjectIr JSON.");
}
