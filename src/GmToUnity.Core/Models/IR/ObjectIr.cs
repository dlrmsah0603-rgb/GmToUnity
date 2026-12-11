namespace GmToUnity.Core.Models.IR;

public sealed class ObjectIr
{
    public string Name { get; set; } = string.Empty;
    public string UnityClassName { get; set; } = string.Empty;
    public string SourceYyPath { get; set; } = string.Empty;
    public string? SpriteName { get; set; }
    public string? SpriteMaskName { get; set; }
    public string? ParentObjectName { get; set; }
    public bool Solid { get; set; }
    public bool Visible { get; set; } = true;
    public bool Persistent { get; set; }
    public bool Managed { get; set; } = true;
    public ObjectPhysicsIr Physics { get; set; } = new();
    public List<ObjectPropertyIr> Properties { get; set; } = [];
    public List<ObjectEventIr> Events { get; set; } = [];
    public string? GeneratedCSharpCode { get; set; }
}

public sealed class ObjectPhysicsIr
{
    public bool Enabled { get; set; }
    public bool Sensor { get; set; }
    public int Shape { get; set; }
    public float Density { get; set; }
    public float Restitution { get; set; }
    public float LinearDamping { get; set; }
    public float AngularDamping { get; set; }
    public float Friction { get; set; }
    public bool StartAwake { get; set; } = true;
    public bool Kinematic { get; set; }
}

public sealed class ObjectPropertyIr
{
    public string Name { get; set; } = string.Empty;
    public int VarType { get; set; }
    public string Value { get; set; } = string.Empty;
}

public sealed class ObjectEventIr
{
    public int EventType { get; set; }
    public int EventNum { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string? CollisionObjectName { get; set; }
    public bool IsDnD { get; set; }
    public string GmlFileName { get; set; } = string.Empty;
    public string RelativeGmlPath { get; set; } = string.Empty;
    public string GmlCode { get; set; } = string.Empty;
}
