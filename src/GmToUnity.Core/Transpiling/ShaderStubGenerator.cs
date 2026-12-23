using GmToUnity.Core.Models.IR;

namespace GmToUnity.Core.Transpiling;

/// <summary>
/// Generates a clean, compilable Unity 2D Sprite-compatible ShaderLab/HLSL fallback stub
/// for GMS2 shaders that have not been transpiled or failed shader structure validation.
/// </summary>
public static class ShaderStubGenerator
{
    public static string BuildFallbackShader(ShaderIr shader)
    {
        ArgumentNullException.ThrowIfNull(shader);
        var unityShaderName = string.IsNullOrWhiteSpace(shader.UnityShaderName)
            ? $"GmToUnity/{SanitizeShaderLabel(shader.Name)}"
            : SanitizeShaderLabel(shader.UnityShaderName);

        return BuildFallbackShader(shader.Name, unityShaderName, isFallbackStub: true);
    }

    public static string BuildFallbackShader(string resourceName, string unityShaderName, bool isFallbackStub = true)
    {
        var safeName = SanitizeShaderLabel(string.IsNullOrWhiteSpace(unityShaderName) ? $"GmToUnity/{resourceName}" : unityShaderName);
        var safeResource = SanitizeComment(string.IsNullOrWhiteSpace(resourceName) ? "UnnamedShader" : resourceName);
        var headerNote = isFallbackStub
            ? $"// Fallback Unity ShaderLab/HLSL stub for GMS2 shader '{safeResource}'."
            : $"// Dry-run Unity ShaderLab/HLSL shader generated for GMS2 shader '{safeResource}'.";

        return $$"""
            {{headerNote}}
            // Original GLSL ES sources (if present) are exported alongside as .vsh.txt / .fsh.txt.
            Shader "{{safeName}}"
            {
                Properties
                {
                    [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
                    _Color ("Tint", Color) = (1,1,1,1)
                }

                SubShader
                {
                    Tags
                    {
                        "Queue"="Transparent"
                        "IgnoreProjector"="True"
                        "RenderType"="Transparent"
                        "PreviewType"="Plane"
                        "CanUseSpriteAtlas"="True"
                    }

                    Cull Off
                    Lighting Off
                    ZWrite Off
                    Blend SrcAlpha OneMinusSrcAlpha

                    Pass
                    {
                        CGPROGRAM
                        #pragma vertex vert
                        #pragma fragment frag
                        #include "UnityCG.cginc"

                        struct appdata_t
                        {
                            float4 vertex   : POSITION;
                            float4 color    : COLOR;
                            float2 texcoord : TEXCOORD0;
                        };

                        struct v2f
                        {
                            float4 vertex   : SV_POSITION;
                            fixed4 color    : COLOR;
                            float2 texcoord : TEXCOORD0;
                        };

                        sampler2D _MainTex;
                        fixed4 _Color;

                        v2f vert(appdata_t IN)
                        {
                            v2f OUT;
                            OUT.vertex = UnityObjectToClipPos(IN.vertex);
                            OUT.texcoord = IN.texcoord;
                            OUT.color = IN.color * _Color;
                            return OUT;
                        }

                        fixed4 frag(v2f IN) : SV_Target
                        {
                            fixed4 c = tex2D(_MainTex, IN.texcoord) * IN.color;
                            return c;
                        }
                        ENDCG
                    }
                }
            }
            """;
    }

    private static string SanitizeShaderLabel(string text) =>
        text.Replace("\"", string.Empty).Replace("\r", string.Empty).Replace("\n", string.Empty).Trim();

    private static string SanitizeComment(string text) =>
        text.Replace("\r", " ").Replace("\n", " ");
}
