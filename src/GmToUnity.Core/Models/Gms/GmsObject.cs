using System.Text.Json;
using System.Text.Json.Serialization;

namespace GmToUnity.Core.Models.Gms;

public sealed class GmsObject
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("%Name")]
    public string? PercentName { get; set; }

    [JsonPropertyName("resourceType")]
    public string? ResourceType { get; set; }

    [JsonPropertyName("resourceVersion")]
    public string? ResourceVersion { get; set; }

    [JsonPropertyName("spriteId")]
    public GmsResourceRef? SpriteId { get; set; }

    [JsonPropertyName("spriteMaskId")]
    public GmsResourceRef? SpriteMaskId { get; set; }

    [JsonPropertyName("parentObjectId")]
    public GmsResourceRef? ParentObjectId { get; set; }

    [JsonPropertyName("solid")]
    public bool Solid { get; set; }

    [JsonPropertyName("visible")]
    public bool Visible { get; set; } = true;

    [JsonPropertyName("persistent")]
    public bool Persistent { get; set; }

    [JsonPropertyName("managed")]
    public bool Managed { get; set; } = true;

    [JsonPropertyName("physicsObject")]
    public bool PhysicsObject { get; set; }

    [JsonPropertyName("physicsSensor")]
    public bool PhysicsSensor { get; set; }

    [JsonPropertyName("physicsShape")]
    public int PhysicsShape { get; set; }

    [JsonPropertyName("physicsDensity")]
    public float PhysicsDensity { get; set; } = 0.5f;

    [JsonPropertyName("physicsRestitution")]
    public float PhysicsRestitution { get; set; } = 0.1f;

    [JsonPropertyName("physicsLinearDamping")]
    public float PhysicsLinearDamping { get; set; } = 0.1f;

    [JsonPropertyName("physicsAngularDamping")]
    public float PhysicsAngularDamping { get; set; } = 0.1f;

    [JsonPropertyName("physicsFriction")]
    public float PhysicsFriction { get; set; } = 0.2f;

    [JsonPropertyName("physicsStartAwake")]
    public bool PhysicsStartAwake { get; set; } = true;

    [JsonPropertyName("physicsKinematic")]
    public bool PhysicsKinematic { get; set; }

    [JsonPropertyName("eventList")]
    public List<GmsObjectEvent> EventList { get; set; } = [];

    [JsonPropertyName("properties")]
    public List<GmsObjectProperty> Properties { get; set; } = [];

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtensionData { get; set; }

    [JsonIgnore]
    public string EffectiveName => GmsSchemaHelper.ResolveName(Name, PercentName);
}

public sealed class GmsObjectEvent
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("%Name")]
    public string? PercentName { get; set; }

    [JsonPropertyName("eventType")]
    public int EventType { get; set; }

    [JsonPropertyName("eventNum")]
    public int EventNum { get; set; }

    [JsonPropertyName("collisionObjectId")]
    public GmsResourceRef? CollisionObjectId { get; set; }

    [JsonPropertyName("isDnD")]
    public bool IsDnD { get; set; }
}

public sealed class GmsObjectProperty
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("%Name")]
    public string? PercentName { get; set; }

    [JsonPropertyName("varType")]
    public int VarType { get; set; }

    [JsonPropertyName("value")]
    public string? Value { get; set; }

    [JsonIgnore]
    public string EffectiveName => GmsSchemaHelper.ResolveName(Name, PercentName);
}
