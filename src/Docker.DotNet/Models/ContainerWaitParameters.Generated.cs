#nullable enable
namespace Docker.DotNet.Models
{
    public class ContainerWaitParameters // (main.ContainerWaitParameters)
    {
        [QueryStringParameter("condition", false)]
        public string? Condition { get; set; }
    }
}
