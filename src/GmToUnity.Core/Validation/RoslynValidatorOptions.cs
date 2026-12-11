namespace GmToUnity.Core.Validation;

public sealed class RoslynValidatorOptions
{
    /// <summary>
    /// Optional path to a real Unity Editor's Managed DLL folder (containing UnityEngine.CoreModule.dll, etc.).
    /// When null or invalid, the built-in lightweight UnityEngine 2D stub is used.
    /// </summary>
    public string? UnityManagedDllDirectory { get; set; }

    public bool TreatWarningsAsErrors { get; set; }
}
