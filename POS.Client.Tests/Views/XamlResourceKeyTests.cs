using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace POS.Client.Tests.Views;

/// <summary>
/// Guards against a view referencing a StaticResource key that no dictionary defines. WPF only
/// reports that when the view is constructed, where it surfaces as a fatal XamlParseException.
/// </summary>
public class XamlResourceKeyTests
{
    private static readonly Regex KeyDef = new("""x:Key\s*=\s*"([^"]+)"|x:Key\s*=\s*'([^']+)'""", RegexOptions.Compiled);
    private static readonly Regex StaticRef = new(@"\{\s*StaticResource\s+(?:ResourceKey\s*=\s*)?([A-Za-z0-9_.]+)\s*\}", RegexOptions.Compiled);

    private static string FindClientDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "POS.Client");
            if (File.Exists(Path.Combine(candidate, "App.xaml"))) return candidate;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("POS.Client folder not found above the test output directory.");
    }

    [Fact]
    public void EveryStaticResourceReferenceHasADefinition()
    {
        var root = FindClientDir();
        var files = Directory.EnumerateFiles(root, "*.xaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")
                     && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .ToList();

        var texts = files.ToDictionary(f => f, File.ReadAllText);
        var defined = texts.Values
            .SelectMany(t => KeyDef.Matches(t).Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value))
            .ToHashSet();

        var missing = texts
            .SelectMany(kv => StaticRef.Matches(kv.Value).Select(m => (File: Path.GetRelativePath(root, kv.Key), Key: m.Groups[1].Value)))
            .Where(r => !defined.Contains(r.Key) && !r.Key.StartsWith("x:", StringComparison.Ordinal) && !r.Key.Contains('.'))
            .Distinct()
            .Select(r => $"{r.File}: {r.Key}")
            .ToList();

        Assert.True(missing.Count == 0, "Undefined StaticResource keys:\n" + string.Join("\n", missing));
    }
}
