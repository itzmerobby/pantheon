using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Pantheon.AspNet;
using Pantheon.Mail;
using Pantheon.Mail.Smtp;
using Xunit;

namespace Pantheon.Mail.Tests;

public sealed class SmtpEmailProviderTests
{
    private static readonly EmailMessage Message =
        new("user@example.com", "Reset password", "<p>Reset</p>", "Reset");

    [Fact]
    public async Task SendsMessageToConfiguredSmtpServer()
    {
        await using var smtpServer = new LocalSmtpServer();
        var receiveTask = smtpServer.ReceiveMessageAsync();
        var provider = new SmtpEmailProvider(
            "localhost",
            smtpServer.Port,
            "noreply@example.com",
            "Development");

        var result = await provider.SendAsync(Message);
        var receivedMessage = await receiveTask;

        Assert.Equal(SendStatus.Sent, result.Status);
        Assert.Contains("MAIL FROM:<noreply@example.com>", receivedMessage.Commands);
        Assert.Contains("RCPT TO:<user@example.com>", receivedMessage.Commands);
        Assert.Contains("Subject: Reset password", receivedMessage.Data);
        Assert.Contains("text/plain", receivedMessage.Data);
        Assert.Contains("text/html", receivedMessage.Data);
        Assert.Contains("Reset", receivedMessage.Data);
    }

    [Fact]
    public async Task RethrowsCallerCancellation()
    {
        var provider = new SmtpEmailProvider(
            "localhost",
            1025,
            "noreply@example.com");
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => provider.SendAsync(Message, cancellationSource.Token));
    }

    [Theory]
    [InlineData(450, SendStatus.Unavailable)]
    [InlineData(535, SendStatus.Unavailable)]
    [InlineData(550, SendStatus.Rejected)]
    public async Task MapsSmtpResponseCodes(int smtpStatusCode, SendStatus expectedStatus)
    {
        await using var smtpServer = new LocalSmtpServer(smtpStatusCode);
        var receiveTask = smtpServer.ReceiveMessageAsync();
        var provider = new SmtpEmailProvider(
            "localhost",
            smtpServer.Port,
            "noreply@example.com");

        var result = await provider.SendAsync(Message);
        await receiveTask;

        Assert.Equal(expectedStatus, result.Status);
        Assert.Equal($"SMTP {smtpStatusCode}", result.Detail);
    }

    [Fact]
    public void ModuleRegistersProviderAndDeclaresMailDependency()
    {
        var builder = ModularWebApplication.CreateBuilder([]);
        new MailModule().ConfigureBuilder(builder);
        var module = new SmtpMailModule();
        module.FluentConfiguration
            .UseSmtpServer("localhost", 1025)
            .UseSender("noreply@example.com");
        module.ConfigureBuilder(builder);

        using var services = builder.Services.BuildServiceProvider();

        Assert.Equal("SMTP", Assert.Single(services.GetServices<IEmailProvider>()).Name);
        Assert.Contains(typeof(MailModule), module.Dependencies);
    }

    [Fact]
    public void ModuleRequiresSenderConfiguration()
    {
        var builder = ModularWebApplication.CreateBuilder([]);
        var module = new SmtpMailModule();
        module.FluentConfiguration.UseSmtpServer("localhost");

        var exception = Assert.Throws<InvalidOperationException>(
            () => module.ConfigureBuilder(builder));

        Assert.Equal("An SMTP sender address must be configured.", exception.Message);
    }

    private sealed class LocalSmtpServer : IAsyncDisposable
    {
        private readonly TcpListener listener = new(IPAddress.Loopback, 0);
        private readonly int dataResponseCode;

        public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;

        public LocalSmtpServer(int dataResponseCode = 250)
        {
            this.dataResponseCode = dataResponseCode;
            listener.Start();
        }

        public async Task<(string Commands, string Data)> ReceiveMessageAsync()
        {
            using var client = await listener.AcceptTcpClientAsync();
            var stream = client.GetStream();
            using var reader = new StreamReader(
                stream,
                Encoding.ASCII,
                detectEncodingFromByteOrderMarks: false,
                bufferSize: 1024,
                leaveOpen: true);
            using var writer = new StreamWriter(
                stream,
                Encoding.ASCII,
                bufferSize: 1024,
                leaveOpen: true)
            {
                AutoFlush = true,
                NewLine = "\r\n"
            };
            var commands = new StringBuilder();
            var data = new StringBuilder();
            var isReadingMessageData = false;

            await writer.WriteLineAsync("220 localhost ESMTP");
            while (await reader.ReadLineAsync() is { } line)
            {
                if (isReadingMessageData)
                {
                    if (line == ".")
                    {
                        isReadingMessageData = false;
                        await writer.WriteLineAsync($"{dataResponseCode} simulated response");
                    }
                    else
                    {
                        data.AppendLine(line.StartsWith("..", StringComparison.Ordinal) ? line[1..] : line);
                    }

                    continue;
                }

                commands.AppendLine(line);
                if (line.StartsWith("EHLO ", StringComparison.OrdinalIgnoreCase)
                    || line.StartsWith("HELO ", StringComparison.OrdinalIgnoreCase))
                {
                    await writer.WriteLineAsync("250-localhost");
                    await writer.WriteLineAsync("250 8BITMIME");
                }
                else if (line.StartsWith("DATA", StringComparison.OrdinalIgnoreCase))
                {
                    isReadingMessageData = true;
                    await writer.WriteLineAsync("354 End data");
                }
                else if (line.StartsWith("QUIT", StringComparison.OrdinalIgnoreCase))
                {
                    await writer.WriteLineAsync("221 Bye");
                    break;
                }
                else
                {
                    await writer.WriteLineAsync("250 OK");
                }
            }

            return (commands.ToString(), data.ToString());
        }

        public ValueTask DisposeAsync()
        {
            listener.Stop();
            return ValueTask.CompletedTask;
        }
    }
}
