using System.Net.Http.Headers;
using Braintrust.Sdk.Config;

namespace Braintrust.Sdk.Api;

/// <summary>
/// Attaches the Braintrust API key and default HTTP headers to outgoing REST requests.
///
/// The generated client builds its own <see cref="HttpRequestMessage"/> instances and
/// exposes only a synchronous PrepareRequest hook, so authentication is applied here
/// instead - a handler can await the key without blocking.
/// </summary>
internal sealed class BearerTokenHandler : DelegatingHandler
{
    private readonly BraintrustConfig _config;
    private readonly HttpRequestHeaders? _transportDefaultHeaders;

    public BearerTokenHandler(BraintrustConfig config, HttpMessageHandler innerHandler,
        HttpRequestHeaders? transportDefaultHeaders = null)
        : base(innerHandler)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _transportDefaultHeaders = transportDefaultHeaders;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var apiKey = await _config.GetRequiredApiKeyAsync(cancellationToken).ConfigureAwait(false);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        if (!request.Headers.Accept.Any())
        {
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        }

        if (!request.Headers.Contains(SdkVersion.UserAgentHeader) &&
            _transportDefaultHeaders?.Contains(SdkVersion.UserAgentHeader) != true)
        {
            request.Headers.Add(SdkVersion.UserAgentHeader, SdkVersion.UserAgentProduct);
        }

        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
