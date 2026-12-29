namespace Docker.DotNet.Tests;

[Collection(nameof(TestCollection))]
public class ISwarmOperationsTests
{
    private const string NoSwarmOnPodman = "Podman does not support Swarm.";

    private readonly TestFixture _testFixture;
    private readonly ITestOutputHelper _testOutputHelper;

    public ISwarmOperationsTests(TestFixture testFixture, ITestOutputHelper testOutputHelper)
    {
        _testFixture = testFixture;
        _testOutputHelper = testOutputHelper;
    }

    [Fact]
    public async Task GetFilteredServicesByName_Succeeds()
    {
        Assert.SkipWhen(_testFixture.IsPodman, NoSwarmOnPodman);

        var serviceName = $"service1-{Guid.NewGuid().ToString().Substring(1, 10)}";

        var firstServiceId = (await _testFixture.DockerClient.Swarm.CreateServiceAsync(
            new ServiceCreateParameters
            {
                Service = new ServiceSpec
                {
                    Name = serviceName,
                    TaskTemplate = new TaskSpec { ContainerSpec = new ContainerSpec { Image = _testFixture.Image.ID } }
                }
            },
            TestContext.Current.CancellationToken)).ID;

        var secondServiceId = (await _testFixture.DockerClient.Swarm.CreateServiceAsync(
            new ServiceCreateParameters
            {
                Service = new ServiceSpec
                {
                    Name = $"service2-{Guid.NewGuid().ToString().Substring(1, 10)}",
                    TaskTemplate = new TaskSpec { ContainerSpec = new ContainerSpec { Image = _testFixture.Image.ID } }
                }
            },
            TestContext.Current.CancellationToken)).ID;

        var thirdServiceId = (await _testFixture.DockerClient.Swarm.CreateServiceAsync(
            new ServiceCreateParameters
            {
                Service = new ServiceSpec
                {
                    Name = $"service3-{Guid.NewGuid().ToString().Substring(1, 10)}",
                    TaskTemplate = new TaskSpec { ContainerSpec = new ContainerSpec { Image = _testFixture.Image.ID } }
                }
            },
            TestContext.Current.CancellationToken)).ID;

        var services = await _testFixture.DockerClient.Swarm.ListServicesAsync(
            new ServiceListParameters
            {
                Filters = new Dictionary<string, IDictionary<string, bool>>
                {
                    ["name"] = new Dictionary<string, bool>
                    {
                        [serviceName] = true
                    }
                }
            },
            CancellationToken.None);

        Assert.Single(services);

        await _testFixture.DockerClient.Swarm.RemoveServiceAsync(firstServiceId, TestContext.Current.CancellationToken);
        await _testFixture.DockerClient.Swarm.RemoveServiceAsync(secondServiceId, TestContext.Current.CancellationToken);
        await _testFixture.DockerClient.Swarm.RemoveServiceAsync(thirdServiceId, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task GetFilteredServicesById_Succeeds()
    {
        Assert.SkipWhen(_testFixture.IsPodman, NoSwarmOnPodman);

        var firstServiceId = (await _testFixture.DockerClient.Swarm.CreateServiceAsync(
            new ServiceCreateParameters
            {
                Service = new ServiceSpec
                {
                    Name = $"service1-{Guid.NewGuid().ToString().Substring(1, 10)}",
                    TaskTemplate = new TaskSpec { ContainerSpec = new ContainerSpec { Image = _testFixture.Image.ID } }
                }
            },
            TestContext.Current.CancellationToken)).ID;

        var secondServiceId = (await _testFixture.DockerClient.Swarm.CreateServiceAsync(
            new ServiceCreateParameters
            {
                Service = new ServiceSpec
                {
                    Name = $"service2-{Guid.NewGuid().ToString().Substring(1, 10)}",
                    TaskTemplate = new TaskSpec { ContainerSpec = new ContainerSpec { Image = _testFixture.Image.ID } }
                }
            },
            TestContext.Current.CancellationToken)).ID;

        var thirdServiceId = (await _testFixture.DockerClient.Swarm.CreateServiceAsync(
            new ServiceCreateParameters
            {
                Service = new ServiceSpec
                {
                    Name = $"service3-{Guid.NewGuid().ToString().Substring(1, 10)}",
                    TaskTemplate = new TaskSpec { ContainerSpec = new ContainerSpec { Image = _testFixture.Image.ID } }
                }
            },
            TestContext.Current.CancellationToken)).ID;

        var services = await _testFixture.DockerClient.Swarm.ListServicesAsync(
            new ServiceListParameters
            {
                Filters = new Dictionary<string, IDictionary<string, bool>>
                {
                    ["id"] = new Dictionary<string, bool>
                    {
                        [firstServiceId] = true
                    }
                }
            },
            CancellationToken.None);

        Assert.Single(services);

        await _testFixture.DockerClient.Swarm.RemoveServiceAsync(firstServiceId, TestContext.Current.CancellationToken);
        await _testFixture.DockerClient.Swarm.RemoveServiceAsync(secondServiceId, TestContext.Current.CancellationToken);
        await _testFixture.DockerClient.Swarm.RemoveServiceAsync(thirdServiceId, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task GetServices_Succeeds()
    {
        Assert.SkipWhen(_testFixture.IsPodman, NoSwarmOnPodman);

        var initialServiceCount = (await _testFixture.DockerClient.Swarm.ListServicesAsync(cancellationToken: CancellationToken.None)).Count();

        var firstServiceId = (await _testFixture.DockerClient.Swarm.CreateServiceAsync(
            new ServiceCreateParameters
            {
                Service = new ServiceSpec
                {
                    Name = $"service1-{Guid.NewGuid().ToString().Substring(1, 10)}",
                    TaskTemplate = new TaskSpec { ContainerSpec = new ContainerSpec { Image = _testFixture.Image.ID } }
                }
            },
            TestContext.Current.CancellationToken)).ID;

        var secondServiceId = (await _testFixture.DockerClient.Swarm.CreateServiceAsync(
            new ServiceCreateParameters
            {
                Service = new ServiceSpec
                {
                    Name = $"service2-{Guid.NewGuid().ToString().Substring(1, 10)}",
                    TaskTemplate = new TaskSpec { ContainerSpec = new ContainerSpec { Image = _testFixture.Image.ID } }
                }
            },
            TestContext.Current.CancellationToken)).ID;

        var thirdServiceId = (await _testFixture.DockerClient.Swarm.CreateServiceAsync(
            new ServiceCreateParameters
            {
                Service = new ServiceSpec
                {
                    Name = $"service3-{Guid.NewGuid().ToString().Substring(1, 10)}",
                    TaskTemplate = new TaskSpec { ContainerSpec = new ContainerSpec { Image = _testFixture.Image.ID } }
                }
            },
            TestContext.Current.CancellationToken)).ID;

        var services = await _testFixture.DockerClient.Swarm.ListServicesAsync(cancellationToken: CancellationToken.None);

        Assert.True(services.Count() > initialServiceCount);

        await _testFixture.DockerClient.Swarm.RemoveServiceAsync(firstServiceId, TestContext.Current.CancellationToken);
        await _testFixture.DockerClient.Swarm.RemoveServiceAsync(secondServiceId, TestContext.Current.CancellationToken);
        await _testFixture.DockerClient.Swarm.RemoveServiceAsync(thirdServiceId, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task GetServiceLogs_Succeeds()
    {
        Assert.SkipWhen(_testFixture.IsPodman, NoSwarmOnPodman);

        var cts = new CancellationTokenSource();
        var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(_testFixture.Cts.Token, cts.Token);

        var serviceName = $"service-withLogs-{Guid.NewGuid().ToString().Substring(1, 10)}";
        var serviceId = (await _testFixture.DockerClient.Swarm.CreateServiceAsync(
            new ServiceCreateParameters
            {
                Service = new ServiceSpec
                {
                    Name = serviceName,
                    TaskTemplate = new TaskSpec { ContainerSpec = new ContainerSpec { Image = _testFixture.Image.ID, Command = CommonCommands.EchoToStdoutAndStderr } }
                }
            },
            TestContext.Current.CancellationToken)).ID;

        using var stream = await _testFixture.DockerClient.Swarm.GetServiceLogsAsync(
            serviceName,
            false,
            new ServiceLogsParameters
            {
                Follow = true,
                ShowStdout = true,
                ShowStderr = true
            },
            TestContext.Current.CancellationToken);

        var maxRetries = 3;
        var currentRetry = 0;
        var delayBetweenRetries = TimeSpan.FromSeconds(5);
        List<string> logLines = null;

        while (currentRetry < maxRetries && !linkedCts.IsCancellationRequested)
        {
            logLines = new List<string>();
            var delay = TimeSpan.FromSeconds(10);
            cts.CancelAfter(delay);

            var cancelRequested = false; // Add a flag to indicate cancellation

            while (!linkedCts.IsCancellationRequested && !cancelRequested)
            {
                var line = new List<byte>();
                var buffer = new byte[4096];

                try
                {
                    while (true)
                    {
                        var res = await stream.ReadOutputAsync(buffer, 0, buffer.Length, linkedCts.Token);

                        if (res.Count == 0)
                        {
                            continue;
                        }

                        var newlineIndex = Array.IndexOf(buffer, (byte)'\n', 0, res.Count);

                        if (newlineIndex != -1)
                        {
                            line.AddRange(buffer.Take(newlineIndex));
                            break;
                        }
                        else
                        {
                            line.AddRange(buffer.Take(res.Count));
                        }
                    }

                    logLines.Add(Encoding.UTF8.GetString(line.ToArray()));
                }
                catch (OperationCanceledException)
                {
                    cancelRequested = true; // Set the flag when cancellation is requested

                    // Reset the CancellationTokenSource for the next attempt
                    cts = new CancellationTokenSource();
                    linkedCts = CancellationTokenSource.CreateLinkedTokenSource(_testFixture.Cts.Token, cts.Token);
                    cts.CancelAfter(delay);
                }
            }

            if (logLines.Any())
            {
                break;
            }
            else
            {
                currentRetry++;
                if (currentRetry < maxRetries)
                {
                    await Task.Delay(delayBetweenRetries, TestContext.Current.CancellationToken);
                }
            }
        }

        Assert.NotNull(logLines);
        Assert.NotEmpty(logLines);

        await _testFixture.DockerClient.Swarm.RemoveServiceAsync(serviceId, TestContext.Current.CancellationToken);
    }
}