using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
#if XbimV6
using Xbim.Common.Configuration;
#endif
using Xbim.IDS.Validator.Core;
using Xbim.IDS.Validator.Tests.Common;
using Xunit;

namespace Xbim.IDS.Validator.Certification.Tests
{
    public class CertificationTestEnvironment : BaseTestEnvironment
    {
        [CollectionDefinition(nameof(CertificationTestEnvironment))]
        public class XunitBootstrap : ICollectionFixture<CertificationTestEnvironment>
        {
        }

        public override void InitialiseEnvironment(IServiceCollection services)
        {
            services
#if XbimV6
                .AddXbimToolkit()
#endif
                .AddIdsValidation()
                .AddLogging(s => s.SetMinimumLevel(LogLevel.Debug));
        }
    }
}
