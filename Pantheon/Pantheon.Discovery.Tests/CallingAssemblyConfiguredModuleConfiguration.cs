namespace Pantheon.Discovery.Fixtures
{
    public sealed class CallingAssemblyConfiguredModuleConfiguration :
        IModuleConfiguration<CallingAssemblyFluentConfiguration>
    {
        public void Configure(CallingAssemblyFluentConfiguration fluentConfiguration)
        {
            fluentConfiguration.Name = "configured from calling assembly";
        }
    }
}
