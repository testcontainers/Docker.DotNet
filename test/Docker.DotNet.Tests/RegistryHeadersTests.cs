namespace Docker.DotNet.Tests;

public sealed class RegistryHeadersTests
{
    // Base64url of {"password":"???~~~","serveraddress":"registry"},
    // which contains '/' and '+' in the standard base64 alphabet.
    private const string EncodedAuthConfig = "eyJwYXNzd29yZCI6Ij8_P35-fiIsInNlcnZlcmFkZHJlc3MiOiJyZWdpc3RyeSJ9";

    // Base64url of {"registry":{"password":"???~~~","serveraddress":"registry"}}.
    private const string EncodedAuthConfigs = "eyJyZWdpc3RyeSI6eyJwYXNzd29yZCI6Ij8_P35-fiIsInNlcnZlcmFkZHJlc3MiOiJyZWdpc3RyeSJ9fQ==";

    private static readonly AuthConfig AuthConfig = new AuthConfig { Password = "???~~~", ServerAddress = "registry" };

    public static TheoryData<Func<IDockerClient, Task>> RegistryAuthRequests =>
    [
        new(client => client.Images.CreateImageAsync(new ImagesCreateParameters { RegistryAuth = AuthConfig }, new Progress<JSONMessage>())) { Label = "create image, property" },
        new(client => client.Images.CreateImageAsync(new ImagesCreateParameters { RegistryAuth = new AuthConfig() }, new Progress<JSONMessage>(), null, new Dictionary<string, string> { ["X-Registry-Auth"] = EncodedAuthConfig })) { Label = "create image, header over property" },
        new(client => client.Images.PushImageAsync("x", new ImagePushParameters { RegistryAuth = AuthConfig }, new Progress<JSONMessage>())) { Label = "push image, property" },
        new(client => client.Plugin.InstallPluginAsync(new PluginInstallParameters { RegistryAuth = AuthConfig, Privileges = [] }, new Progress<JSONMessage>())) { Label = "install plugin" },
        new(client => client.Plugin.UpgradePluginAsync("x", new PluginUpgradeParameters { RegistryAuth = AuthConfig, Privileges = [] })) { Label = "upgrade plugin" },
        new(client => client.Swarm.CreateServiceAsync(new ServiceCreateParameters { RegistryAuth = AuthConfig, Service = new ServiceSpec() })) { Label = "create service" },
        new(client => client.Swarm.UpdateServiceAsync("x", new ServiceUpdateParameters { RegistryAuth = AuthConfig, Service = new ServiceSpec() })) { Label = "update service" },
#pragma warning disable CS0618
        new(client => client.Images.CreateImageAsync(new ImagesCreateParameters { RegistryAuth = new AuthConfig() }, AuthConfig, new Progress<JSONMessage>())) { Label = "create image, argument over property" },
        new(client => client.Images.PushImageAsync("x", new ImagePushParameters { RegistryAuth = new AuthConfig() }, AuthConfig, new Progress<JSONMessage>())) { Label = "push image, argument over property" }
#pragma warning restore CS0618
    ];

    public static TheoryData<Func<IDockerClient, Task>> RegistryConfigRequests =>
    [
        new(client => client.Images.BuildImageFromDockerfileAsync(new ImageBuildParameters { AuthConfigs = new Dictionary<string, AuthConfig> { ["registry"] = AuthConfig } }, Stream.Null, null, new Progress<JSONMessage>())) { Label = "build image, property" },
        new(client => client.Images.BuildImageFromDockerfileAsync(new ImageBuildParameters { AuthConfigs = new Dictionary<string, AuthConfig>() }, Stream.Null, new Dictionary<string, string> { ["X-Registry-Config"] = EncodedAuthConfigs }, new Progress<JSONMessage>())) { Label = "build image, header over property" },
#pragma warning disable CS0618
        new(client => client.Images.BuildImageFromDockerfileAsync(new ImageBuildParameters { AuthConfigs = new Dictionary<string, AuthConfig>() }, Stream.Null, [AuthConfig], null, new Progress<JSONMessage>())) { Label = "build image, argument over property" },
        new(client => client.Images.BuildImageFromDockerfileAsync(Stream.Null, new ImageBuildParameters { AuthConfigs = new Dictionary<string, AuthConfig> { ["registry"] = AuthConfig } })) { Label = "build image as stream, property" }
#pragma warning restore CS0618
    ];

    [Theory]
    [MemberData(nameof(RegistryAuthRequests))]
    public async Task Request_SendsRegistryAuthHeader_WhenAuthConfigIsSet(Func<IDockerClient, Task> sendRequest)
    {
        var headers = await SendRequestAsync(sendRequest);
        Assert.Equal(EncodedAuthConfig, Assert.Single(headers.GetValues("X-Registry-Auth")));
    }

    [Theory]
    [MemberData(nameof(RegistryConfigRequests))]
    public async Task Request_SendsRegistryConfigHeader_WhenAuthConfigsAreSet(Func<IDockerClient, Task> sendRequest)
    {
        var headers = await SendRequestAsync(sendRequest);
        Assert.Equal(EncodedAuthConfigs, Assert.Single(headers.GetValues("X-Registry-Config")));
    }

    [Fact]
    public async Task PushImageAsync_SendsEmptyRegistryAuthHeader_WhenAuthConfigIsNull()
    {
        var headers = await SendRequestAsync(client => client.Images.PushImageAsync("x", new ImagePushParameters(), new Progress<JSONMessage>()));

        // Older daemons reject the push if the header is missing.
        Assert.Equal("e30=", Assert.Single(headers.GetValues("X-Registry-Auth")));
    }

    [Fact]
    public async Task BuildImageFromDockerfileAsync_DoesNotSendRegistryConfigHeader_WhenAuthConfigsAreNull()
    {
#pragma warning disable CS0618
        var headers = await SendRequestAsync(client => client.Images.BuildImageFromDockerfileAsync(Stream.Null, new ImageBuildParameters()));
#pragma warning restore CS0618

        // An empty header does not replace a default header of the client.
        Assert.False(headers.Contains("X-Registry-Config"));
    }

    [Fact]
    public async Task UpdateServiceAsync_DoesNotSendRegistryAuthHeader_WhenAuthConfigIsNull()
    {
        var headers = await SendRequestAsync(client => client.Swarm.UpdateServiceAsync("x", new ServiceUpdateParameters { Service = new ServiceSpec() }));

        // The daemon replaces the credentials of the service if the header is set.
        Assert.False(headers.Contains("X-Registry-Auth"));
    }

    private static async Task<HttpRequestHeaders> SendRequestAsync(Func<IDockerClient, Task> sendRequest)
    {
        using var daemon = new FakeDaemon();

        using var client = new DockerClientBuilder()
            .WithEndpoint(new Uri("http://localhost"))
            .WithAuthProvider(daemon)
            .Build();

        await sendRequest(client)
            .ConfigureAwait(false);

        return daemon.RequestHeaders;
    }

    // Replaces the transport and records the headers of the request.
    private sealed class FakeDaemon : HttpMessageHandler, IAuthProvider
    {
        public HttpRequestHeaders RequestHeaders { get; private set; } = null!;

        public bool TlsEnabled => false;

        public HttpMessageHandler ConfigureHandler(HttpMessageHandler handler) => this;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestHeaders = request.Headers;
            return Task.FromResult(new HttpResponseMessage { Content = new StringContent("{}") });
        }
    }
}