using GmToUnity.Core.Exporting;
using GmToUnity.Core.Models.IR;
using GmToUnity.Core.Parsing;
using GmToUnity.Core.Transpiling;
using GmToUnity.Core.Validation;

namespace GmToUnity.Core.Tests;

public class FontShaderAnimCurveSequenceTests
{
    [Fact]
    public void ShaderStructureValidator_ValidatesCgAndHlslAndCatchesStructuralErrors()
    {
        var validCg = ShaderStubGenerator.BuildFallbackShader("shd_flash", "GmToUnity/shd_flash");
        var cgResult = ShaderStructureValidator.Validate(validCg);
        Assert.True(cgResult.IsValid, string.Join("; ", cgResult.Diagnostics.Select(d => d.Message)));

        var validHlsl = """
            Shader "GmToUnity/shd_urp"
            {
                SubShader
                {
                    Pass
                    {
                        HLSLPROGRAM
                        #pragma vertex vert
                        #pragma fragment frag
                        float4 vert(float4 p : POSITION) : SV_POSITION { return p; }
                        float4 frag() : SV_Target { return float4(1,1,1,1); }
                        ENDHLSL
                    }
                }
            }
            """;
        Assert.True(ShaderStructureValidator.Validate(validHlsl).IsValid);

        var broken = """
            Shader "GmToUnity/Broken"
            {
                SubShader
                {
                    Pass
                    {
                        CGPROGRAM
                        #pragma vertex vert
                        ENDCG
                    }
            """;
        var brokenResult = ShaderStructureValidator.Validate(broken);
        Assert.False(brokenResult.IsValid);
        Assert.Contains(brokenResult.Diagnostics, d => d.Id == "SHD006"); // missing #pragma fragment
        Assert.Contains(brokenResult.Diagnostics, d => d.Id == "SHD007"); // unbalanced braces
    }

    [Fact]
    public async Task SelfHealingPipeline_TranspilesAndRepairsShader_AndExporterWritesValidatedOrFallbackShader()
    {
        var project = new ProjectIr
        {
            ProjectName = "ShaderTestGame",
            Options = new ConversionOptions { PixelsPerUnit = 32f },
            Shaders =
            [
                new ShaderIr
                {
                    Name = "shd_hit_flash",
                    UnityShaderName = "GmToUnity/shd_hit_flash",
                    VertexSource = "attribute vec3 in_Position; void main() { gl_Position = vec4(in_Position, 1.0); }",
                    FragmentSource = "void main() { gl_FragColor = vec4(1.0, 1.0, 1.0, 1.0); }"
                },
                new ShaderIr
                {
                    Name = "shd_untranspiled",
                    UnityShaderName = "GmToUnity/shd_untranspiled",
                    VertexSource = "void main() {}",
                    FragmentSource = "void main() { gl_FragColor = vec4(1.0); }"
                }
            ]
        };

        // Attempt 1 returns invalid shader (missing #pragma fragment), attempt 2 returns valid shader.
        var scripted = new ScriptedShaderTranspiler(
            """
            Shader "GmToUnity/shd_hit_flash"
            {
                SubShader { Pass { CGPROGRAM #pragma vertex vert ENDCG } }
            }
            """,
            """
            Shader "GmToUnity/shd_hit_flash"
            {
                Properties { _FlashAmount ("Flash", Range(0,1)) = 1 }
                SubShader
                {
                    Pass
                    {
                        CGPROGRAM
                        #pragma vertex vert
                        #pragma fragment frag
                        float _FlashAmount;
                        float4 vert(float4 v : POSITION) : SV_POSITION { return v; }
                        fixed4 frag() : SV_Target { return fixed4(1, 1, 1, _FlashAmount); }
                        ENDCG
                    }
                }
            }
            """);

        var pipeline = new SelfHealingTranspilationPipeline(scripted, new RoslynCSharpValidator());
        var result = await pipeline.TranspileShaderAsync(project.Shaders[0], project, maxRepairAttempts: 2);

        Assert.True(result.Success);
        Assert.Equal(2, result.Attempts.Count);
        Assert.False(result.Attempts[0].Validation.IsValid);
        Assert.True(result.Attempts[1].Validation.IsValid);
        Assert.Contains("_FlashAmount", project.Shaders[0].GeneratedUnityShaderCode);

        // Export and verify shd_hit_flash uses generated shader while shd_untranspiled gets fallback stub
        var outDir = Path.Combine(Path.GetTempPath(), "GmToUnityShaderExp_" + Guid.NewGuid().ToString("N"));
        try
        {
            var exporter = new UnityPackageExporter();
            var exportResult = exporter.Export(project, outDir);

            Assert.Equal(2, exportResult.ShadersExported);
            Assert.Equal(1, exportResult.FallbackShadersGenerated);

            var hitFlashPath = Path.Combine(outDir, "Shaders", "shd_hit_flash", "shd_hit_flash.shader");
            var fallbackPath = Path.Combine(outDir, "Shaders", "shd_untranspiled", "shd_untranspiled.shader");
            Assert.True(File.Exists(hitFlashPath));
            Assert.True(File.Exists(fallbackPath));

            var hitFlashCode = File.ReadAllText(hitFlashPath);
            var fallbackCode = File.ReadAllText(fallbackPath);
            Assert.Contains("_FlashAmount", hitFlashCode);
            Assert.Contains("Fallback Unity ShaderLab/HLSL stub", fallbackCode);
            Assert.True(ShaderStructureValidator.Validate(fallbackCode).IsValid);
        }
        finally
        {
            if (Directory.Exists(outDir)) Directory.Delete(outDir, recursive: true);
        }
    }

