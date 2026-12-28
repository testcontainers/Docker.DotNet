namespace Docker.DotNet.Ssh;

/// <summary>
/// Represents transport options for the SSH transport.
/// </summary>
public sealed record SshTransportOptions
{
    /// <summary>
    /// Gets the maximum time to wait for the SSH connection to be established.
    /// </summary>
    public TimeSpan ConnectTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets a callback that configures the created <see cref="ManagedHandler"/> instance.
    /// </summary>
    public Action<ManagedHandler> ConfigureHandler { get; init; } = _ => { };
}