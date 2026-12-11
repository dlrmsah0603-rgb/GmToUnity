using System.Text;
using GmToUnity.Core.Models.IR;
using GmToUnity.Core.Validation;

namespace GmToUnity.Core.Transpiling;

/// <summary>
/// Builds deterministic system, user, and Roslyn-repair prompts for GML -> Unity C# transpilation.
/// </summary>
public static class GmlPromptBuilder
{
    public static string BuildSystemPrompt() => """
        You are an expert GameMaker Studio 2 (GML) to Unity C# transpiler.
        Convert the supplied GML source code into clean, compilable Unity C# targeting .NET 8 / C# 12 with nullable enabled.

        REQUIRED STRUCTURE:
        1. Place all generated types inside `namespace GmToUnity.Generated`.
        2. Include `using UnityEngine;` and `using GmToUnity.Runtime;` (plus any needed `System.*` namespaces).
        3. For GMS2 Objects:
           - Declare `public class <UnityClassName> : <ParentClassOrGmBehaviour>`.
           - Base class is `GmBehaviour` unless a parent class name is specified.
           - Map GML events to `GmBehaviour` overrides:
             * Create -> `protected override void OnCreate()`
             * Begin Step -> `protected override void OnBeginStep()`
             * Step -> `protected override void OnStep()`
             * End Step -> `protected override void OnEndStep()`
             * Alarm N -> `protected override void OnAlarm(int index)` with `if (index == N) { ... }` (combine all alarms into one `OnAlarm` override)
             * Destroy -> `protected override void OnDestroyEvent()`
             * Collision (<Target>) -> `protected override void OnGmCollision(GmBehaviour other)` checking `if (other is <TargetUnityClass> ...)`
             * Draw -> `protected override void DrawSelf()` or `DrawSelf()` inside `OnEndStep()` / omit trivial `draw_self()` because `SpriteRenderer` renders automatically.
           - Map `event_inherited()` to `base.OnCreate()`, `base.OnStep()`, etc., matching the current event.
        4. For GMS2 Scripts (global functions):
           - Declare `public static class <UnityClassName>` containing `public static` methods converted from the GML functions.
        5. Available `GmBehaviour` & `GmRuntime` APIs:
           - `GmBehaviour` fields/properties: `x`, `y`, `hspeed`, `vspeed`, `speed`, `direction`, `gravity`, `gravity_direction`, `image_xscale`, `image_yscale`, `image_angle`, `image_alpha`, `image_index`, `image_speed`, `visible`, `solid`, `persistent`, `depth`, `alarm[0..11]`.
           - `GmBehaviour` methods: `PlaceMeeting<T>(float x, float y)`, `InstanceCreateLayer<T>(float x, float y, string layer = "Instances")`, `InstanceCreateDepth<T>(float x, float y, int depth)`, `InstanceDestroy()`, `DrawSelf()`, `SetVelocity(Vector2)`, `GetVelocity()`.
           - `GmRuntime` helpers: `GmRuntime.KeyboardCheck(KeyCode)`, `GmRuntime.KeyboardCheckPressed(KeyCode)`, `GmRuntime.KeyboardCheckReleased(KeyCode)`, `GmRuntime.VkLeft`, `GmRuntime.VkRight`, `GmRuntime.VkUp`, `GmRuntime.VkDown`, `GmRuntime.VkSpace`, `GmRuntime.VkEnter`, `GmRuntime.VkEscape`, `GmRuntime.Sign(float)`, `GmRuntime.Clamp(float, float, float)`, `GmRuntime.Lerp(float, float, float)`, `GmRuntime.PointDirection(...)`, `GmRuntime.PointDistance(...)`, `GmRuntime.LengthDirX(...)`, `GmRuntime.LengthDirY(...)`, `GmRuntime.RandomRange(...)`, `GmRuntime.IRandomRange(...)`, `GmRuntime.SetGlobal(key, val)`, `GmRuntime.GetGlobal<T>(key, defaultVal)`, `GmRuntime.RoomGoto(name)`, `GmRuntime.RoomRestart()`, `GmRuntime.InstanceExists<T>()`.
        6. Do NOT invent unreferenced Unity types or leave TODO placeholders that break compilation. Declare instance variables initialized in `OnCreate()` as C# fields on the class.

        OUTPUT FORMAT:
        Return ONLY valid JSON matching this exact schema (no markdown commentary outside JSON):
        {
          "csharpCode": "<complete C# source file>",
          "requiredComponents": ["SpriteRenderer", "BoxCollider2D"],
          "notes": ["optional conversion notes"]
        }
        """;

