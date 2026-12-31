using Amazon.Runtime;
using Amazon.S3;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace Maunz.Api.Testes.Apoio;

/// <summary>Um MinIO real, com o bucket privado, para os testes dos arquivos.</summary>
public sealed class MinioFixture : IAsyncLifetime
{
    /// <summary>A mesma imagem do docker-compose (o MinIO deixou de publicar no Docker Hub).</summary>
    private const string Imagem = "cgr.dev/chainguard/minio@sha256:c993248207127cc1e7d551822093bfc1c23b11b23fa27dea9b97544de95571b7";
    private const string Usuario = "maunz", Senha = "maunz_teste_123", Bucket = "maunz";

    private readonly IContainer _container = new ContainerBuilder(Imagem)
        .WithEnvironment("MINIO_ROOT_USER", Usuario)
        .WithEnvironment("MINIO_ROOT_PASSWORD", Senha)
        .WithCommand("server", "/data")
        .WithPortBinding(9000, true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(9000).ForPath("/minio/health/ready")))
        .Build();

    public string Endereco => $"http://{_container.Hostname}:{_container.GetMappedPublicPort(9000)}";

    /// <summary>O endereço visto de outro contêiner.</summary>
    public string EnderecoInterno => $"http://{_container.IpAddress}:9000";

    public Dictionary<string, string?> Configuracao(int validadeSegundos) => new()
    {
        ["Armazenamento:Endereco"] = Endereco,
        ["Armazenamento:Bucket"] = Bucket,
        ["Armazenamento:Usuario"] = Usuario,
        ["Armazenamento:Senha"] = Senha,
        ["Armazenamento:ValidadeDoLinkSegundos"] = validadeSegundos.ToString(),
    };

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        using var cliente = Cliente();
        await cliente.PutBucketAsync(Bucket);
    }

    public AmazonS3Client Cliente() => new(new BasicAWSCredentials(Usuario, Senha),
        new AmazonS3Config { ServiceURL = Endereco, AuthenticationRegion = "us-east-1", ForcePathStyle = true });

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}
