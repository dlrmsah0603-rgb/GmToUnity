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
             * Left Pressed / Mouse Click on object -> `private void OnMouseDown()` (NEVER use `PlaceMeeting<SelfClass>(x, y)` to check mouse clicks; `PlaceMeeting` excludes `this.gameObject` and is always false)
             * Draw -> `protected override void DrawSelf()` or `DrawSelf()` inside `OnEndStep()` / omit trivial `draw_self()` because `SpriteRenderer` renders automatically.
           - Map `event_inherited()` to `base.OnCreate()`, `base.OnStep()`, etc., matching the current event.
        4. For GMS2 Scripts (global functions):
           - Declare `public static class <UnityClassName>` containing `public static` methods converted from the GML functions.
        5. For Room Creation Code bootstrappers (when Base ClassName is `MonoBehaviour`):
           - Declare `public class <UnityClassName> : MonoBehaviour` and run initialization logic inside `private void Start()`.
        6. Available `GmBehaviour` & `GmRuntime` APIs:
           - `GmBehaviour` lifecycle overrides (`protected virtual`): `OnCreate()`, `OnBeginStep()`, `OnStep()`, `OnEndStep()`, `OnAlarm(int index)`, `OnDestroyEvent()`, `OnGmCollision(GmBehaviour other)`, `DrawSelf()`.
           - `GmBehaviour` fields/properties: `x`, `y`, `hspeed`, `vspeed`, `speed`, `direction`, `gravity`, `gravity_direction`, `image_xscale`, `image_yscale`, `image_angle`, `image_alpha`, `image_index`, `image_speed`, `visible`, `solid`, `persistent`, `depth`, `alarm[0..11]`.
           - `GmBehaviour` public methods (usable from both Object subclasses and static Scripts): `PlaceMeeting<T>(float x, float y)`, `InstanceCreateLayer<T>(float x, float y, string layer = "Instances")`, `InstanceCreateDepth<T>(float x, float y, int depth)`, `InstanceDestroy()`, `SetVelocity(Vector2)`, `GetVelocity()`, `DistanceToPoint(float x, float y)`, `DistanceToObject<T>()`, `DistanceToObject(GmBehaviour? other)`, `MoveTowardsPoint(float x, float y, float speed)`, `MotionSet(float dirDeg, float speed)`, `MotionAdd(float dirDeg, float speed)`.
           - `GmRuntime` helpers:
             * Input: `GmRuntime.KeyboardCheck(KeyCode)`, `GmRuntime.KeyboardCheckPressed(KeyCode)`, `GmRuntime.KeyboardCheckReleased(KeyCode)`, `GmRuntime.MouseCheckButton(int)`, `GmRuntime.MouseCheckButtonPressed(int)`, `GmRuntime.MouseCheckButtonReleased(int)`, `GmRuntime.VkLeft`, `GmRuntime.VkRight`, `GmRuntime.VkUp`, `GmRuntime.VkDown`, `GmRuntime.VkSpace`, `GmRuntime.VkEnter`, `GmRuntime.VkEscape`, `GmRuntime.VkShift`, `GmRuntime.VkControl`, `GmRuntime.VkAlt`.
             * Math & RNG: `GmRuntime.Sign(float)`, `GmRuntime.Clamp(float, float, float)`, `GmRuntime.Lerp(float, float, float)`, `GmRuntime.PointDistance(float x1, float y1, float x2, float y2)`, `GmRuntime.PointDirection(float x1, float y1, float x2, float y2)`, `GmRuntime.LengthDirX(float len, float dirDeg)`, `GmRuntime.LengthDirY(float len, float dirDeg)`, `GmRuntime.RandomRange(float min, float max)`, `GmRuntime.IRandomRange(int minInclusive, int maxInclusive)`, `GmRuntime.Choose<T>(params T[] items)`, `GmRuntime.GmsYToUnityY(float gmsY, float pixelsPerUnit)`.
             * Globals & Rooms: `GmRuntime.SetGlobal(string key, object? value)`, `GmRuntime.GetGlobal<T>(string key, T defaultValue = default!)`, `GmRuntime.RoomGoto(string sceneName)`, `GmRuntime.RoomRestart()`, `GmRuntime.RoomGotoNext()`.
             * Instances & Audio: `GmRuntime.InstanceExists<T>()`, `GmRuntime.InstanceNumber<T>()`, `GmRuntime.InstanceNearest<T>(float x, float y)`, `GmRuntime.AudioPlaySound(AudioSource? source, AudioClip? clip, float volume = 1f)`, `GmRuntime.AudioPlaySound(string soundName, float volume = 1f, bool loop = false)`, `GmRuntime.AudioStopAll()`, `GmRuntime.GetSound(string soundName)`.
             * Draw & Text (inside `OnGUI()`): `GmRuntime.DrawSetColor(Color)`, `GmRuntime.DrawSetAlpha(float)`, `GmRuntime.DrawText(float screenX, float screenY, string? text)`.
             * Data Structures (`ds_list` / `ds_map`): `GmRuntime.DsListCreate<T>()`, `GmRuntime.DsListAdd`, `GmRuntime.DsListFindValue`, `GmRuntime.DsListFindIndex`, `GmRuntime.DsListSize`, `GmRuntime.DsListDelete`, `GmRuntime.DsListClear`, `GmRuntime.DsListDestroy`, `GmRuntime.DsMapCreate()`, `GmRuntime.DsMapCreate<TKey, TValue>()`, `GmRuntime.DsMapSet`, `GmRuntime.DsMapFindValue`, `GmRuntime.DsMapExists`, `GmRuntime.DsMapDelete`, `GmRuntime.DsMapSize`, `GmRuntime.DsMapClear`, `GmRuntime.DsMapDestroy`.
             * Camera / View (`view_camera`): `GmRuntime.ViewCamera(int index = 0)`, `GmRuntime.CameraGetViewX(Camera?)`, `GmRuntime.CameraGetViewY(Camera?)`, `GmRuntime.CameraGetViewWidth(Camera?)`, `GmRuntime.CameraGetViewHeight(Camera?)`, `GmRuntime.CameraSetViewPos(Camera?, float x, float y)`, `GmRuntime.CameraSetViewSize(Camera?, float width, float height)`.
             * Animation Curves (`animcurve_channel_evaluate`): `GmRuntime.AnimCurveChannelEvaluate(GmAnimCurveAsset? asset, string channelName, float pos)`, `GmRuntime.AnimCurveChannelEvaluate(GmAnimCurveAsset? asset, int channelIndex, float pos)`, `GmRuntime.AnimCurveChannelEvaluate(string curveName, string channelName, float pos)`, `GmRuntime.AnimCurveChannelEvaluate(string curveName, int channelIndex, float pos)`, `GmRuntime.AnimCurveChannelEvaluate(AnimationCurve? curve, float pos)`, `GmRuntime.GetAnimCurve(string curveName)`.
        7. COORDINATE SYSTEM & UNITS (CRITICAL):
           - GMS2 uses a **Y-Down pixel** coordinate system; Unity uses **Y-Up world units** scaled by the project's `PPU` (Pixels Per Unit, given in Project Symbol Context; default `32f`).
           - ALWAYS divide pixel offsets, distances, speeds, and grid steps by `PPU` (e.g. `const float Ppu = 32f;` or the exact project PPU).
           - ALWAYS invert the Y sign for vertical movement, vertical speed, gravity, and vertical collision offsets:
             * GMS2 `y += -100;` (move UP 100px) -> Unity `y += 100f / Ppu;`
             * GMS2 `y += 100;` (move DOWN 100px) -> Unity `y += -100f / Ppu;`
             * GMS2 `x += 100;` (move RIGHT 100px) -> Unity `x += 100f / Ppu;`
             * GMS2 `y = 448;` (ABSOLUTE Y assignment) -> Unity `y = GmRuntime.GmsYToUnityY(448f, Ppu);` (NEVER write `y = -448f / Ppu;`, which places the object off-screen below the camera)
             * GMS2 `instance_place(x + dx, y + dy, obj_wall)` -> Unity `PlaceMeeting<ObjWall>(x + (dx / Ppu), y - (dy / Ppu))`
           - When converting GMS2 `Key Press` / `Key Release` / `Keyboard` events, map Windows virtual key codes:
             * `37` -> `GmRuntime.VkLeft`, `38` -> `GmRuntime.VkUp`, `39` -> `GmRuntime.VkRight`, `40` -> `GmRuntime.VkDown`
             * `32` -> `GmRuntime.VkSpace`, `13` -> `GmRuntime.VkEnter`, `27` -> `GmRuntime.VkEscape`
           - For GMS2 DnD (`/// @DnDAction`) comments, convert the resulting GML logic faithfully while omitting redundant comment metadata.
        8. Do NOT invent unreferenced Unity types or leave TODO placeholders that break compilation. Declare instance variables initialized in `OnCreate()` as C# fields on the class.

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
        sb.AppendLine($"PixelsPerUnit (PPU): {project.Options.PixelsPerUnit:0.##}f (1 Unity unit = {project.Options.PixelsPerUnit:0.##} GMS2 pixels; convert dx -> dx/PPU, dy -> -dy/PPU)");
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

        if (project.Sounds.Count > 0)
        {
            sb.AppendLine("Sounds (use with GmRuntime.AudioPlaySound(\"<name>\")): " + string.Join(", ", project.Sounds.Select(s => s.Name)));
        }

        if (project.Paths.Count > 0)
        {
            sb.AppendLine("Paths: " + string.Join(", ", project.Paths.Select(p => p.Name)));
        }

        if (project.AnimCurves.Count > 0)
        {
            sb.AppendLine("AnimCurves (use with GmRuntime.AnimCurveChannelEvaluate): " + string.Join(", ", project.AnimCurves.Select(c => c.Name)));
        }

        if (project.Sequences.Count > 0)
        {
            sb.AppendLine("Sequences: " + string.Join(", ", project.Sequences.Select(s => s.Name)));
        }

        if (project.Shaders.Count > 0)
        {
            sb.AppendLine("Shaders: " + string.Join(", ", project.Shaders.Select(s => s.Name)));
        }

        return sb.ToString().TrimEnd();
    }

    public static string BuildShaderSystemPrompt() => """
        You are an expert GameMaker Studio 2 (GLSL ES) to Unity ShaderLab / HLSL (.shader) transpiler.
        Convert the supplied GMS2 vertex (.vsh) and fragment (.fsh) GLSL ES shaders into a single valid Unity 2D Sprite-compatible ShaderLab/HLSL `.shader` file.

        REQUIRED STRUCTURE:
        1. Declare `Shader "GmToUnity/<ResourceName>"` at the top.
        2. Include a `Properties` block with `[PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}`, `_Color ("Tint", Color) = (1,1,1,1)`, and any custom GLSL uniforms mapped to Unity ShaderLab properties.
        3. Include a `SubShader` block with 2D transparent tags (`"Queue"="Transparent"`, `"RenderType"="Transparent"`, `Cull Off`, `Lighting Off`, `ZWrite Off`, `Blend SrcAlpha OneMinusSrcAlpha`).
        4. Include a `Pass` block containing a matched `CGPROGRAM`...`ENDCG` (or `HLSLPROGRAM`...`ENDHLSL`) block with `#pragma vertex vert` and `#pragma fragment frag`.
        5. Map GMS2 GLSL ES symbols to Unity HLSL/CG:
           - `in_Position` -> `float4 vertex : POSITION`
           - `in_Colour` -> `float4 color : COLOR`
           - `in_TextureCoord` -> `float2 texcoord : TEXCOORD0`
           - `gm_Matrices[MATRIX_WORLD_VIEW_PROJECTION]` -> `UnityObjectToClipPos(...)`
           - `gm_BaseTexture` -> `_MainTex`
           - `texture2D(gm_BaseTexture, uv)` -> `tex2D(_MainTex, uv)`
           - `vec2`/`vec3`/`vec4` -> `float2`/`float3`/`float4`, `mix` -> `lerp`, `fract` -> `frac`, `mod` -> `fmod`
           - `gl_FragColor = ...;` -> `return ...;` (with `: SV_Target`)

        OUTPUT FORMAT:
        Return ONLY valid JSON matching this exact schema (place the full `.shader` text in `csharpCode`):
        {
          "csharpCode": "<complete Unity .shader file>",
          "requiredComponents": [],
          "notes": ["optional conversion notes"]
        }
        """;

    public static string BuildShaderUserPrompt(TranspileRequest request)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Target GMS2 Shader: {request.ResourceName}");
        sb.AppendLine($"Unity Shader Name:  {request.UnityClassName}");
        sb.AppendLine();
        sb.AppendLine("=== GMS2 GLSL ES Sources ===");
        if (request.EventsGml.Count == 0)
        {
            sb.AppendLine("// No .vsh/.fsh source provided; generate a standard 2D sprite passthrough Unity shader.");
        }
        else
        {
            foreach (var (fileName, source) in request.EventsGml)
            {
                sb.AppendLine($"--- {fileName} ---");
                sb.AppendLine(source);
                sb.AppendLine();
            }
        }

        return sb.ToString();
    }

    public static string BuildShaderRepairPrompt(
        TranspileRequest originalRequest,
        string previousShaderCode,
        IReadOnlyList<ValidationDiagnostic> diagnostics)
    {
        var sb = new StringBuilder();
        sb.AppendLine(BuildShaderUserPrompt(originalRequest));
        sb.AppendLine("=== Previous Generated Unity .shader (FAILED Structure Validation) ===");
        var lines = previousShaderCode.Replace("\r\n", "\n").Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            sb.AppendLine($"{i + 1,4}: {lines[i]}");
        }

        sb.AppendLine();
        sb.AppendLine("=== Shader Structure Diagnostics ===");
        foreach (var diag in diagnostics)
        {
            sb.AppendLine($"- [{diag.Id}] ({diag.Severity}) Line {diag.Line}: {diag.Message}");
        }

        sb.AppendLine();
        sb.AppendLine("Fix ALL structural errors above and return ONLY valid JSON matching {\"csharpCode\": \"...\", \"requiredComponents\": [], \"notes\": [...]}.");
        return sb.ToString();
    }
}
