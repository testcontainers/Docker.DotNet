namespace Docker.DotNet.Tests.StrictJson;

public sealed class JsonSerializerTests
{
    [Fact]
    public void Deserialize_ShouldRespectNullableAnnotations()
    {
        // Given
        var json = Encoding.UTF8.GetBytes("""{"Name":null}""");

        // When
        var exception = Record.Exception(() => JsonSerializer.Instance.Deserialize<VolumeResponse>(json));

        // Then
        Assert.IsType<JsonException>(exception);
    }

    [Fact]
    public void Deserialize_ShouldRespectRequiredConstructorParameters()
    {
        // Given
        var json = Encoding.UTF8.GetBytes("{}");

        // When
        var exception = Record.Exception(() => JsonSerializer.Instance.Deserialize<DockerConfig.DockerContextMeta>(json));

        // Then
        Assert.IsType<JsonException>(exception);
    }
}
