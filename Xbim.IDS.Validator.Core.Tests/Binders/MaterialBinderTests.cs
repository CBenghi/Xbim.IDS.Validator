using FluentAssertions;
using Microsoft.Extensions.Logging;
using Xbim.IDS.Validator.Core.Binders;
using Xbim.InformationSpecifications;
using Xunit.Abstractions;
using Xbim.IDS.Validator.Core.Extensions;
using static Xbim.InformationSpecifications.RequirementCardinalityOptions;

namespace Xbim.IDS.Validator.Core.Tests.Binders
{
    public class MaterialBinderTests : BaseBinderTests
    {
        public MaterialBinderTests(ITestOutputHelper output) : base(output)
        {
            Binder = new MaterialFacetBinder(GetLogger<MaterialFacetBinder>());
            Binder.Initialise(BinderContext);
        }

        /// <summary>
        /// System under test
        /// </summary>
        MaterialFacetBinder Binder { get; }

        [InlineData("Brick, Common", 3)]
        [InlineData("brick, common", 0)] // Case-sensitive by default (IDS 1.0)
        [InlineData("brick, common", 3, ConstraintType.Exact, CaseInsensitiveFacets.Material)]
        [InlineData("Vapor Retarder", 1)]
        [InlineData("Brick.*", 3, ConstraintType.Pattern)]
        [InlineData("Concrete.*", 6, ConstraintType.Pattern)]
        [InlineData(".*Sand.*", 3, ConstraintType.Pattern)]
        [Theory]
        public void Can_Query_By_Materials(string materialName, int expectedCount, ConstraintType conType = ConstraintType.Exact, CaseInsensitiveFacets caseInsensitiveFacets = CaseInsensitiveFacets.None)
        {
            Binder.SetOptions(new VerificationOptions { CaseInsensitiveFacets = caseInsensitiveFacets });

            MaterialFacet facet = new MaterialFacet
            {
                Value = new ValueConstraint()
            };
            switch(conType)
            {
                case ConstraintType.Exact:
                    facet.Value.AddAccepted(new ExactConstraint(materialName)); break;

                case ConstraintType.Pattern:
                    facet.Value.AddAccepted(new PatternConstraint(materialName)); break;
            }

            // Act
            var expression = Binder.BindSelectionExpression(query.InstancesExpression, facet);

            // Assert

            var result = query.Execute(expression, Model);
            result.Should().HaveCount(expectedCount);

        }

        [InlineData(37554, "Steel, Chrome Plated", ValidationStatus.Pass, CaseInsensitiveFacets.None)]
        [InlineData(10993, "Door - Handle", ValidationStatus.Pass, CaseInsensitiveFacets.None)]
        [InlineData(1752, "Brick, Common", ValidationStatus.Pass, CaseInsensitiveFacets.None)]
        [InlineData(1752, "brick, common", ValidationStatus.Fail, CaseInsensitiveFacets.None)]
        [InlineData(1752, "brick, common", ValidationStatus.Pass, CaseInsensitiveFacets.Material)]
        [InlineData(1752, "Plaster", ValidationStatus.Pass, CaseInsensitiveFacets.None)]
        [Theory]
        public void CanValidateMaterialsForEntity(int entityLabel, string material, ValidationStatus expectedStatus, CaseInsensitiveFacets caseInsensitiveFacets)
        {
            Binder.SetOptions(new VerificationOptions { CaseInsensitiveFacets = caseInsensitiveFacets });

            var instance = Model.Instances[entityLabel];
            MaterialFacet facet = new MaterialFacet()
            {
                Value = new ValueConstraint(material)
            };

#pragma warning disable CS0618 // Type or member is obsolete
            var group = new FacetGroup();
#pragma warning restore CS0618 // Type or member is obsolete
            group.Facets.Add(facet);

            var validationResult = new IdsValidationResult(instance, group);

            Binder.ValidateEntity(instance, facet, Cardinality.Expected, validationResult);

            foreach (var message in validationResult.Messages)
            {
                var level = message.Status == ValidationStatus.Fail ? LogLevel.Warning : LogLevel.Information;
                logger.Log(level, "Message: {message}", message);
            }

            if (expectedStatus == ValidationStatus.Pass)
            {
                validationResult.Successful.Should().NotBeEmpty();
                validationResult.Failures.Should().BeEmpty();
            }
            else
            {
                validationResult.Failures.Should().NotBeEmpty();
            }
            validationResult.ValidationStatus.Should().Be(expectedStatus);

        }

    }
}
