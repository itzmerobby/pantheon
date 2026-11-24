using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Hosting;
using Pantheon.AspNet.Blazor;
using Pantheon.AspNet;
using Xunit;

namespace Pantheon.AspNet.Blazor.Tests;

public sealed class BlazorModuleTests
{
    [Fact]
    public async Task ConfigureApplication_MapsRootComponentForStaticRendering()
    {
        var builder = ModularWebApplication.CreateBuilder([]);
        builder.Builder.WebHost.UseUrls("http://127.0.0.1:0");
        var module = new BlazorModule<TestApp>();
        module.ConfigureBuilder(builder);

        using var app = builder.Build();
        module.ConfigureApplication(app);

        await app.StartAsync();
        try
        {
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            using var response = await client.GetAsync("/");
            var responseBody = await response.Content.ReadAsStringAsync();

            Assert.True(
                response.StatusCode == System.Net.HttpStatusCode.OK,
                $"Expected 200 OK, got {(int)response.StatusCode}: {responseBody}");
        }
        finally
        {
            await app.StopAsync();
        }
    }

    [Fact]
    public async Task EnableInteractiveModes_RegistersTheirEndpoints()
    {
        var builder = ModularWebApplication.CreateBuilder([]);
        builder.Builder.WebHost.UseUrls("http://127.0.0.1:0");
        var module = new BlazorModule<TestApp>();
        module.FluentConfiguration.EnableInteractiveAuto();
        module.ConfigureBuilder(builder);

        Assert.Contains(
            builder.Services,
            descriptor => descriptor.ServiceType.FullName?.Contains("WebAssembly") == true);

        using var app = builder.Build();
        module.ConfigureApplication(app);

        await app.StartAsync();
        try
        {
            using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
            using var response = await client.PostAsync(
                "/_blazor/negotiate?negotiateVersion=1",
                new StringContent(string.Empty));

            Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        }
        finally
        {
            await app.StopAsync();
        }
    }

    [Fact]
    public void AddAdditionalAssemblies_RejectsNullAssemblies()
    {
        var configuration = new BlazorFluentConfiguration();

        Assert.Throws<ArgumentNullException>(() => configuration.AddAdditionalAssemblies(null!));
    }

    [Route("/")]
    public sealed class TestApp : ComponentBase;
}
