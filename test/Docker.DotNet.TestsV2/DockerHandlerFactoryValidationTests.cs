namespace Docker.DotNet.TestsV2;

public sealed class DockerHandlerFactoryValidationTests
{
    public static TheoryData<Func<ResolvedClientOptions, ResolvedTransport>, Uri, string, string>
        InvalidSchemeCases =>
        new()
        {
            {
                options => LegacyHttp.DockerHandlerFactory.Instance.CreateHandler(options, NullLogger.Instance),
                new Uri("npipe://./pipe/docker_engine"),
                "LegacyHttpTransportOptions",
                "tcp', 'http', or 'https"
            },
            {
                options => NativeHttp.DockerHandlerFactory.Instance.CreateHandler(options, NullLogger.Instance),
                new Uri("npipe://./pipe/docker_engine"),
                "NativeHttpTransportOptions",
                "tcp', 'http', 'https', or 'unix"
            },
            {
                options => NPipe.DockerHandlerFactory.Instance.CreateHandler(options, NullLogger.Instance),
                new Uri("http://localhost:2375"),
                "NPipeTransportOptions",
                "scheme 'npipe'"
            },
            {
                options => Unix.DockerHandlerFactory.Instance.CreateHandler(options, NullLogger.Instance),
                new Uri("http://localhost:2375"),
                "UnixSocketTransportOptions",
                "scheme 'unix'"
            },
            {
                options => Ssh.DockerHandlerFactory.Instance.CreateHandler(options, NullLogger.Instance),
                new Uri("http://localhost:2375"),
                "SshTransportOptions",
                "scheme 'ssh'"
            },
        };

    [Theory]
    [MemberData(nameof(InvalidSchemeCases))]
    public void CreateHandler_ThrowsInvalidOperationException_WhenSchemeDoesNotMatchTransport(
        Func<ResolvedClientOptions, ResolvedTransport> createHandler,
        Uri endpoint,
        string transportOptionsName,
        string expectedSchemesFragment)
    {
        var clientOptions = new ResolvedClientOptions { Endpoint = endpoint };

        var exception = Assert.Throws<InvalidOperationException>(() => createHandler(clientOptions));

        Assert.Contains(transportOptionsName, exception.Message, StringComparison.Ordinal);
        Assert.Contains(expectedSchemesFragment, exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("npipe:////./pipe/docker_engine")]
    [InlineData("npipe:////docker-host/pipe/docker_engine")]
    [InlineData("NPIPE:////./pipe/docker_engine")]
    public void CreateHandler_ReturnsPipeEndpoint_WhenEndpointUsesDockerNamedPipeForm(string endpoint)
    {
        var clientOptions = new ResolvedClientOptions { Endpoint = new Uri(endpoint) };

        var transport = NPipe.DockerHandlerFactory.Instance.CreateHandler(clientOptions, NullLogger.Instance);

        Assert.Equal(new Uri("http://docker_engine"), transport.EffectiveEndpoint);
    }

    [Theory]
    [InlineData("npipe:////pipe/docker_engine")]
    [InlineData("npipe:////a b/pipe/docker_engine")]
    public void CreateHandler_ThrowsInvalidOperationException_WhenDockerNamedPipeFormIsMalformed(string endpoint)
    {
        var clientOptions = new ResolvedClientOptions { Endpoint = new Uri(endpoint) };

        Assert.Throws<InvalidOperationException>(() => NPipe.DockerHandlerFactory.Instance.CreateHandler(clientOptions, NullLogger.Instance));
    }

    [Theory]
    [InlineData("ssh:///var/run/docker.sock")]
    [InlineData("ssh://user:password@docker-host")]
    [InlineData("ssh://docker-host/var/run/docker.sock;reboot")]
    [InlineData("ssh://docker-host/var/run/$(reboot)")]
    public void CreateHandler_ThrowsInvalidOperationException_WhenSshEndpointIsMalformed(string endpoint)
    {
        var clientOptions = new ResolvedClientOptions { Endpoint = new Uri(endpoint) };

        Assert.Throws<InvalidOperationException>(() => Ssh.DockerHandlerFactory.Instance.CreateHandler(clientOptions, NullLogger.Instance));
    }

    [Fact]
    public async Task SendAsync_ThrowsHttpRequestException_WhenSshConnectionFails()
    {
        // Nothing listens on the discard port,
        // so the SSH client exits with an error.
        using var client = new DockerClientBuilder()
            .WithEndpoint(new Uri("ssh://127.0.0.1:9"))
            .Build();

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => client.System.PingAsync(TestContext.Current.CancellationToken));

        var innerException = Assert.IsType<IOException>(exception.InnerException);

        Assert.Contains("127.0.0.1", innerException.Message, StringComparison.Ordinal);
    }
}