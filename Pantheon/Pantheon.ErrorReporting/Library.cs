namespace Pantheon.ErrorReporting
{
    /// <summary>Describes the severity of an error report.</summary>
    public enum ErrorSeverity
    {
        /// <summary>Diagnostic detail.</summary>
        Debug,

        /// <summary>Informational event.</summary>
        Information,

        /// <summary>Potential problem.</summary>
        Warning,

        /// <summary>Application error.</summary>
        Error,

        /// <summary>Fatal application error.</summary>
        Fatal
    }

    /// <summary>Additional context attached to an error report.</summary>
    public sealed class ErrorReportContext
    {
        /// <summary>Gets string tags used to categorize the report.</summary>
        public IReadOnlyDictionary<string, string> Tags { get; init; } =
            new Dictionary<string, string>();

        /// <summary>Gets structured properties attached to the report.</summary>
        public IReadOnlyDictionary<string, object?> Properties { get; init; } =
            new Dictionary<string, object?>();

        /// <summary>Gets the identifier of the affected user.</summary>
        public string? UserId { get; init; }

        /// <summary>Gets the name of the affected user.</summary>
        public string? UserName { get; init; }
    }

    /// <summary>Captures exceptions and messages for error reporting providers.</summary>
    public interface IErrorReporter
    {
        /// <summary>Captures an exception.</summary>
        Task CaptureExceptionAsync(
            Exception exception,
            ErrorReportContext? context = null,
            CancellationToken cancellationToken = default);

        /// <summary>Captures a message.</summary>
        Task CaptureMessageAsync(
            string message,
            ErrorSeverity severity = ErrorSeverity.Error,
            ErrorReportContext? context = null,
            CancellationToken cancellationToken = default);

        /// <summary>Flushes pending reports to the provider.</summary>
        Task FlushAsync(CancellationToken cancellationToken = default);
    }

    /// <summary>Discards error reports.</summary>
    public sealed class NullErrorReporter : IErrorReporter
    {
        /// <inheritdoc />
        public Task CaptureExceptionAsync(
            Exception exception,
            ErrorReportContext? context = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(exception);
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task CaptureMessageAsync(
            string message,
            ErrorSeverity severity = ErrorSeverity.Error,
            ErrorReportContext? context = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(message);
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task FlushAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }
}