    [Fact]
    public async Task MockLlmTranspiler_TranspilesShadersWhenIncludeShadersEnabled()
    {
        var project = new ProjectIr
        {
            ProjectName = "MockShaderProj",
            Shaders =
            [
                new ShaderIr
                {
                    Name = "shd_tint",
                    UnityShaderName = "GmToUnity/shd_tint",
                    VertexSource = "void main() {}",
                    FragmentSource = "void main() { gl_FragColor = vec4(1.0); }"
                }
            ]
        };

        var pipeline = new SelfHealingTranspilationPipeline(new MockLlmTranspiler(), new RoslynCSharpValidator());
        var results = await pipeline.TranspileProjectAsync(project, includeShaders: true);

        var single = Assert.Single(results);
        Assert.True(single.Success);
        Assert.Equal("shd_tint", single.ResourceName);
        Assert.True(ShaderStructureValidator.Validate(project.Shaders[0].GeneratedUnityShaderCode).IsValid);
    }

    [Fact]
    public void GmsProjectLoader_ParsesAnimCurvesAndSequences_WithPpuAndYUpConversion()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "GmToUnityAnimSeq_" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(tempDir, "animcurves", "ac_bounce"));
            Directory.CreateDirectory(Path.Combine(tempDir, "sequences", "seq_intro"));

            var yypPath = Path.Combine(tempDir, "AnimSeqGame.yyp");
            File.WriteAllText(yypPath, """
            {
              "resources": [
                {"id": {"name": "ac_bounce", "path": "animcurves/ac_bounce/ac_bounce.yy"}},
                {"id": {"name": "seq_intro", "path": "sequences/seq_intro/seq_intro.yy"}}
              ],
              "RoomOrderNodes": [],
              "resourceVersion": "2.0",
              "name": "AnimSeqGame",
              "resourceType": "GMProject"
            }
            """);

            File.WriteAllText(Path.Combine(tempDir, "animcurves", "ac_bounce", "ac_bounce.yy"), """
            {
              "%Name": "ac_bounce",
              "function": 2,
              "channels": [
                {
                  "%Name": "height",
                  "colour": 4290799884,
                  "visible": true,
                  "points": [
                    {"x": 1.0, "y": 0.0, "th0": -0.2, "th1": 0.0, "tv0": 0.5, "tv1": 0.0},
                    {"x": 0.0, "y": 0.0, "th0": 0.0, "th1": 0.2, "tv0": 0.0, "tv1": 0.5},
                    {"x": 0.5, "y": 1.0, "th0": -0.1, "th1": 0.1, "tv0": 0.0, "tv1": 0.0}
                  ],
                  "resourceType": "GMAnimCurveChannel"
                }
              ],
              "resourceType": "GMAnimCurve"
            }
            """);

            File.WriteAllText(Path.Combine(tempDir, "sequences", "seq_intro", "seq_intro.yy"), """
            {
              "%Name": "seq_intro",
              "length": 60.0,
              "playback": 1,
              "playbackSpeed": 30.0,
              "playbackSpeedType": 0,
              "xorigin": 32.0,
              "yorigin": 64.0,
              "tracks": [
                {
                  "%Name": "Actors",
                  "resourceType": "GMGroupTrack",
                  "tracks": [
                    {
                      "%Name": "hero_track",
                      "resourceType": "GMGraphicTrack",
                      "keyframes": {
                        "Keyframes": [
                          {
                            "Key": 0.0,
                            "Channels": {
                              "0": { "Id": { "name": "spr_hero", "path": "sprites/spr_hero/spr_hero.yy" } }
                            }
                          }
                        ]
                      },
                      "tracks": [
                        {
                          "%Name": "position",
                          "resourceType": "GMRealTrack",
                          "keyframes": {
                            "Keyframes": [
                              {"Key": 0.0, "Channels": {"0": {"RealValue": 32.0}, "1": {"RealValue": 64.0}}},
                              {"Key": 30.0, "Channels": {"0": {"RealValue": 96.0}, "1": {"RealValue": 128.0}}}
                            ]
                          }
                        },
                        {
                          "%Name": "scale",
                          "resourceType": "GMRealTrack",
                          "keyframes": {
                            "Keyframes": [
                              {"Key": 0.0, "Channels": {"0": {"RealValue": 1.0}, "1": {"RealValue": 1.0}}},
                              {"Key": 30.0, "Channels": {"0": {"RealValue": 2.0}, "1": {"RealValue": 1.5}}}
                            ]
                          }
                        },
                        {
                          "%Name": "rotation",
                          "resourceType": "GMRealTrack",
                          "keyframes": {
                            "Keyframes": [
                              {"Key": 0.0, "Channels": {"0": {"RealValue": 0.0}}},
                              {"Key": 30.0, "Channels": {"0": {"RealValue": 90.0}}}
                            ]
                          }
                        },
                        {
                          "%Name": "colourMultiply",
                          "resourceType": "GMColourTrack",
                          "keyframes": {
                            "Keyframes": [
                              {"Key": 0.0, "Channels": {"0": {"Colour": 4294967295}}},
                              {"Key": 30.0, "Channels": {"0": {"Colour": 2147483647}}}
                            ]
                          }
                        }
                      ]
                    }
                  ]
                }
              ],
              "resourceType": "GMSequence"
            }
            """);

            var loader = new GmsProjectLoader();
            var ir = loader.Load(yypPath, new ConversionOptions { PixelsPerUnit = 32f });

            Assert.Empty(ir.Warnings);
            Assert.Empty(ir.OtherResources);

            // AnimCurve verification
            var curve = Assert.Single(ir.AnimCurves);
            Assert.Equal("ac_bounce", curve.Name);
            Assert.Equal(2, curve.FunctionType);
            var ch = Assert.Single(curve.Channels);
            Assert.Equal("height", ch.Name);
            Assert.Equal(3, ch.Points.Count);
            // Points sorted ascending by X
            Assert.Equal(0.0f, ch.Points[0].X, precision: 4);
            Assert.Equal(0.5f, ch.Points[1].X, precision: 4);
            Assert.Equal(1.0f, ch.Points[1].Y, precision: 4);
            Assert.Equal(1.0f, ch.Points[2].X, precision: 4);

            // Sequence verification
            var seq = Assert.Single(ir.Sequences);
            Assert.Equal("seq_intro", seq.Name);
            Assert.Equal(1, seq.PlaybackMode);
            Assert.Equal(30f, seq.PlaybackSpeed, precision: 4);

            var track = Assert.Single(seq.Tracks);
            Assert.Equal("hero_track", track.Name);
            Assert.Equal("Actors/hero_track", track.TrackPath);
            Assert.Equal("spr_hero", track.TargetAssetName);

            // Position: origin=(32,64), PPU=32 -> frame 0: (0,0), frame 30 (1.0s): (96-32)/32 = +2, -(128-64)/32 = -2
            Assert.Equal(2, track.PositionKeyframes.Count);
            Assert.Equal(0f, track.PositionKeyframes[0].UnityX, precision: 4);
            Assert.Equal(0f, track.PositionKeyframes[0].UnityY, precision: 4);
            Assert.Equal(1.0f, track.PositionKeyframes[1].TimeSeconds, precision: 4);
            Assert.Equal(2.0f, track.PositionKeyframes[1].UnityX, precision: 4);
            Assert.Equal(-2.0f, track.PositionKeyframes[1].UnityY, precision: 4);

            // Scale
            Assert.Equal(2, track.ScaleKeyframes.Count);
            Assert.Equal(2.0f, track.ScaleKeyframes[1].UnityX, precision: 4);
            Assert.Equal(1.5f, track.ScaleKeyframes[1].UnityY, precision: 4);

            // Rotation
            Assert.Equal(2, track.RotationKeyframes.Count);
            Assert.Equal(90f, track.RotationKeyframes[1].Value, precision: 4);

            // Alpha (0xFFFFFFFF -> 1.0, 0x7FFFFFFF -> 127/255 ≈ 0.498)
            Assert.Equal(2, track.AlphaKeyframes.Count);
            Assert.Equal(1.0f, track.AlphaKeyframes[0].Value, precision: 3);
            Assert.InRange(track.AlphaKeyframes[1].Value, 0.49f, 0.51f);

            // Dependency Graph
            Assert.Contains(ir.Dependencies.Nodes, n => n.Id == "AnimCurve:ac_bounce");
            Assert.Contains(ir.Dependencies.Edges, e => e.FromId == "Sequence:seq_intro" && e.ToId == "Sprite:spr_hero" && e.Relation == "AnimatesSprite");
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void RoslynValidator_CompilesGeneratedCodeUsingGmAnimCurveAssetAndEvaluateApi()
    {
        var validator = new RoslynCSharpValidator();
        var code = """
            using UnityEngine;
            using GmToUnity.Runtime;

            namespace GmToUnity.Generated
            {
                public class ObjCurveUser : GmBehaviour
                {
                    public GmAnimCurveAsset? bounceCurve;

                    protected override void OnStep()
                    {
                        var byAsset = GmRuntime.AnimCurveChannelEvaluate(bounceCurve, "height", 0.5f);
                        var byIndex = GmRuntime.AnimCurveChannelEvaluate(bounceCurve, 0, 0.25f);
                        var byName = GmRuntime.AnimCurveChannelEvaluate("ac_bounce", "height", 0.75f);
                        var raw = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 1f));
                        var byRaw = GmRuntime.AnimCurveChannelEvaluate(raw, 0.5f);
                        y += byAsset + byIndex + byName + byRaw;
                    }
                }
            }
            """;

        var result = validator.Validate(code, "ObjCurveUser.cs");
        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics.Select(d => d.Message)));
    }

    private sealed class ScriptedShaderTranspiler(params string[] responses) : ILlmTranspiler
    {
        private int _index;

        public string ProviderName => "ScriptedShaderTest";

        public Task<TranspileResult> TranspileAsync(TranspileRequest request, CancellationToken ct = default)
        {
            Assert.True(request.IsShader);
            var code = responses[Math.Min(_index++, responses.Length - 1)];
            return Task.FromResult(new TranspileResult(true, code));
        }
    }
}
