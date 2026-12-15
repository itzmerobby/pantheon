using Xunit;

namespace Pantheon.ErrorReporting.Tests
{
    public sealed class NullErrorReporterTests
    {
        [Fact]
        public async Task CaptureExceptionAsync_AcceptsAnException()
        {
            var reporter = new NullErrorReporter();

            await reporter.CaptureExceptionAsync(new InvalidOperationException("Failure."));
        }

        [Fact]
        public async Task CaptureMessageAsync_AcceptsAMessage()
        {
            var reporter = new NullErrorReporter();

            await reporter.CaptureMessageAsync(
                "Application event.",
                ErrorSeverity.Warning);
        }

        [Fact]
        public async Task FlushAsync_CompletesWithoutPendingReports()
        {
            var reporter = new NullErrorReporter();

            await reporter.FlushAsync();
        }

        [Fact]
        public async Task CaptureExceptionAsync_RejectsNullException()
        {
            var reporter = new NullErrorReporter();

            await Assert.ThrowsAsync<ArgumentNullException>(
                () => reporter.CaptureExceptionAsync(null!));
        }

        [Fact]
        public async Task CaptureMessageAsync_RejectsBlankMessage()
        {
            var reporter = new NullErrorReporter();

            await Assert.ThrowsAsync<ArgumentException>(
                () => reporter.CaptureMessageAsync(" "));
        }

        [Fact]
        public async Task Operations_RespectCancellation()
        {
            var reporter = new NullErrorReporter();
            using var cancellationSource = new CancellationTokenSource();
            cancellationSource.Cancel();

            await Assert.ThrowsAsync<OperationCanceledException>(
                () => reporter.FlushAsync(cancellationSource.Token));
        }
    }
}
