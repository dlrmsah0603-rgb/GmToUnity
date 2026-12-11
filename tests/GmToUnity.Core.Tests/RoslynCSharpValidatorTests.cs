using GmToUnity.Core.Validation;

namespace GmToUnity.Core.Tests;

public class RoslynCSharpValidatorTests
{
    private readonly RoslynCSharpValidator _validator = new();

    [Fact]
    public void Validate_ValidGmBehaviourSubclass_PassesWithZeroErrors()
    {
        const string code = """
            using UnityEngine;
            using GmToUnity.Runtime;

            namespace GmToUnity.Generated
            {
                public class ObjTestPlayer : GmBehaviour
                {
                    private float _moveSpeed = 4f;

                    protected override void OnCreate()
                    {
                        hspeed = 0f;
                        vspeed = 0f;
                    }

                    protected override void OnStep()
                    {
                        if (GmRuntime.KeyboardCheck(GmRuntime.VkRight))
                        {
                            x += _moveSpeed * Time.deltaTime;
                        }
                    }

                    protected override void OnAlarm(int index)
                    {
                        if (index == 0)
                        {
                            InstanceDestroy();
                        }
                    }
                }
            }
            """;

        var result = _validator.Validate(code, "ObjTestPlayer.cs");

        Assert.True(result.IsValid);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void Validate_SyntaxError_ReportsExactDiagnosticAndLine()
    {
        const string code = """
            using GmToUnity.Runtime;

            namespace GmToUnity.Generated
            {
                public class BrokenSyntax : GmBehaviour
                {
                    protected override void OnCreate()
                    {
                        hspeed = 5f
                    }
                }
            }
            """;

        var result = _validator.Validate(code, "BrokenSyntax.cs");

        Assert.False(result.IsValid);
        Assert.Contains(result.Diagnostics, d => d.Id == "CS1002" && d.Line == 9);
    }

    [Fact]
    public void Validate_SemanticTypeError_ReportsMissingSymbol()
    {
        const string code = """
            using GmToUnity.Runtime;

            namespace GmToUnity.Generated
            {
                public class BrokenSemantics : GmBehaviour
                {
                    protected override void OnStep()
                    {
                        nonExistentVariable += 1;
                    }
                }
            }
            """;

        var result = _validator.Validate(code, "BrokenSemantics.cs");

        Assert.False(result.IsValid);
        Assert.Contains(result.Diagnostics, d => d.Id == "CS0103" && d.Line == 9);
    }

    [Fact]
    public void Validate_WithCompanionParentAndScriptSources_ResolvesCrossFileInheritance()
    {
        const string scriptCode = """
            namespace GmToUnity.Generated
            {
                public static class ScrMovement
                {
                    public static float ClampSpeed(float speed) => speed > 10f ? 10f : speed;
                }
            }
            """;

        const string parentCode = """
            using GmToUnity.Runtime;

            namespace GmToUnity.Generated
            {
                public class ObjEntity : GmBehaviour
                {
                    protected int Hp = 100;
                }
            }
            """;

        const string childCode = """
            using GmToUnity.Runtime;

            namespace GmToUnity.Generated
            {
                public class ObjPlayer : ObjEntity
                {
                    protected override void OnCreate()
                    {
                        base.OnCreate();
                        Hp = 200;
                        hspeed = ScrMovement.ClampSpeed(15f);
                    }
                }
            }
            """;

        var result = _validator.Validate(
            childCode,
            "ObjPlayer.cs",
            [
                new SourceFileInput("ScrMovement.cs", scriptCode),
                new SourceFileInput("ObjEntity.cs", parentCode)
            ]);

        Assert.True(result.IsValid);
        Assert.Empty(result.Diagnostics);
    }
}
