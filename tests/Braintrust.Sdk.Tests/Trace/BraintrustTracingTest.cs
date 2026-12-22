using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Braintrust.Sdk.Config;
using Braintrust.Sdk.Trace;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Exporter;
using OpenTelemetry.Trace;

namespace Braintrust.Sdk.Tests.Trace;

[Collection("BraintrustGlobals")]
public class BraintrustTracingTest
{
    [Theory]
    [InlineData(null, null, null)]
    [InlineData("caller/1.0", "x-test=hello%20world", null)]
    [InlineData(null, "x-test=hello%20world,", null)]
    [InlineData(null, "x-test=hello%20world%2C", null)]
    [InlineData("caller/1.0", "x-test=hello%20world,X-BT-User-Agent=custom/2.0", "custom/2.0")]
    public async Task Otlp_export_sends_product_and_upstream_user_agent(
        string? productOverride, string? headers, string? expectedBraintrustUserAgent)
    {
        using var portReservation = new TcpListener(IPAddress.Loopback, 0);
        portReservation.Start();
        var apiUrl = $"http://127.0.0.1:{((IPEndPoint)portReservation.LocalEndpoint).Port}";
        using var listener = new HttpListener();
        listener.Prefixes.Add(apiUrl + "/");
        portReservation.Stop();
        listener.Start();

        var config = BraintrustConfig.Of(
            ("BRAINTRUST_API_KEY", "test-key"),
            ("BRAINTRUST_API_URL", apiUrl),
            ("BRAINTRUST_TRACES_PATH", "/otel/v1/traces"));
        using var source = new ActivitySource(nameof(Otlp_export_sends_product_and_upstream_user_agent));
        var builder = OpenTelemetry.Sdk.CreateTracerProviderBuilder().AddSource(source.Name);
        builder.ConfigureServices(services => services.Configure<OtlpExporterOptions>(options =>
        {
            options.UserAgentProductIdentifier = productOverride;
            options.Headers = headers;
        }));
        using var logger = LoggerFactory.Create(logging =>
            BraintrustTracing.Enable(config, builder, logging, OpenTelemetry.Sdk.CreateMeterProviderBuilder()));
        using var provider = builder.Build();
        using (var activity = source.StartActivity("test-export"))
        {
            Assert.NotNull(activity);
        }

        var flush = Task.Run(() => provider.ForceFlush());
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var context = await listener.GetContextAsync().WaitAsync(timeout.Token);
        while (context.Request.HttpMethod != "POST" ||
            context.Request.Url?.AbsolutePath != "/otel/v1/traces")
        {
            context.Response.StatusCode = 404;
            context.Response.Close();
            context = await listener.GetContextAsync().WaitAsync(timeout.Token);
        }

        var request = context.Request;
        using (var response = context.Response)
        {
            await request.InputStream.CopyToAsync(Stream.Null, timeout.Token);
            response.StatusCode = 200;
            response.ContentLength64 = 0;
        }

        Assert.True(await flush);
        Assert.Equal("Bearer test-key", request.Headers["Authorization"]);
        Assert.Equal(expectedBraintrustUserAgent ?? $"braintrust-sdk-dotnet/{SdkVersion.Version}",
            request.Headers["x-bt-user-agent"]);
        if (expectedBraintrustUserAgent is null)
        {
            Assert.Contains("x-bt-user-agent", request.Headers.AllKeys);
        }

        Assert.StartsWith((productOverride is null ? "" : productOverride + " ") +
            "OTel-OTLP-Exporter-Dotnet/", request.UserAgent);
        Assert.Equal(headers is null ? null : "hello world", request.Headers["x-test"]);
    }

    [Fact]
    public void Of_CreatesTracerProvider()
    {
        var config = BraintrustConfig.Of(
            ("BRAINTRUST_API_KEY", "test-key"),
            ("BRAINTRUST_API_URL", "https://test-api.example.com")
        );

        using var tracerProvider = BraintrustTracing.CreateTracerProvider(config);

        Assert.NotNull(tracerProvider);
    }

    [Fact]
    public void GetActivitySource_ReturnsActivitySource()
    {
        var activitySource = BraintrustTracing.GetActivitySource();

        Assert.NotNull(activitySource);
        Assert.Equal("braintrust-dotnet", activitySource.Name);
    }

    [Fact]
    public void CreateTracerProvider_DoesNotRequireApiKeyDuringSetup()
    {
        var originalApiKey = Environment.GetEnvironmentVariable("BRAINTRUST_API_KEY");
        Environment.SetEnvironmentVariable("BRAINTRUST_API_KEY", null);

        try
        {
            var config = BraintrustConfig.FromEnvironment();
            using var tracerProvider = BraintrustTracing.CreateTracerProvider(config);

            Assert.NotNull(tracerProvider);
        }
        finally
        {
            Environment.SetEnvironmentVariable("BRAINTRUST_API_KEY", originalApiKey);
        }
    }

    [Fact]
    public void ForceFlushBeforeExport_DoesNotRequireApiKey()
    {
        var originalApiKey = Environment.GetEnvironmentVariable("BRAINTRUST_API_KEY");
        Environment.SetEnvironmentVariable("BRAINTRUST_API_KEY", null);

        try
        {
            var config = BraintrustConfig.FromEnvironment();
            using var tracerProvider = BraintrustTracing.CreateTracerProvider(config);

            Assert.True(BraintrustTracing.ForceFlush());
        }
        finally
        {
            Environment.SetEnvironmentVariable("BRAINTRUST_API_KEY", originalApiKey);
        }
    }
}
