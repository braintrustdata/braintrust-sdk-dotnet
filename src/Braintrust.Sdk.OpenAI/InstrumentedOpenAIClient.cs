using System.ClientModel.Primitives;
using System.Diagnostics;
using OpenAI;
using OpenAI.Assistants;
using OpenAI.Audio;
using OpenAI.Batch;
using OpenAI.Chat;
using OpenAI.Containers;
using OpenAI.Conversations;
using OpenAI.Embeddings;
using OpenAI.Evals;
using OpenAI.Files;
using OpenAI.FineTuning;
using OpenAI.Graders;
using OpenAI.Images;
using OpenAI.Models;
using OpenAI.Moderations;
using OpenAI.Realtime;
using OpenAI.Responses;
using OpenAI.VectorStores;
using OpenAI.Videos;

namespace Braintrust.Sdk.OpenAI;

/// <summary>
/// Decorator wrapper for OpenAIClient that adds telemetry instrumentation.
///
/// This class wraps an OpenAI client and intercepts method calls to add telemetry.
/// It uses the decorator pattern rather than dynamic proxies since OpenAIClient is a class, not an interface.
/// </summary>
internal sealed class InstrumentedOpenAIClient : OpenAIClient
{
    private readonly OpenAIClient _client;
    private readonly ActivitySource _activitySource;
    private readonly bool _captureMessageContent;

    /// <summary>
    /// Creates an instrumented wrapper for the given OpenAI client.
    /// </summary>
    internal static OpenAIClient Create(
        OpenAIClient client,
        ActivitySource activitySource,
        bool captureMessageContent)
    {
        // A client built with the parameterless constructor (e.g. a mock) has no pipeline to share
        return client?.Pipeline == null
            ? new InstrumentedOpenAIClient(client!, activitySource, captureMessageContent)
            : new InstrumentedOpenAIClient(client, client.Pipeline, activitySource, captureMessageContent);
    }

    private InstrumentedOpenAIClient(
        OpenAIClient client,
        ActivitySource activitySource,
        bool captureMessageContent)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _activitySource = activitySource ?? throw new ArgumentNullException(nameof(activitySource));
        _captureMessageContent = captureMessageContent;
    }

    /// <summary>
    /// Shares the wrapped client's pipeline and endpoint with the base class, so that
    /// Pipeline and Endpoint return the same values as on the wrapped client.
    /// </summary>
    private InstrumentedOpenAIClient(
        OpenAIClient client,
        ClientPipeline pipeline,
        ActivitySource activitySource,
        bool captureMessageContent)
#pragma warning disable OPENAI001 // Endpoint is experimental
        : base(pipeline, new OpenAIClientOptions { Endpoint = client.Endpoint })
#pragma warning restore OPENAI001
    {
        _client = client;
        _activitySource = activitySource ?? throw new ArgumentNullException(nameof(activitySource));
        _captureMessageContent = captureMessageContent;
    }

    /// <summary>
    /// Intercepts GetChatClient to wrap the returned ChatClient with instrumentation.
    /// </summary>
    public override ChatClient GetChatClient(string model)
    {
        var chatClient = _client.GetChatClient(model);
        return InstrumentedChatClient.Create(chatClient, _activitySource, _captureMessageContent);
    }

    /// <summary>
    /// Delegates GetOpenAIFileClient to the wrapped client.
    /// </summary>
    public override OpenAIFileClient GetOpenAIFileClient()
    {
        return _client.GetOpenAIFileClient();
    }

    /// <summary>
    /// Delegates GetEmbeddingClient to the wrapped client.
    /// TODO: Add instrumentation for embeddings if needed.
    /// </summary>
    public override EmbeddingClient GetEmbeddingClient(string model)
    {
        return _client.GetEmbeddingClient(model);
    }

    /// <summary>
    /// Delegates GetImageClient to the wrapped client.
    /// TODO: Add instrumentation for images if needed.
    /// </summary>
    public override ImageClient GetImageClient(string model)
    {
        return _client.GetImageClient(model);
    }

    /// <summary>
    /// Delegates GetAudioClient to the wrapped client.
    /// TODO: Add instrumentation for audio if needed.
    /// </summary>
    public override AudioClient GetAudioClient(string model)
    {
        return _client.GetAudioClient(model);
    }

    /// <summary>
    /// Delegates GetModerationClient to the wrapped client.
    /// TODO: Add instrumentation for moderation if needed.
    /// </summary>
    public override ModerationClient GetModerationClient(string model)
    {
        return _client.GetModerationClient(model);
    }

    // The clients below are delegated without instrumentation.
#pragma warning disable OPENAI001, OPENAI002 // Some of these clients are experimental
    public override AssistantClient GetAssistantClient() => _client.GetAssistantClient();

    public override BatchClient GetBatchClient() => _client.GetBatchClient();

    public override ContainerClient GetContainerClient() => _client.GetContainerClient();

    public override ConversationClient GetConversationClient() => _client.GetConversationClient();

    public override EvaluationClient GetEvaluationClient() => _client.GetEvaluationClient();

    public override FineTuningClient GetFineTuningClient() => _client.GetFineTuningClient();

    public override GraderClient GetGraderClient() => _client.GetGraderClient();

    public override OpenAIModelClient GetOpenAIModelClient() => _client.GetOpenAIModelClient();

    public override RealtimeClient GetRealtimeClient() => _client.GetRealtimeClient();

    public override ResponsesClient GetResponsesClient() => _client.GetResponsesClient();

    public override VectorStoreClient GetVectorStoreClient() => _client.GetVectorStoreClient();

    public override VideoClient GetVideoClient() => _client.GetVideoClient();
#pragma warning restore OPENAI001, OPENAI002
}
