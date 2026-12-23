using GmToUnity.Core.Transpiling;
using GmToUnity.Core.Validation;

namespace GmToUnity.Core.Tests;

public class GmRuntimeApiCoverageTests
{
    [Fact]
    public void RoslynValidator_CompilesGeneratedCodeUsingExtendedGmlRuntimeApis()
    {
        var validator = new RoslynCSharpValidator();
        var code = """
            using System.Collections.Generic;
            using UnityEngine;
            using GmToUnity.Runtime;

            namespace GmToUnity.Generated
            {
                public class ObjEnemy : GmBehaviour { }

                public class ObjApiCoverageHero : GmBehaviour
                {
                    private List<string> _inventory = GmRuntime.DsListCreate<string>();
                    private Dictionary<string, int> _stats = GmRuntime.DsMapCreate<string, int>();

                    protected override void OnCreate()
                    {
                        GmRuntime.DsListAdd(_inventory, "sword", "shield");
                        var first = GmRuntime.DsListFindValue(_inventory, 0, "none");
                        var idx = GmRuntime.DsListFindIndex(_inventory, first);
                        if (idx >= 0 && GmRuntime.DsListSize(_inventory) > 1)
                        {
                            GmRuntime.DsListDelete(_inventory, 1);
                        }

                        GmRuntime.DsMapSet(_stats, "hp", 100);
                        if (GmRuntime.DsMapExists(_stats, "hp"))
                        {
                            var hp = GmRuntime.DsMapFindValue(_stats, "hp", 0);
                            GmRuntime.SetGlobal("hp", hp);
                        }

                        MotionSet(45f, 2f);
                        MotionAdd(0f, 1f);
                    }

                    protected override void OnStep()
                    {
                        var dist = DistanceToObject<ObjEnemy>();
                        var distPt = DistanceToPoint(10f, 5f);
                        if (dist > 1f && distPt > 0.5f)
                        {
                            MoveTowardsPoint(10f, 5f, 0.1f);
                        }

                        var cam = GmRuntime.ViewCamera(0);
                        var vw = GmRuntime.CameraGetViewWidth(cam);
                        var vh = GmRuntime.CameraGetViewHeight(cam);
                        var vx = GmRuntime.CameraGetViewX(cam);
                        var vy = GmRuntime.CameraGetViewY(cam);
                        GmRuntime.CameraSetViewPos(cam, vx, vy);
                        GmRuntime.CameraSetViewSize(cam, vw, vh);
                    }

                    private void OnGUI()
                    {
                        GmRuntime.DrawSetColor(Color.white);
                        GmRuntime.DrawSetAlpha(0.9f);
                        GmRuntime.DrawText(16f, 16f, "Score: 100");
                    }

                    protected override void OnDestroyEvent()
                    {
                        GmRuntime.DsListDestroy(_inventory);
                        GmRuntime.DsMapDestroy(_stats);
                    }
                }
            }
            """;

        var result = validator.Validate(code, "ObjApiCoverageHero.cs");
        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics.Select(d => $"{d.Id}: {d.Message}")));
    }

    [Fact]
    public void SystemPrompt_DocumentsExtendedGmlRuntimeApis()
    {
        var prompt = GmlPromptBuilder.BuildSystemPrompt();

        Assert.Contains("DistanceToObject<T>()", prompt);
        Assert.Contains("MoveTowardsPoint(", prompt);
        Assert.Contains("GmRuntime.DrawText(", prompt);
        Assert.Contains("GmRuntime.DsListCreate<T>()", prompt);
        Assert.Contains("GmRuntime.DsMapCreate()", prompt);
        Assert.Contains("GmRuntime.ViewCamera(", prompt);
    }
}
