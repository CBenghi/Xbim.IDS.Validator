using FluentAssertions;
using IdsLib;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xbim.IDS.Validator.Common;
using Xbim.IDS.Validator.Core;
using Xbim.IDS.Validator.Core.Interfaces;
using Xbim.IDS.Validator.Tests.Common;
using Xbim.Ifc;
using Xbim.InformationSpecifications;
using Xunit;
using Xunit.Abstractions;

namespace Xbim.IDS.Validator.Certification.Tests
{
    [Collection(nameof(CertificationTestEnvironment))]
    public class IdsCertificationTests
    {
        private readonly ITestOutputHelper output;
        private readonly ILogger logger;
        private readonly IServiceProvider provider;

        public IdsCertificationTests(ITestOutputHelper output)
        {
            this.output = output;
            provider = BaseTestEnvironment.ServiceProvider;
            logger = BaseTestEnvironment.GetXunitLogger<IdsCertificationTests>(output);
        }

        private static VerificationOptions StrictCertificationOptions => new()
        {
            PerformInPlaceSchemaUpgrade = false,
            PermittedIdsAuditStatuses = VerificationOptions.Strict,
            IfcTypeCaseMode = IfcTypeCaseMode.Preserve,
            CaseInsensitiveFacets = CaseInsensitiveFacets.None,
            IncludeSubtypes = false
        };

        [SkippableTheory]
        [MemberData(nameof(GetInvalidIdsCases))]
        public void InvalidIds_ShouldBeRejected(string? testId, string? relativeIdsPath)
        {
            var baseDir = CertificationSuiteLoader.ResolveSuiteBaseDir();
            Skip.If(baseDir is null, $"IDS certification test suite not found. Set {CertificationSuiteLoader.EnvVarName} to point to TestCases directory.");

            var idsPath = Path.Combine(baseDir!, relativeIdsPath!.Replace('/', Path.DirectorySeparatorChar));
            output.WriteLine($"Test: {testId}");
            output.WriteLine($"IDS:  {idsPath}");

            var idsValidator = provider.GetRequiredService<IIdsValidator>();
            var auditStatus = idsValidator.ValidateIDS(idsPath, logger);

            auditStatus.Should().NotBe(Audit.Status.Ok, $"{testId}: expected invalid_ids to be rejected by IDS audit");
        }

        [SkippableTheory]
        [MemberData(nameof(GetValidIfcExecutionCases))]
        public async Task ValidIds_ShouldMatchExpectedOutcome(string? testId, string? schema, string? relativeIdsPath, string? relativeIfcPath, string? expected)
        {
            var baseDir = CertificationSuiteLoader.ResolveSuiteBaseDir();
            Skip.If(baseDir is null, $"IDS certification test suite not found. Set {CertificationSuiteLoader.EnvVarName} to point to TestCases directory.");

            var idsPath = Path.Combine(baseDir!, relativeIdsPath!.Replace('/', Path.DirectorySeparatorChar));
            var ifcPath = Path.Combine(baseDir!, relativeIfcPath!.Replace('/', Path.DirectorySeparatorChar));

            output.WriteLine($"Test:     {testId}");
            output.WriteLine($"Schema:   {schema}");
            output.WriteLine($"Expected: {expected}");
            output.WriteLine($"IDS:      {idsPath}");
            output.WriteLine($"IFC:      {ifcPath}");

            var idsValidator = provider.GetRequiredService<IIdsValidator>();
            var auditStatus = idsValidator.ValidateIDS(idsPath, logger);
            auditStatus.Should().Be(Audit.Status.Ok, $"{testId}: expected valid IDS file");

            using var model = IfcStore.Open(ifcPath);
            var modelValidator = provider.GetRequiredService<IIdsModelValidator>();
            var outcome = await modelValidator.ValidateAgainstIdsAsync(
                model,
                idsPath,
                logger,
                requirementCompleted: null,
                verificationOptions: StrictCertificationOptions);

            outcome.Status.Should().NotBe(ValidationStatus.Error,
                $"{testId} [{schema}] ({Path.GetFileName(ifcPath)}): unexpected validation error: {outcome.Message}");

            var actual = MapOutcomeToCertificationResult(outcome);
            actual.Should().Be(expected,
                $"{testId} [{schema}] ({Path.GetFileName(ifcPath)}): expected {expected}, got {actual} (raw status: {outcome.Status})");
        }

