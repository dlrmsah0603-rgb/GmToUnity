using System.Text.RegularExpressions;

namespace GmToUnity.Core.Validation;

/// <summary>
/// Performs deterministic structural validation on generated Unity ShaderLab / HLSL (.shader) source.
/// </summary>
public static partial class ShaderStructureValidator
{
    public static ValidationResult Validate(string? shaderCode)
    {
        var diagnostics = new List<ValidationDiagnostic>();

        if (string.IsNullOrWhiteSpace(shaderCode))
        {
            diagnostics.Add(new ValidationDiagnostic("SHD001", "Error", "Shader source is empty.", 1, 1));
            return new ValidationResult(false, diagnostics);
        }

        var stripped = StripCommentsAndStrings(shaderCode, out var unclosedBlockComment);
        if (unclosedBlockComment)
        {
            diagnostics.Add(new ValidationDiagnostic("SHD008", "Error", "Unclosed block comment /* ... */ in shader.", 1, 1));
        }

        if (!ShaderHeaderRegex().IsMatch(shaderCode))
        {
            diagnostics.Add(new ValidationDiagnostic("SHD001", "Error", "Missing Shader \"...\" declaration header.", 1, 1));
        }

        if (!SubShaderRegex().IsMatch(stripped))
        {
            diagnostics.Add(new ValidationDiagnostic("SHD002", "Error", "Missing SubShader block.", 1, 1));
        }

        if (!PassRegex().IsMatch(stripped))
        {
            diagnostics.Add(new ValidationDiagnostic("SHD003", "Error", "Missing Pass block inside SubShader.", 1, 1));
        }

        var hasCg = CgProgramRegex().IsMatch(stripped) && EndCgRegex().IsMatch(stripped);
        var hasHlsl = HlslProgramRegex().IsMatch(stripped) && EndHlslRegex().IsMatch(stripped);
        if (!hasCg && !hasHlsl)
        {
            diagnostics.Add(new ValidationDiagnostic("SHD004", "Error", "Missing matched CGPROGRAM...ENDCG or HLSLPROGRAM...ENDHLSL block.", 1, 1));
        }

        if (!PragmaVertexRegex().IsMatch(stripped))
        {
            diagnostics.Add(new ValidationDiagnostic("SHD005", "Error", "Missing #pragma vertex <entry> directive.", 1, 1));
        }

        if (!PragmaFragmentRegex().IsMatch(stripped))
        {
            diagnostics.Add(new ValidationDiagnostic("SHD006", "Error", "Missing #pragma fragment <entry> directive.", 1, 1));
        }

        var braceDepth = 0;
        var braceErrorLine = 0;
        var line = 1;
        foreach (var ch in stripped)
        {
            if (ch == '\n')
            {
                line++;
            }
            else if (ch == '{')
            {
                braceDepth++;
            }
            else if (ch == '}')
            {
                braceDepth--;
                if (braceDepth < 0 && braceErrorLine == 0)
                {
                    braceErrorLine = line;
                }
            }
        }

        if (braceDepth != 0 || braceErrorLine > 0)
        {
            diagnostics.Add(new ValidationDiagnostic(
                "SHD007",
                "Error",
                braceErrorLine > 0
                    ? "Unexpected closing brace '}' in shader."
                    : $"Unbalanced curly braces in shader (net open braces: {braceDepth}).",
                braceErrorLine > 0 ? braceErrorLine : line,
                1));
        }

        return new ValidationResult(diagnostics.Count == 0, diagnostics);
    }

    private static string StripCommentsAndStrings(string source, out bool unclosedBlockComment)
    {
        unclosedBlockComment = false;
        var chars = new char[source.Length];
        var len = 0;
        var i = 0;
        while (i < source.Length)
        {
            var c = source[i];
            if (c == '/' && i + 1 < source.Length && source[i + 1] == '/')
            {
                i += 2;
                while (i < source.Length && source[i] != '\n')
                {
                    i++;
                }
                continue;
            }

            if (c == '/' && i + 1 < source.Length && source[i + 1] == '*')
            {
                i += 2;
                var closed = false;
                while (i + 1 < source.Length)
                {
                    if (source[i] == '\n')
                    {
                        chars[len++] = '\n';
                    }
                    if (source[i] == '*' && source[i + 1] == '/')
                    {
                        i += 2;
                        closed = true;
                        break;
                    }
                    i++;
                }

                if (!closed)
                {
                    unclosedBlockComment = true;
                    break;
                }
                continue;
            }

            if (c == '"')
            {
                i++;
                while (i < source.Length)
                {
                    if (source[i] == '\\' && i + 1 < source.Length)
                    {
                        i += 2;
                        continue;
                    }
                    if (source[i] == '"')
                    {
                        i++;
                        break;
                    }
                    if (source[i] == '\n')
                    {
                        chars[len++] = '\n';
                    }
                    i++;
                }
                continue;
            }

            chars[len++] = c;
            i++;
        }

        return new string(chars, 0, len);
    }

    [GeneratedRegex(@"^\s*(?:(?://[^\n]*\n)|(?:/\*[\s\S]*?\*/)|\s)*Shader\s+""[^""]+""\s*\{", RegexOptions.CultureInvariant)]
    private static partial Regex ShaderHeaderRegex();

    [GeneratedRegex(@"\bSubShader\b", RegexOptions.CultureInvariant)]
    private static partial Regex SubShaderRegex();

    [GeneratedRegex(@"\bPass\b", RegexOptions.CultureInvariant)]
    private static partial Regex PassRegex();

    [GeneratedRegex(@"\bCGPROGRAM\b", RegexOptions.CultureInvariant)]
    private static partial Regex CgProgramRegex();

    [GeneratedRegex(@"\bENDCG\b", RegexOptions.CultureInvariant)]
    private static partial Regex EndCgRegex();

    [GeneratedRegex(@"\bHLSLPROGRAM\b", RegexOptions.CultureInvariant)]
    private static partial Regex HlslProgramRegex();

    [GeneratedRegex(@"\bENDHLSL\b", RegexOptions.CultureInvariant)]
    private static partial Regex EndHlslRegex();

    [GeneratedRegex(@"#\s*pragma\s+vertex\s+[A-Za-z_][A-Za-z0-9_]*", RegexOptions.CultureInvariant)]
    private static partial Regex PragmaVertexRegex();

    [GeneratedRegex(@"#\s*pragma\s+fragment\s+[A-Za-z_][A-Za-z0-9_]*", RegexOptions.CultureInvariant)]
    private static partial Regex PragmaFragmentRegex();
}
