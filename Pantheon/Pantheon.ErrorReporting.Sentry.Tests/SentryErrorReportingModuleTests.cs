using Microsoft.Extensions.DependencyInjection;
using Pantheon.AspNet;
using Pantheon.ErrorReporting;
using Sentry.Extensibility;
using Xunit;

namespace Pantheon.ErrorReporting.Sentry.Tests
{
    public sealed class SentryErrorReportingModuleTests
    {
        [Fact]
        public void ConfigureBuilder_WebApplication_RegistersErrorReporter()
        {
            var builder = ModularWebApplication.CreateBuilder([]);
            var module = new SentryErrorReportingModule();
            module.FluentConfiguration
                .UseDsn("https://public@example.com/1")
                .Configure(options =>
                    options.TracesSampleRate = 0);

            module.ConfigureBuilder(builder);
            using var app = builder.Build();

            var reporter = app.Services.GetRequiredService<IErrorReporter>();
            Assert.IsType<SentryErrorReporter>(reporter);
        }

        [Fact]
        public async Task CaptureOperations_AreCancelable()
        {
            var reporter = new SentryErrorReporter(HubAdapter.Instance);
            using var cancellationSource = new CancellationTokenSource();
            cancellationSource.Cancel();

            await Assert.ThrowsAsync<OperationCanceledException>(
                () => reporter.CaptureExceptionAsync(
                    new InvalidOperationException("Failure."),
                    cancellationToken: cancellationSource.Token));
        }

        [Fact]
        public async Task CaptureMessageAsync_RejectsBlankMessage()
        {
            var reporter = new SentryErrorReporter(HubAdapter.Instance);

            await Assert.ThrowsAsync<ArgumentException>(
                () => reporter.CaptureMessageAsync(" "));
        }
    }
}
