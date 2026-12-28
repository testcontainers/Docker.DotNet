namespace Docker.DotNet;

internal static class RegistryUtil
{
    private const string RegistryAuthHeaderKey = "X-Registry-Auth";

    private const string RegistryConfigHeaderKey = "X-Registry-Config";

    internal static Dictionary<string, string> RegistryAuthHeaders(AuthConfig? authConfig)
    {
        if (authConfig == null)
        {
            return new Dictionary<string, string>();
        }

        return new Dictionary<string, string>
        {
            {
                RegistryAuthHeaderKey,
                SerializeToBase64Url(authConfig)
            }
        };
    }

    internal static Dictionary<string, string> RegistryConfigHeaders(IEnumerable<AuthConfig>? authConfigs, IDictionary<string, AuthConfig>? defaultAuthConfigs)
    {
        var registryAuthConfigurations = authConfigs == null && defaultAuthConfigs != null
            ? new Dictionary<string, AuthConfig>(defaultAuthConfigs)
            : new Dictionary<string, AuthConfig>();

        foreach (var registryAuthConfiguration in authConfigs ?? Array.Empty<AuthConfig>())
        {
            var registryAddress = registryAuthConfiguration.ServerAddress;

            if (registryAddress is not null && registryAddress.Length > 0)
            {
                registryAuthConfigurations[registryAddress] = registryAuthConfiguration;
            }
        }

        return new Dictionary<string, string>
        {
            {
                RegistryConfigHeaderKey,
                SerializeToBase64Url(registryAuthConfigurations)
            }
        };
    }

    private static string SerializeToBase64Url<T>(T value)
    {
        // Docker expects the URL-safe base64 alphabet (RFC 4648, Section 5).
        // Padding (=) needs to be kept.
        return Convert.ToBase64String(DockerClient.JsonSerializer.SerializeToUtf8Bytes(value)).Replace("/", "_").Replace("+", "-");
    }
}