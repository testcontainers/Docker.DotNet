#nullable enable
namespace Docker.DotNet.Models
{
    public class PluginInstallParameters // (main.PluginInstallParameters)
    {
        [QueryStringParameter("remote", true)]
        public string Remote { get; set; } = string.Empty;

        [QueryStringParameter("name", false)]
        public string? Name { get; set; }

        [JsonIgnore]
        public AuthConfig? RegistryAuth { get; set; }

        [JsonPropertyName("Privileges")]
        public IList<PluginPrivilege>? Privileges { get; set; }
    }
}
