namespace Docker.DotNet;

public sealed class DockerClient : IDockerClient
{
    internal readonly IEnumerable<ApiResponseErrorHandlingDelegate> NoErrorHandlers = Enumerable.Empty<ApiResponseErrorHandlingDelegate>();

    private const string UserAgent = "Docker.DotNet";

    private readonly HttpClient _client;

    private readonly ResolvedClientOptions _clientOptions;

    private readonly Uri _effectiveEndpoint;

    private readonly IStreamHijacker _hijack;

    internal DockerClient(
        HttpMessageHandler handler,
        ResolvedClientOptions clientOptions,
        Uri effectiveEndpoint,
        IStreamHijacker hijack)
    {
        _client = new HttpClient(handler, true);
        _client.Timeout = Timeout.InfiniteTimeSpan;

        _clientOptions = clientOptions;
        _effectiveEndpoint = effectiveEndpoint;
        _hijack = hijack;

        Options = clientOptions;
        System = new SystemOperations(this);
        Containers = new ContainerOperations(this);
        Images = new ImageOperations(this);
        Networks = new NetworkOperations(this);
        Volumes = new VolumeOperations(this);
        Secrets = new SecretsOperations(this);
        Configs = new ConfigOperations(this);
        Distribution = new DistributionOperations(this);
        Swarm = new SwarmOperations(this);
        Tasks = new TasksOperations(this);
        Plugin = new PluginOperations(this);
        Exec = new ExecOperations(this);
    }

    public ResolvedClientOptions Options { get; }

    public ISystemOperations System { get; }

    public IContainerOperations Containers { get; }

    public IImageOperations Images { get; }

    public INetworkOperations Networks { get; }

    public IVolumeOperations Volumes { get; }

    public ISecretsOperations Secrets { get; }

    public IConfigOperations Configs { get; }

    public IDistributionOperations Distribution { get; }

    public ISwarmOperations Swarm { get; }

    public ITasksOperations Tasks { get; }

    public IPluginOperations Plugin { get; }

    public IExecOperations Exec { get; }

    internal static JsonSerializer JsonSerializer => JsonSerializer.Instance;

    public void Dispose()
    {
        _client.Dispose();
    }

    internal Task MakeRequestAsync(
        IEnumerable<ApiResponseErrorHandlingDelegate> errorHandlers,
        HttpMethod method,
        string path,
        CancellationToken cancellationToken)
    {
        return MakeRequestAsync<NoContent>(errorHandlers, method, path, null, null, cancellationToken);
    }

    internal Task<T> MakeRequestAsync<T>(
        IEnumerable<ApiResponseErrorHandlingDelegate> errorHandlers,
        HttpMethod method,
        string path,
        CancellationToken cancellationToken)
    {
        return MakeRequestAsync<T>(errorHandlers, method, path, null, null, cancellationToken);
    }

    internal Task MakeRequestAsync(
        IEnumerable<ApiResponseErrorHandlingDelegate> errorHandlers,
        HttpMethod method,
        string path,
        IQueryString? queryString,
        CancellationToken cancellationToken)
    {
        return MakeRequestAsync<NoContent>(errorHandlers, method, path, queryString, null, cancellationToken);
    }

    internal Task<T> MakeRequestAsync<T>(
        IEnumerable<ApiResponseErrorHandlingDelegate> errorHandlers,
        HttpMethod method,
        string path,
        IQueryString? queryString,
        CancellationToken cancellationToken)
    {
        return MakeRequestAsync<T>(errorHandlers, method, path, queryString, null, cancellationToken);
    }

    internal Task MakeRequestAsync(
        IEnumerable<ApiResponseErrorHandlingDelegate> errorHandlers,
        HttpMethod method,
        string path,
        IQueryString? queryString,
        IRequestContent? body,
        CancellationToken cancellationToken)
    {
        return MakeRequestAsync<NoContent>(errorHandlers, method, path, queryString, body, null, cancellationToken);
    }

