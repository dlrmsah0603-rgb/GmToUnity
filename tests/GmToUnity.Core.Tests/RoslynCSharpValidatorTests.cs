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

    [Fact]
    public void Validate_AllPromptDocumentedGmBehaviourAndGmRuntimeApis_CompileWithZeroErrors()
    {
        const string objectCode = """
            using UnityEngine;
            using GmToUnity.Runtime;

            namespace GmToUnity.Generated
            {
                public class ObjApiAudit : GmBehaviour
                {
                    private AudioSource? _audioSource;
                    private AudioClip? _audioClip;

                    protected override void OnCreate()
                    {
                        base.OnCreate();
                        x = 1f; y = 2f; hspeed = 0.5f; vspeed = -0.5f;
                        speed = 1f; direction = 90f; gravity = 0.1f; gravity_direction = 270f;
                        image_xscale = 1f; image_yscale = 1f; image_angle = 0f; image_alpha = 0.8f;
                        image_index = 0f; image_speed = 1f; visible = true; solid = false;
                        persistent = false; depth = 0; alarm[0] = 30f;
                        SetVelocity(new Vector2(1f, 2f));
                        var v = GetVelocity();
                        hspeed = v.x;
                    }

                    protected override void OnBeginStep() { base.OnBeginStep(); }

                    protected override void OnStep()
                    {
                        var hit = PlaceMeeting<ObjApiAudit>(x, y);
                        var k1 = GmRuntime.KeyboardCheck(GmRuntime.VkLeft);
                        var k2 = GmRuntime.KeyboardCheckPressed(GmRuntime.VkRight);
                        var k3 = GmRuntime.KeyboardCheckReleased(GmRuntime.VkUp);
                        var k4 = GmRuntime.KeyboardCheck(GmRuntime.VkDown) || GmRuntime.KeyboardCheck(GmRuntime.VkSpace)
                            || GmRuntime.KeyboardCheck(GmRuntime.VkEnter) || GmRuntime.KeyboardCheck(GmRuntime.VkEscape)
                            || GmRuntime.KeyboardCheck(GmRuntime.VkShift) || GmRuntime.KeyboardCheck(GmRuntime.VkControl)
                            || GmRuntime.KeyboardCheck(GmRuntime.VkAlt);
                        var m1 = GmRuntime.MouseCheckButton(0) || GmRuntime.MouseCheckButtonPressed(0) || GmRuntime.MouseCheckButtonReleased(0);
                        var s = GmRuntime.Sign(1f);
                        var c = GmRuntime.Clamp(s, -1f, 1f);
                        var l = GmRuntime.Lerp(0f, c, 0.5f);
                        var d = GmRuntime.PointDistance(0f, 0f, l, 1f);
                        var dir = GmRuntime.PointDirection(0f, 0f, 1f, 1f);
                        var lx = GmRuntime.LengthDirX(d, dir);
                        var ly = GmRuntime.LengthDirY(d, dir);
                        var rf = GmRuntime.RandomRange(lx, ly + 1f);
                        var ri = GmRuntime.IRandomRange(0, 5);
                        var chosen = GmRuntime.Choose(1, 2, ri);
                        GmRuntime.SetGlobal("score", chosen);
                        var score = GmRuntime.GetGlobal<int>("score", 0);
                        if (hit && k1 && k2 && k3 && k4 && m1 && rf >= 0f && score > 0)
                        {
                            var spawned = InstanceCreateLayer<ObjApiAudit>(x, y, "Instances");
                            var byDepth = InstanceCreateDepth<ObjApiAudit>(x, y, 10);
                            var exists = GmRuntime.InstanceExists<ObjApiAudit>();
                            var count = GmRuntime.InstanceNumber<ObjApiAudit>();
                            var nearest = GmRuntime.InstanceNearest<ObjApiAudit>(x, y);
                            GmRuntime.AudioPlaySound(_audioSource, _audioClip, 0.8f);
                            if (exists && count > 0 && nearest != null)
                            {
                                spawned.InstanceDestroy();
                                byDepth.InstanceDestroy();
                            }
                        }
                    }

                    protected override void OnEndStep() { base.OnEndStep(); }

                    protected override void OnAlarm(int index)
                    {
                        if (index == 0)
                        {
                            GmRuntime.RoomGoto("rm_next");
                            GmRuntime.RoomRestart();
                            GmRuntime.RoomGotoNext();
                        }
                    }

                    protected override void OnDestroyEvent() { base.OnDestroyEvent(); }
                    protected override void OnGmCollision(GmBehaviour other) { base.OnGmCollision(other); }
                    protected override void DrawSelf() { base.DrawSelf(); }
                }
            }
            """;

        const string scriptCode = """
            using UnityEngine;
            using GmToUnity.Runtime;

            namespace GmToUnity.Generated
            {
                public static class ScrApiAudit
                {
                    public static void MoveActor(GmBehaviour actor)
                    {
                        if (!actor.PlaceMeeting<ObjApiAudit>(actor.x + 1f, actor.y))
                        {
                            var vel = actor.GetVelocity();
                            actor.SetVelocity(new Vector2(vel.x + 1f, vel.y));
                        }
                        var child = actor.InstanceCreateLayer<ObjApiAudit>(actor.x, actor.y);
                        var other = actor.InstanceCreateDepth<ObjApiAudit>(actor.x, actor.y, 5);
                        child.InstanceDestroy();
                        other.InstanceDestroy();
                    }
                }
            }
            """;

        var objResult = _validator.Validate(objectCode, "ObjApiAudit.cs");
        Assert.True(objResult.IsValid, string.Join(Environment.NewLine, objResult.Diagnostics.Select(d => $"{d.Id}: {d.Message}")));

        var scrResult = _validator.Validate(scriptCode, "ScrApiAudit.cs", [new SourceFileInput("ObjApiAudit.cs", objectCode)]);
        Assert.True(scrResult.IsValid, string.Join(Environment.NewLine, scrResult.Diagnostics.Select(d => $"{d.Id}: {d.Message}")));
    }

    [Fact]
    public void Validate_Unity2DCoreTypes_TilemapAnimatorAudioColliderRigidbody_CompileWithZeroErrors()
    {
        const string code = """
            using System.Collections;
            using UnityEngine;
            using UnityEngine.Tilemaps;
            using UnityEngine.UI;
            using GmToUnity.Runtime;

            namespace GmToUnity.Generated
            {
                [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
                public class ObjUnity2DTypesAudit : GmBehaviour
                {
                    private Animator? _animator;
                    private AudioSource? _audioSource;
                    private AudioClip? _clip;
                    private Rigidbody2D? _rb;
                    private BoxCollider2D? _box;
                    private CircleCollider2D? _circle;
                    private CapsuleCollider2D? _capsule;
                    private PolygonCollider2D? _polygon;
                    private Tilemap? _tilemap;
                    private Grid? _grid;
                    private Text? _label;

                    protected override void OnCreate()
                    {
                        _animator = GetComponent<Animator>();
                        _audioSource = GetComponent<AudioSource>();
                        _rb = GetComponent<Rigidbody2D>();
                        _box = GetComponent<BoxCollider2D>();
                        _circle = GetComponent<CircleCollider2D>();
                        _capsule = GetComponent<CapsuleCollider2D>();
                        _polygon = GetComponent<PolygonCollider2D>();
                        _tilemap = GetComponent<Tilemap>();
                        _grid = GetComponentInParent<Grid>();
                        _label = GetComponentInChildren<Text>();

                        if (_rb != null)
                        {
                            _rb.bodyType = RigidbodyType2D.Kinematic;
                            _rb.constraints = RigidbodyConstraints2D.FreezeRotation;
                            _rb.AddForce(Vector2.up * 5f, ForceMode2D.Impulse);
                        }

                        if (_animator != null)
                        {
                            _animator.SetBool("Moving", true);
                            _animator.Play("Idle");
                        }

                        if (_audioSource != null && _clip != null)
                        {
                            _audioSource.PlayOneShot(_clip, 0.5f);
                        }

                        if (_tilemap != null && _grid != null)
                        {
                            var cell = _tilemap.WorldToCell(transform.position);
                            var has = _tilemap.HasTile(cell);
                            if (has && _label != null)
                            {
                                _label.text = Camera.main != null ? "OK" : "NO_CAM";
                            }
                        }

                        if (_box != null && _circle != null && _capsule != null && _polygon != null)
                        {
                            _box.offset = Vector2.zero;
                        }

                        StartCoroutine(DelayedAction());
                    }

                    private IEnumerator DelayedAction()
                    {
                        yield return new WaitForSeconds(0.5f);
                    }
                }
            }
            """;

        var result = _validator.Validate(code, "ObjUnity2DTypesAudit.cs");
        Assert.True(result.IsValid, string.Join(Environment.NewLine, result.Diagnostics.Select(d => $"{d.Id}: {d.Message}")));
    }
}
