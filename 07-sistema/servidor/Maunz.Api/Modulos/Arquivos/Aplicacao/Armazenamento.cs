using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;

namespace Maunz.Api.Modulos.Arquivos.Aplicacao;

/// <summary>Seção <c>Armazenamento</c>: qualquer serviço compatível com S3, com o bucket privado já criado.</summary>
public sealed class OpcoesArmazenamento
{
    public string Endereco { get; set; } = "";
    public string Bucket { get; set; } = "";
    public string Usuario { get; set; } = "";
    public string Senha { get; set; } = "";
    public string Regiao { get; set; } = "us-east-1";
    public int ValidadeDoLinkSegundos { get; set; } = 300;
}

public sealed record LinkTemporario(string Url, DateTimeOffset ExpiraEm);

/// <summary>Guarda o conteúdo dos arquivos. Nada é público: a leitura é só por link assinado que vence.</summary>
public sealed class Armazenamento(Microsoft.Extensions.Options.IOptions<OpcoesArmazenamento> opcoes) : IDisposable
{
    private readonly OpcoesArmazenamento _o = opcoes.Value;
    private readonly AmazonS3Client _cliente = new(new BasicAWSCredentials(opcoes.Value.Usuario, opcoes.Value.Senha),
        new AmazonS3Config { ServiceURL = opcoes.Value.Endereco, AuthenticationRegion = opcoes.Value.Regiao, ForcePathStyle = true });

    public async Task GuardarAsync(string chave, byte[] conteudo, string mime, CancellationToken ct)
    {
        using var fluxo = new MemoryStream(conteudo);
        await _cliente.PutObjectAsync(new PutObjectRequest { BucketName = _o.Bucket, Key = chave, InputStream = fluxo, ContentType = mime }, ct);
    }

    public async Task<LinkTemporario> LinkAsync(string chave)
    {
        var validade = TimeSpan.FromSeconds(_o.ValidadeDoLinkSegundos);
        var url = await _cliente.GetPreSignedURLAsync(new GetPreSignedUrlRequest
        {
            BucketName = _o.Bucket,
            Key = chave,
            Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow + validade, // o relógio real: é o armazenamento que confere
            Protocol = _o.Endereco.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ? Protocol.HTTP : Protocol.HTTPS,
        });
        return new(url, DateTimeOffset.UtcNow + validade);
    }

    /// <summary>O objeto, com o conteúdo em fluxo (quem chama descarta); nulo se não existe.</summary>
    public async Task<GetObjectResponse?> AbrirAsync(string chave, CancellationToken ct)
    {
        try
        {
            return await _cliente.GetObjectAsync(_o.Bucket, chave, ct);
        }
        catch (AmazonS3Exception erro) when (erro.ErrorCode == "NoSuchKey")
        {
            return null;
        }
    }

    /// <summary>Apagar o que já não existe não é erro: a repetição é segura.</summary>
    public Task ApagarAsync(string chave, CancellationToken ct) => _cliente.DeleteObjectAsync(_o.Bucket, chave, ct);

    public void Dispose() => _cliente.Dispose();
}
