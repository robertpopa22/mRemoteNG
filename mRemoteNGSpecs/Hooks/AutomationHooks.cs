using System.Runtime.Versioning;
using mRemoteNGSpecs.Drivers;
using Reqnroll;

namespace mRemoteNGSpecs.Hooks
{
    /// <summary>
    /// Reqnroll hooks that manage the AppDriver lifecycle for UI automation scenarios.
    /// Tagged with @ui so only UI scenarios pay the startup cost.
    /// </summary>
    [SupportedOSPlatform("windows")]
    [Binding]
    public sealed class AutomationHooks
    {
        private readonly ScenarioContext _scenarioContext;

        public AutomationHooks(ScenarioContext scenarioContext)
        {
            _scenarioContext = scenarioContext;
        }

        [BeforeScenario("ui")]
        public void BeforeUiScenario()
        {
            // The first portable launch migrates Themes into Settings. Keep the shared
            // build intact for the next scenario, including when startup fails.
            var deployment = IsolatedDeployment.Create(_scenarioContext.ScenarioInfo.Title);
            _scenarioContext.Set(deployment);
            var driver = new AppDriver(deployment.ExecutablePath);
            _scenarioContext.Set(driver);
            _scenarioContext.Set(driver.Start());
        }

        [AfterScenario("ui")]
        public void AfterUiScenario()
        {
            try
            {
                if (_scenarioContext.TryGetValue<AppDriver>(out var driver))
                    driver.Dispose();
            }
            finally
            {
                if (_scenarioContext.TryGetValue<IsolatedDeployment>(out var deployment))
                    deployment.Dispose();
            }
        }
    }
}
