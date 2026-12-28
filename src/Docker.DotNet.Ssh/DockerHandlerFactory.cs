namespace Docker.DotNet.Ssh;

public sealed class DockerHandlerFactory : IDockerHandlerFactory<SshTransportOptions>
{
    private DockerHandlerFactory()
    {
    }

    public static IDockerHandlerFactory<SshTransportOptions> Instance { get; }
        = new DockerHandlerFactory();

    public ResolvedTransport CreateHandler(ResolvedClientOptions clientOptions, ILogger logger)
    {
        var transportOptions = new SshTransportOptions();
        return CreateHandler(transportOptions, clientOptions, logger);
    }

    public ResolvedTransport CreateHandler(SshTransportOptions transportOptions, ResolvedClientOptions clientOptions, ILogger logger)
    {
        if (clientOptions is null)
        {
            throw new ArgumentNullException(nameof(clientOptions));
        }

        var uri = clientOptions.Endpoint;

        Validate(uri);

        if (clientOptions.AuthProvider.TlsEnabled)
        {
            throw new NotSupportedException("TLS is not supported over SSH.");
        }

        var arguments = GetArguments(uri, transportOptions.ConnectTimeout);
        uri = new UriBuilder(Uri.UriSchemeHttp, "docker").Uri;

        var streamOpener = new ManagedHandler.StreamOpener((_, _, _) =>
        {
            var clientPath = DockerSshStream.FindClient();
            var dockerStream = new DockerSshStream(clientPath, arguments);
            return Task.FromResult<Stream>(dockerStream);
        });

        // The SSH client connects to the endpoint, so an HTTP proxy does not apply.
        var handler = new ManagedHandler(streamOpener, logger) { UseProxy = false };
        transportOptions.ConfigureHandler(handler);

        return new ResolvedTransport(handler, uri);
    }

    public Task<WriteClosableStream> HijackStreamAsync(HttpContent content)
    {
        if (content is not HttpConnectionResponseContent hijackable)
        {
            throw new NotSupportedException("The content type is not supported for stream hijacking.");
        }

        return Task.FromResult(hijackable.HijackStream());
    }

    private static string GetArguments(Uri endpoint, TimeSpan connectTimeout)
    {
        var connectTimeoutSeconds = (int)Math.Ceiling(connectTimeout.TotalSeconds);

        // The escaped authority is a valid SSH destination and needs no quoting.
        var destination = endpoint.GetLeftPart(UriPartial.Authority);

        // System.Uri lowercases the host, but host names in the SSH configuration
        // are case-sensitive. Restore the original casing, except for the scheme,
        // which the SSH client only accepts in lowercase.
        var destinationIndex = endpoint.OriginalString.IndexOf(destination, StringComparison.OrdinalIgnoreCase);

        if (destinationIndex >= 0)
        {
            const string scheme = "ssh://";
            destination = scheme + endpoint.OriginalString.Substring(destinationIndex + scheme.Length, destination.Length - scheme.Length);
        }

        var socketPath = endpoint.AbsolutePath;
        var host = socketPath == "/" ? string.Empty : $" --host=unix://{socketPath}";

        // Batch mode fails instead of prompting for a password
        // or an unknown host key.
        return $"-T -o BatchMode=yes -o ConnectTimeout={connectTimeoutSeconds} -- {destination} docker{host} system dial-stdio";
    }

    private static void Validate(Uri endpoint)
    {
        var scheme = endpoint.Scheme;

        if (!string.Equals(scheme, "ssh", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"The selected '{nameof(SshTransportOptions)}' can only be used with endpoint scheme 'ssh', but '{scheme}' was provided.");
        }

        if (endpoint.Host.Length == 0)
        {
            throw new InvalidOperationException("The SSH endpoint does not contain a host. Use the form 'ssh://user@host'.");
        }

        // Process arguments are visible to other users.
        if (endpoint.UserInfo.Contains(":"))
        {
            throw new InvalidOperationException("The SSH endpoint must not contain a password. Use an SSH key or agent instead.");
        }

        // The remote shell interprets the socket path.
        if (!endpoint.AbsolutePath.All(c => c < 128 && (char.IsLetterOrDigit(c) || "/._-".Contains(c))))
        {
            throw new InvalidOperationException($"The SSH endpoint socket path '{endpoint.AbsolutePath}' contains unsupported characters. Use only ASCII letters, digits, '/', '.', '_', and '-'.");
        }
    }
}