using System.Text;

namespace GmToUnity.Core.Transpiling;

/// <summary>
/// Deterministic offline LLM transpiler for dry-run pipeline verification without external API calls.
/// Produces clean, Roslyn-compilable C# stubs matching the requested script, object, or room bootstrapper shape.
/// </summary>
public sealed class MockLlmTranspiler : ILlmTranspiler
{
    public string ProviderName => "Mock (Dry-Run)";

    public Task<TranspileResult> TranspileAsync(TranspileRequest request, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        string code;
        IReadOnlyList<string> requiredComponents;

        if (request.IsShader)
        {
            code = ShaderStubGenerator.BuildFallbackShader(request.ResourceName, request.UnityClassName, isFallbackStub: false);
            requiredComponents = [];
        }
        else if (request.IsScript)
        {
            code = BuildScriptCode(request);
            requiredComponents = [];
        }
        else if (string.Equals(request.ParentClassName, "MonoBehaviour", StringComparison.Ordinal))
        {
            code = BuildRoomBootstrapperCode(request);
            requiredComponents = [];
        }
        else
        {
            code = BuildObjectCode(request);
            requiredComponents = ["SpriteRenderer", "BoxCollider2D"];
        }

        return Task.FromResult(new TranspileResult(
            Success: true,
            CSharpCode: code,
            RequiredComponents: requiredComponents,
            Notes: ["Generated deterministically by MockLlmTranspiler (dry-run)."]));
    }

    private static string BuildScriptCode(TranspileRequest request)
    {
        var sb = new StringBuilder();
        sb.AppendLine("using UnityEngine;");
        sb.AppendLine("using GmToUnity.Runtime;");
        sb.AppendLine();
        sb.AppendLine("namespace GmToUnity.Generated");
        sb.AppendLine("{");
        sb.AppendLine($"    // Dry-run stub for GMS2 script '{SanitizeComment(request.ResourceName)}'");
        foreach (var key in request.EventsGml.Keys)
        {
            sb.AppendLine($"    // Source: {SanitizeComment(key)}");
        }
        sb.AppendLine($"    public static class {request.UnityClassName}");
        sb.AppendLine("    {");
        sb.AppendLine("        public static void ExecuteStub()");
        sb.AppendLine("        {");
        sb.AppendLine("        }");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    private static string BuildRoomBootstrapperCode(TranspileRequest request)
    {
        var sb = new StringBuilder();
        sb.AppendLine("using UnityEngine;");
        sb.AppendLine("using GmToUnity.Runtime;");
        sb.AppendLine();
        sb.AppendLine("namespace GmToUnity.Generated");
        sb.AppendLine("{");
        sb.AppendLine($"    // Dry-run room creation code bootstrapper for GMS2 room '{SanitizeComment(request.ResourceName)}'");
        foreach (var key in request.EventsGml.Keys)
        {
            sb.AppendLine($"    // Source: {SanitizeComment(key)}");
        }
        sb.AppendLine($"    public class {request.UnityClassName} : MonoBehaviour");
        sb.AppendLine("    {");
        sb.AppendLine("        private void Start()");
        sb.AppendLine("        {");
        sb.AppendLine("        }");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    private static string BuildObjectCode(TranspileRequest request)
    {
        var baseClass = string.IsNullOrWhiteSpace(request.ParentClassName)
            ? "GmBehaviour"
            : request.ParentClassName;

        var hasCreate = false;
        var hasBeginStep = false;
        var hasStep = false;
        var hasEndStep = false;
        var hasAlarm = false;
        var hasDestroy = false;
        var hasCollision = false;
        var hasDraw = false;

        foreach (var key in request.EventsGml.Keys)
        {
            if (key.StartsWith("Create", StringComparison.OrdinalIgnoreCase))
            {
                hasCreate = true;
            }
            else if (key.StartsWith("Begin Step", StringComparison.OrdinalIgnoreCase))
            {
                hasBeginStep = true;
            }
            else if (key.StartsWith("Step", StringComparison.OrdinalIgnoreCase))
            {
                hasStep = true;
            }
            else if (key.StartsWith("End Step", StringComparison.OrdinalIgnoreCase))
            {
                hasEndStep = true;
            }
            else if (key.StartsWith("Alarm", StringComparison.OrdinalIgnoreCase))
            {
                hasAlarm = true;
            }
            else if (key.StartsWith("Destroy", StringComparison.OrdinalIgnoreCase))
            {
                hasDestroy = true;
            }
            else if (key.StartsWith("Collision", StringComparison.OrdinalIgnoreCase))
            {
                hasCollision = true;
            }
            else if (key.StartsWith("Draw", StringComparison.OrdinalIgnoreCase))
            {
                hasDraw = true;
            }
        }

        var sb = new StringBuilder();
        sb.AppendLine("using UnityEngine;");
        sb.AppendLine("using GmToUnity.Runtime;");
        sb.AppendLine();
        sb.AppendLine("namespace GmToUnity.Generated");
        sb.AppendLine("{");
        sb.AppendLine($"    // Dry-run stub for GMS2 object '{SanitizeComment(request.ResourceName)}'");
        sb.AppendLine($"    public class {request.UnityClassName} : {baseClass}");
        sb.AppendLine("    {");

        var wroteMember = false;
        if (hasCreate)
        {
            sb.AppendLine("        protected override void OnCreate() { base.OnCreate(); }");
            wroteMember = true;
        }
        if (hasBeginStep)
        {
            sb.AppendLine("        protected override void OnBeginStep() { base.OnBeginStep(); }");
            wroteMember = true;
        }
        if (hasStep)
        {
            sb.AppendLine("        protected override void OnStep() { base.OnStep(); }");
            wroteMember = true;
        }
        if (hasEndStep)
        {
            sb.AppendLine("        protected override void OnEndStep() { base.OnEndStep(); }");
            wroteMember = true;
        }
        if (hasAlarm)
        {
            sb.AppendLine("        protected override void OnAlarm(int index) { base.OnAlarm(index); }");
            wroteMember = true;
        }
        if (hasDestroy)
        {
            sb.AppendLine("        protected override void OnDestroyEvent() { base.OnDestroyEvent(); }");
            wroteMember = true;
        }
        if (hasCollision)
        {
            sb.AppendLine("        protected override void OnGmCollision(GmBehaviour other) { base.OnGmCollision(other); }");
            wroteMember = true;
        }
        if (hasDraw)
        {
            sb.AppendLine("        protected override void DrawSelf() { base.DrawSelf(); }");
            wroteMember = true;
        }

        if (!wroteMember)
        {
            sb.AppendLine("        // No mapped GML events.");
        }

        sb.AppendLine("    }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    private static string SanitizeComment(string text) =>
        text.Replace("\r", " ").Replace("\n", " ");
}