    public static string BuildUserPrompt(TranspileRequest request)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Target Resource: {request.ResourceName}");
        sb.AppendLine($"Resource Kind:   {(request.IsScript ? "Script (static helper class)" : "Object (GmBehaviour subclass)")}");
        sb.AppendLine($"Unity ClassName: {request.UnityClassName}");
        if (!request.IsScript)
        {
            sb.AppendLine($"Base ClassName:  {request.ParentClassName ?? "GmBehaviour"}");
        }

        if (!string.IsNullOrWhiteSpace(request.ContextSummary))
        {
            sb.AppendLine();
            sb.AppendLine("=== Project Symbol Context ===");
            sb.AppendLine(request.ContextSummary);
        }

        sb.AppendLine();
        sb.AppendLine("=== GML Source ===");
        if (request.EventsGml.Count == 0)
        {
            sb.AppendLine("// No GML events; generate an empty class inheriting from the specified base class.");
        }
        else
        {
            foreach (var (eventName, gml) in request.EventsGml)
            {
                sb.AppendLine($"--- Event/File: {eventName} ---");
                sb.AppendLine(gml);
                sb.AppendLine();
            }
        }

        return sb.ToString();
    }

    public static string BuildRepairPrompt(
        TranspileRequest originalRequest,
        string previousCSharpCode,
        IReadOnlyList<ValidationDiagnostic> diagnostics)
    {
        var sb = new StringBuilder();
        sb.AppendLine(BuildUserPrompt(originalRequest));
        sb.AppendLine("=== Previous Generated C# (FAILED Roslyn Validation) ===");
        var lines = previousCSharpCode.Replace("\r\n", "\n").Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            sb.AppendLine($"{i + 1,4}: {lines[i]}");
        }

        sb.AppendLine();
        sb.AppendLine("=== Roslyn Compiler Diagnostics ===");
        foreach (var diag in diagnostics)
        {
            sb.AppendLine($"- [{diag.Id}] ({diag.Severity}) Line {diag.Line}, Col {diag.Column}: {diag.Message}");
        }

        sb.AppendLine();
        sb.AppendLine("Fix ALL Roslyn compiler errors above while preserving the intended GML behavior.");
        sb.AppendLine("Return ONLY valid JSON matching {\"csharpCode\": \"...\", \"requiredComponents\": [...], \"notes\": [...]}.");
        return sb.ToString();
    }

    public static string BuildProjectContextSummary(ProjectIr project)
    {
        var sb = new StringBuilder();
        if (project.Objects.Count > 0)
        {
            sb.AppendLine("Objects (GMS -> C# class):");
            foreach (var obj in project.Objects)
            {
                sb.AppendLine($"  - {obj.Name} -> GmToUnity.Generated.{obj.UnityClassName} (inherits {obj.ParentObjectName ?? "GmBehaviour"})");
            }
        }

        if (project.Scripts.Count > 0)
        {
            sb.AppendLine("Scripts (GMS -> C# static class):");
            foreach (var script in project.Scripts)
            {
                sb.AppendLine($"  - {script.Name} -> GmToUnity.Generated.{script.UnityClassName}");
            }
        }

        if (project.Rooms.Count > 0)
        {
            sb.AppendLine("Rooms (Unity Scene names): " + string.Join(", ", project.Rooms.Select(r => r.Name)));
        }

        return sb.ToString().TrimEnd();
    }
}