    internal Task<T> MakeRequestAsync<T>(
        IEnumerable<ApiResponseErrorHandlingDelegate> errorHandlers,
        HttpMethod method,
        string path,
        IQueryString? queryString,
        IRequestContent? body,
        CancellationToken cancellationToken)
    {
        return MakeRequestAsync<T>(errorHandlers, method, path, queryString, body, null, cancellationToken);
    }

    internal Task MakeRequestAsync(
        IEnumerable<ApiResponseErrorHandlingDelegate> errorHandlers,
        HttpMethod method,
        string path,
        IQueryString? queryString,
        IRequestContent? body,
        IDictionary<string, string>? headers,
        CancellationToken cancellationToken)
    {
        return MakeRequestAsync<NoContent>(errorHandlers, method, path, queryString, body, headers, cancellationToken);
    }

    internal Task<T> MakeRequestAsync<T>(
        IEnumerable<ApiResponseErrorHandlingDelegate> errorHandlers,
        HttpMethod method,
        string path,
        IQueryString? queryString,
        IRequestContent? body,
        IDictionary<string, string>? headers,
        CancellationToken cancellationToken)
    {
        return MakeRequestAsync<T>(errorHandlers, method, path, queryString, body, headers, _clientOptions.Timeout, cancellationToken);
    }

    internal Task MakeRequestAsync(
        IEnumerable<ApiResponseErrorHandlingDelegate> errorHandlers,
        HttpMethod method,
        string path,
        IQueryString? queryString,
        IRequestContent? body,
        IDictionary<string, string>? headers,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        return MakeRequestAsync<NoContent>(errorHandlers, method, path, queryString, body, headers, timeout, cancellationToken);
    }

    internal async Task<T> MakeRequestAsync<T>(
        IEnumerable<ApiResponseErrorHandlingDelegate> errorHandlers,
        HttpMethod method,
        string path,
        IQueryString? queryString,
        IRequestContent? body,
        IDictionary<string, string>? headers,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        using var response = await PrivateMakeRequestAsync(timeout, HttpCompletionOption.ResponseContentRead, method, path, queryString, headers, body, cancellationToken)
            .ConfigureAwait(false);

        await HandleIfErrorResponseAsync(response.StatusCode, response, errorHandlers)
            .ConfigureAwait(false);

        if (typeof(T) == typeof(NoContent))
        {
            return default!;
        }

        return await JsonSerializer.DeserializeAsync<T>(response.Content, cancellationToken)
            .ConfigureAwait(false);
    }

    internal Task<StandardStreamResponse> MakeRequestForStreamAsync(
        IEnumerable<ApiResponseErrorHandlingDelegate> errorHandlers,
        HttpMethod method,
        string path,
        CancellationToken cancellationToken)
    {
        return MakeRequestForStreamAsync(errorHandlers, method, path, null, cancellationToken);
    }

    internal Task<StandardStreamResponse> MakeRequestForStreamAsync(
        IEnumerable<ApiResponseErrorHandlingDelegate> errorHandlers,
        HttpMethod method,
        string path,
        IQueryString? queryString,
        CancellationToken cancellationToken)
    {
        return MakeRequestForStreamAsync(errorHandlers, method, path, queryString, null, cancellationToken);
    }

    internal Task<StandardStreamResponse> MakeRequestForStreamAsync(
        IEnumerable<ApiResponseErrorHandlingDelegate> errorHandlers,
        HttpMethod method,
        string path,
        IQueryString? queryString,
        IRequestContent? body,
        CancellationToken cancellationToken)
    {
        return MakeRequestForStreamAsync(errorHandlers, method, path, queryString, body, null, cancellationToken);
    }