        [SkippableFact]
        public void AllExecutableTests_ResolveAtLeastOneIfcFile()
        {
            var baseDir = CertificationSuiteLoader.ResolveSuiteBaseDir();
            Skip.If(baseDir is null, $"IDS certification test suite not found. Set {CertificationSuiteLoader.EnvVarName} to point to TestCases directory.");

            var manifest = CertificationSuiteLoader.LoadManifest(baseDir!);
            var missing = new List<string>();

            foreach (var test in manifest.Tests)
            {
                if (CertificationSuiteLoader.IsInvalidIdsTest(test))
                    continue;

                var idsPath = Path.Combine(baseDir!, test.Ids.Replace('/', Path.DirectorySeparatorChar));
                var schemas = CertificationSuiteLoader.ParseIdsIfcVersions(idsPath);

                var hasApplicableSchema = false;
                var resolvedAny = false;

                foreach (var schema in schemas)
                {
                    var outcome = CertificationSuiteLoader.ResolveOutcome(test, schema);
                    if (outcome is null || string.Equals(outcome.Expected, "not_applicable", StringComparison.OrdinalIgnoreCase))
                        continue;

                    hasApplicableSchema = true;
                    if (!string.IsNullOrEmpty(test.Ifc) && CertificationSuiteLoader.ResolveModelFiles(baseDir!, test.Ifc, schema).Count > 0)
                    {
                        resolvedAny = true;
                        break;
                    }
                }

                if (hasApplicableSchema && !resolvedAny)
                {
                    missing.Add($"{test.Id} ({test.Ifc})");
                }
            }

            missing.Should().BeEmpty("every executable test in test-suite.json must resolve to at least one IFC file");
        }

        private static string MapOutcomeToCertificationResult(ValidationOutcome outcome)
        {
            if (outcome.ExecutedRequirements.Any(r => r.Status == ValidationStatus.Error))
            {
                return "error";
            }

            return outcome.Status switch
            {
                ValidationStatus.Pass => "pass",
                ValidationStatus.Inconclusive => "pass", // Optional specs with 0 applicable entities have no failures
                ValidationStatus.Fail => "fail",
                _ => outcome.Status.ToString().ToLowerInvariant()
            };
        }

        public static IEnumerable<object?[]> GetInvalidIdsCases()
        {
            var baseDir = CertificationSuiteLoader.ResolveSuiteBaseDir();
            if (baseDir is null)
            {
                yield return new object?[] { null, null };
                yield break;
            }

            var manifest = CertificationSuiteLoader.LoadManifest(baseDir);
            foreach (var test in manifest.Tests)
            {
                if (CertificationSuiteLoader.IsInvalidIdsTest(test))
                {
                    yield return new object?[] { test.Id, test.Ids };
                }
            }
        }

        public static IEnumerable<object?[]> GetValidIfcExecutionCases()
        {
            var baseDir = CertificationSuiteLoader.ResolveSuiteBaseDir();
            if (baseDir is null)
            {
                yield return new object?[] { null, null, null, null, null };
                yield break;
            }

            var manifest = CertificationSuiteLoader.LoadManifest(baseDir);
            foreach (var test in manifest.Tests)
            {
                if (CertificationSuiteLoader.IsInvalidIdsTest(test) || string.IsNullOrEmpty(test.Ifc))
                    continue;

                var idsPath = Path.Combine(baseDir, test.Ids.Replace('/', Path.DirectorySeparatorChar));
                var schemas = CertificationSuiteLoader.ParseIdsIfcVersions(idsPath);

                foreach (var schema in schemas)
                {
                    var outcome = CertificationSuiteLoader.ResolveOutcome(test, schema);
                    if (outcome is null || string.Equals(outcome.Expected, "not_applicable", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var ifcFiles = CertificationSuiteLoader.ResolveModelFiles(baseDir, test.Ifc, schema);
                    foreach (var ifcFile in ifcFiles)
                    {
                        var relativeIfc = Path.GetRelativePath(baseDir, ifcFile).Replace('\\', '/');
                        yield return new object?[] { test.Id, schema, test.Ids, relativeIfc, outcome.Expected };
                    }
                }
            }
        }
    }
}
