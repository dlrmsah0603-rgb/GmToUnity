using GmToUnity.Core.Models.IR;
using GmToUnity.Core.Parsing;
using GmToUnity.Core.Transpiling;
using GmToUnity.Core.Validation;

namespace GmToUnity.Core.Tests;

public class SelfHealingTranspilationPipelineTests
{
    [Fact]
    public async Task TranspileObjectAsync_SelfHealsRoslynErrorOnSecondAttempt()
    {
        var promptsSeen = new List<string>();
        var fakeLlm = new SequenceFakeTranspiler(req =>
        {
            promptsSeen.Add(req.UserPrompt ?? string.Empty);

            if (promptsSeen.Count == 1)
            {
                // Attempt 1 has an undeclared identifier (CS0103)
                return new TranspileResult(true, """
                    using GmToUnity.Runtime;
                    namespace GmToUnity.Generated
                    {
                        public class ObjHero : GmBehaviour
                        {
                            protected override void OnStep()
                            {
                                missing_var = 1;
                            }
                        }
                    }
                    """);
            }

            // Attempt 2 fixes the error
            return new TranspileResult(true, """
                using GmToUnity.Runtime;
                namespace GmToUnity.Generated
                {
                    public class ObjHero : GmBehaviour
                    {
                        private int _fixedVar;
                        protected override void OnStep()
                        {
                            _fixedVar = 1;
                        }
                    }
                }
                """);
        });

        var pipeline = new SelfHealingTranspilationPipeline(fakeLlm, new RoslynCSharpValidator());
        var obj = new ObjectIr
        {
            Name = "obj_hero",
            UnityClassName = "ObjHero",
            Events =
            [
                new ObjectEventIr { DisplayName = "Step", GmlFileName = "Step_0.gml", GmlCode = "missing_var = 1;" }
            ]
        };

        var result = await pipeline.TranspileObjectAsync(obj, new ProjectIr(), maxRepairAttempts: 2);

        Assert.True(result.Success);
        Assert.Equal(2, result.Attempts.Count);
        Assert.False(result.Attempts[0].Validation.IsValid);
        Assert.True(result.Attempts[1].Validation.IsValid);
        Assert.Contains("CS0103", promptsSeen[1]);
        Assert.Contains("_fixedVar", obj.GeneratedCSharpCode);
    }

    [Fact]
    public async Task TranspileObjectAsync_ExhaustsRetriesAndReturnsFailure()
    {
        var fakeLlm = new SequenceFakeTranspiler(_ => new TranspileResult(true, "this is not valid C#"));
        var pipeline = new SelfHealingTranspilationPipeline(fakeLlm, new RoslynCSharpValidator());

        var obj = new ObjectIr { Name = "obj_broken", UnityClassName = "ObjBroken" };
        var result = await pipeline.TranspileObjectAsync(obj, new ProjectIr(), maxRepairAttempts: 2);

        Assert.False(result.Success);
        Assert.Equal(3, result.Attempts.Count); // 1 initial + 2 repairs
        Assert.All(result.Attempts, a => Assert.False(a.Validation.IsValid));
    }

    [Fact]
    public async Task TranspileProjectAsync_OrdersScriptsAndParentsBeforeChildren_AndPassesRoslyn()
    {
        var yypPath = FindSampleYypPath();
        var project = new GmsProjectLoader().Load(yypPath);
        var executionOrder = new List<string>();

        var fakeLlm = new SequenceFakeTranspiler(req =>
        {
            executionOrder.Add(req.ResourceName);
            return req.ResourceName switch
            {
                "scr_movement" => new TranspileResult(true, """
                    using GmToUnity.Runtime;
                    namespace GmToUnity.Generated
                    {
                        public static class ScrMovement
                        {
                            public static void MoveAndCollide(GmBehaviour actor, float moveSpeed)
                            {
                                actor.x += moveSpeed * UnityEngine.Time.deltaTime;
                            }
                        }
                    }
                    """),
                "obj_entity" => new TranspileResult(true, """
                    using GmToUnity.Runtime;
                    namespace GmToUnity.Generated
                    {
                        public class ObjEntity : GmBehaviour
                        {
                            protected int Hp = 100;
                        }
                    }
                    """),
                "obj_wall" => new TranspileResult(true, """
                    using GmToUnity.Runtime;
                    namespace GmToUnity.Generated
                    {
                        public class ObjWall : GmBehaviour
                        {
                        }
                    }
                    """),
                "obj_player" => new TranspileResult(true, """
                    using GmToUnity.Runtime;
                    namespace GmToUnity.Generated
                    {
                        public class ObjPlayer : ObjEntity
                        {
                            private float _moveSpeed = 4f;
                            protected override void OnCreate()
                            {
                                base.OnCreate();
                                Hp = 150;
                            }

                            protected override void OnStep()
                            {
                                if (PlaceMeeting<ObjWall>(x, y - 0.1f))
                                {
                                    ScrMovement.MoveAndCollide(this, _moveSpeed);
                                }
                            }
                        }
                    }
                    """),
                _ => new TranspileResult(false, string.Empty, "Unexpected resource")
            };
        });

        var pipeline = new SelfHealingTranspilationPipeline(fakeLlm, new RoslynCSharpValidator());
        var results = await pipeline.TranspileProjectAsync(project, maxRepairAttempts: 1);

        Assert.Equal(4, results.Count);
        Assert.All(results, r => Assert.True(r.Success));

        // Script must run before objects; obj_entity must run before obj_player
        Assert.Equal("scr_movement", executionOrder[0]);
        Assert.True(executionOrder.IndexOf("obj_entity") < executionOrder.IndexOf("obj_player"));

        var player = Assert.Single(project.Objects, o => o.Name == "obj_player");
        Assert.Contains("class ObjPlayer : ObjEntity", player.GeneratedCSharpCode);
    }

    private static string FindSampleYypPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var slnPath = Path.Combine(dir.FullName, "GmToUnity.sln");
            if (File.Exists(slnPath))
            {
                return Path.Combine(dir.FullName, "samples", "SampleGms2Game", "SampleGms2Game.yyp");
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate repository root containing GmToUnity.sln.");
    }

    private sealed class SequenceFakeTranspiler(Func<TranspileRequest, TranspileResult> responder) : ILlmTranspiler
    {
        public string ProviderName => "FakeTestLlm";

        public Task<TranspileResult> TranspileAsync(TranspileRequest request, CancellationToken ct = default) =>
            Task.FromResult(responder(request));
    }
}