    internal Task<StandardStreamResponse> MakeRequestForStreamAsync(
        IEnumerable<ApiResponseErrorHandlingDelegate> errorHandlers,
        HttpMethod method,
        string path,
        IQueryString? queryString,
        IRequestContent? body,
        IDictionary<string, string>? headers,
        CancellationToken cancellationToken)
    {
        return MakeRequestForStreamAsync(errorHandlers, method, path, queryString, body, headers, Timeout.InfiniteTimeSpan, cancellationToken);
    }

    internal async Task<StandardStreamResponse> MakeRequestForStreamAsync(
        IEnumerable<ApiResponseErrorHandlingDelegate> errorHandlers,
        HttpMethod method,
        string path,
        IQueryString? queryString,
        IRequestContent? body,
        IDictionary<string, string>? headers,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var response = await PrivateMakeRequestAsync(timeout, HttpCompletionOption.ResponseHeadersRead, method, path, queryString, headers, body, cancellationToken)
            .ConfigureAwait(false);

        try
        {
            await HandleIfErrorResponseAsync(response.StatusCode, response, errorHandlers)
                .ConfigureAwait(false);

            var stream = await response.Content.ReadAsStreamAsync()
                .ConfigureAwait(false);

            return new StandardStreamResponse(response, stream);
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    internal async Task<HttpResponseMessage> MakeRequestForRawResponseAsync(
        HttpMethod method,
        string path,
        IQueryString? queryString,
        IRequestContent? body,
        IDictionary<string, string>? headers,
        CancellationToken cancellationToken)
    {
        var response = await PrivateMakeRequestAsync(Timeout.InfiniteTimeSpan, HttpCompletionOption.ResponseHeadersRead, method, path, queryString, headers, body, cancellationToken)
            .ConfigureAwait(false);

        await HandleIfErrorResponseAsync(response.StatusCode, response, null)
            .ConfigureAwait(false);

        return response;
    }

    internal async Task<StandardStreamResponse> MakeRequestForStreamedResponseAsync(
        IEnumerable<ApiResponseErrorHandlingDelegate> errorHandlers,
        HttpMethod method,
        string path,
        IQueryString? queryString,
        CancellationToken cancellationToken)
    {
        var response = await PrivateMakeRequestAsync(Timeout.InfiniteTimeSpan, HttpCompletionOption.ResponseHeadersRead, method, path, queryString, null, null, cancellationToken)
            .ConfigureAwait(false);

        try
        {
            await HandleIfErrorResponseAsync(response.StatusCode, response, errorHandlers)
                .ConfigureAwait(false);

            var stream = await response.Content.ReadAsStreamAsync()
                .ConfigureAwait(false);

            return new StandardStreamResponse(response, stream);
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    internal Task<HijackedStreamResponse> MakeRequestForHijackedStreamAsync(
        IEnumerable<ApiResponseErrorHandlingDelegate> errorHandlers,
        HttpMethod method,
        string path,
        IQueryString? queryString,
        IRequestContent? body,
        IDictionary<string, string>? headers,
        CancellationToken cancellationToken)
    {
        return MakeRequestForHijackedStreamAsync(errorHandlers, method, path, queryString, body, headers, Timeout.InfiniteTimeSpan, cancellationToken);
    }

    internal async Task<HijackedStreamResponse> MakeRequestForHijackedStreamAsync(
        IEnumerable<ApiResponseErrorHandlingDelegate> errorHandlers,
        HttpMethod method,
        string path,
        IQueryString? queryString,
        IRequestContent? body,
        IDictionary<string, string>? headers,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        // The Docker Engine API docs sounds like these headers are optional, but if they
        // aren't include in the request, the daemon doesn't set up the raw stream
        // correctly. Either the headers are always required, or they're necessary
        // specifically in Docker Desktop environments because of some internal communication
        // (using a proxy).

        if (headers == null)
        {
            headers = new Dictionary<string, string>();
        }

        headers.Add("Upgrade", "tcp");
        headers.Add("Connection", "upgrade");

        // Lets the transport track the socket of the hijacked connection,
        // so the stream can close only its write side.
        using var hijackScope = HijackScope.Begin();

        var response = await PrivateMakeRequestAsync(timeout, HttpCompletionOption.ResponseHeadersRead, method, path, queryString, headers, body, cancellationToken)
            .ConfigureAwait(false);

        try
        {
            await HandleIfErrorResponseAsync(response.StatusCode, response, errorHandlers)
                .ConfigureAwait(false);

            var stream = await _hijack.HijackStreamAsync(response.Content)
                .ConfigureAwait(false);

            return new HijackedStreamResponse(response, stream);
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    private async Task<HttpResponseMessage> PrivateMakeRequestAsync(
        TimeSpan timeout,
        HttpCompletionOption completionOption,
        HttpMethod method,
        string path,
        IQueryString? queryString,
        IDictionary<string, string>? headers,
        IRequestContent? data,
        CancellationToken cancellationToken)
    {
        using var request = PrepareRequest(method, path, queryString, headers, data);

        if (Timeout.InfiniteTimeSpan == timeout)
        {
#if NET
            return await _client.SendAsync(request, completionOption, cancellationToken)
                .ConfigureAwait(false);
#else
            var tcs = new TaskCompletionSource<HttpResponseMessage>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            using var registration = cancellationToken.Register(
                () => tcs.TrySetCanceled(cancellationToken));

            return await await Task.WhenAny(tcs.Task, _client.SendAsync(request, completionOption, cancellationToken))
                .ConfigureAwait(false);
#endif
        }
        else
        {
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            linkedCts.CancelAfter(timeout);

            return await _client.SendAsync(request, completionOption, linkedCts.Token)
                .ConfigureAwait(false);
        }
    }

    private HttpRequestMessage PrepareRequest(HttpMethod method, string path, IQueryString? queryString, IDictionary<string, string>? headers, IRequestContent? data)
    {
        if (string.IsNullOrEmpty(path))
        {
            throw new ArgumentNullException(nameof(path));
        }

        var request = new HttpRequestMessage(method, HttpUtility.BuildUri(_effectiveEndpoint, _clientOptions.ApiVersion, path, queryString));
        request.Version = HttpVersion.Version11;
        request.Headers.Add("User-Agent", UserAgent);

        var customHeaders = headers == null
            ? _clientOptions.Headers
            : _clientOptions.Headers.Concat(headers);

        foreach (var header in customHeaders)
        {
            request.Headers.Add(header.Key, header.Value);
        }

        if (data != null)
        {
            var requestContent = data.GetContent(); // make the call only once.
            request.Content = requestContent;
        }

        return request;
    }

    private static async Task HandleIfErrorResponseAsync(HttpStatusCode statusCode, HttpResponseMessage response, IEnumerable<ApiResponseErrorHandlingDelegate>? handlers)
    {
        var isErrorResponse = (statusCode < HttpStatusCode.OK || statusCode >= HttpStatusCode.BadRequest) && statusCode != HttpStatusCode.SwitchingProtocols;

        string? responseBody = null;

        if (isErrorResponse)
        {
            // If it is not an error response, we do not read the response body because the caller may wish to consume it.
            // If it is an error response, we do because there is nothing else going to be done with it anyway, and
            // we want to report the response body in the error message as it contains potentially useful info.
            responseBody = await response.Content.ReadAsStringAsync()
                .ConfigureAwait(false);
        }

        // If no customer handlers just default the response.
        if (handlers != null)
        {
            foreach (var handler in handlers)
            {
                handler(statusCode, responseBody);
            }
        }

        // No custom handler was fired. Default the response for generic success/failures.
        if (isErrorResponse)
        {
            throw new DockerApiException(statusCode, responseBody);
        }
    }

    private struct NoContent;
}

internal delegate void ApiResponseErrorHandlingDelegate(HttpStatusCode statusCode, string? responseBody);