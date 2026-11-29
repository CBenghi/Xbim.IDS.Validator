using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;

namespace Xbim.IDS.Validator.Certification.Tests
{
    internal sealed class TestSuiteManifest
    {
        [JsonPropertyName("version")]
        public string Version { get; set; } = string.Empty;

        [JsonPropertyName("tests")]
        public List<CertificationTestCase> Tests { get; set; } = new();
    }

    internal sealed class CertificationTestCase
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("ids")]
        public string Ids { get; set; } = string.Empty;

        [JsonPropertyName("ifc")]
        public string? Ifc { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }

        [JsonPropertyName("outcomes")]
        public List<CertificationOutcome> Outcomes { get; set; } = new();
    }

    internal sealed class CertificationOutcome
    {
        [JsonPropertyName("ifcSchema")]
        public string? IfcSchema { get; set; }

        [JsonPropertyName("expected")]
        public string Expected { get; set; } = string.Empty;
    }

    internal static class CertificationSuiteLoader
    {
        public const string EnvVarName = "IDS_TEST_SUITE_DIR";

        private static readonly string[] CandidatePaths =
        {
            @"C:\Dev\BuildingSmart\IDS\Documentation\ImplementersDocumentation\TestCases"
        };

        public static string? ResolveSuiteBaseDir()
        {
            var fromEnv = Environment.GetEnvironmentVariable(EnvVarName);
            if (!string.IsNullOrWhiteSpace(fromEnv) && File.Exists(Path.Combine(fromEnv, "test-suite.json")))
            {
                return Path.GetFullPath(fromEnv);
            }

            // Walk up from current directory to check for an optional submodule at external/IDS/...
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                var submodulePath = Path.Combine(dir.FullName, "external", "IDS", "Documentation", "ImplementersDocumentation", "TestCases");
                if (File.Exists(Path.Combine(submodulePath, "test-suite.json")))
                {
                    return Path.GetFullPath(submodulePath);
                }
                dir = dir.Parent;
            }

            foreach (var candidate in CandidatePaths)
            {
                if (File.Exists(Path.Combine(candidate, "test-suite.json")))
                {
                    return Path.GetFullPath(candidate);
                }
            }

            return null;
        }

        public static TestSuiteManifest LoadManifest(string baseDir)
        {
            var manifestPath = Path.Combine(baseDir, "test-suite.json");
            var json = File.ReadAllText(manifestPath);
            return JsonSerializer.Deserialize<TestSuiteManifest>(json)
                ?? throw new InvalidOperationException($"Failed to deserialize '{manifestPath}'.");
        }

        public static bool IsInvalidIdsTest(CertificationTestCase test)
        {
            return test.Outcomes.Any(o => string.Equals(o.Expected, "invalid_ids", StringComparison.OrdinalIgnoreCase));
        }

        public static IReadOnlyList<string> ParseIdsIfcVersions(string idsPath)
        {
            var doc = XDocument.Load(idsPath);
            var schemas = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var spec in doc.Descendants().Where(e => e.Name.LocalName == "specification"))
            {
                var attr = spec.Attribute("ifcVersion")?.Value;
                if (string.IsNullOrWhiteSpace(attr))
                    continue;

                foreach (var token in attr.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (seen.Add(token))
                    {
                        schemas.Add(token);
                    }
                }
            }

            return schemas;
        }

        public static CertificationOutcome? ResolveOutcome(CertificationTestCase test, string schema)
        {
            return test.Outcomes.FirstOrDefault(o => string.Equals(o.IfcSchema, schema, StringComparison.OrdinalIgnoreCase))
                ?? test.Outcomes.FirstOrDefault(o => o.IfcSchema is null);
        }

        /// <summary>
        /// Resolves all IFC files for (modelStem, schema) per certification.md:
        /// 1. &lt;baseDir&gt;/&lt;stem&gt;.&lt;schema&gt;.ifc
        /// 2. &lt;baseDir&gt;/&lt;stem&gt;.&lt;variation&gt;.&lt;schema&gt;.ifc (where variation has no '.' characters)
        /// </summary>
        public static IReadOnlyList<string> ResolveModelFiles(string baseDir, string modelStem, string schema)
        {
            var stemFullPath = Path.Combine(baseDir, modelStem.Replace('/', Path.DirectorySeparatorChar));
            var folder = Path.GetDirectoryName(stemFullPath) ?? baseDir;
            var stem = Path.GetFileName(stemFullPath);
            var files = new List<string>();

            if (!Directory.Exists(folder))
            {
                return files;
            }

            var exact = Path.Combine(folder, $"{stem}.{schema}.ifc");
            if (File.Exists(exact))
            {
                files.Add(exact);
            }

            var prefix = $"{stem}.";
            var suffix = $".{schema}.ifc";
            foreach (var candidate in Directory.GetFiles(folder, $"{stem}.*.{schema}.ifc").OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                var fileName = Path.GetFileName(candidate);
                if (!fileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                    !fileName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var variation = fileName.Substring(prefix.Length, fileName.Length - prefix.Length - suffix.Length);
                if (!string.IsNullOrEmpty(variation) && !variation.Contains('.'))
                {
                    files.Add(candidate);
                }
            }

            return files;
        }
    }
}
