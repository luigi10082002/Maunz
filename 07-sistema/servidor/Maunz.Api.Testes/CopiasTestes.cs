using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Images;
using Maunz.Api.Modulos.Arquivos.Entrega;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using NetVips;
using Npgsql;
using static Maunz.Api.Testes.Apoio.CenarioDePedido;

namespace Maunz.Api.Testes;

/// <summary>A imagem de <c>07-sistema/copias</c>, construída uma vez para os testes.</summary>
public sealed class ImagemDeCopias : IAsyncLifetime
{
    public IFutureDockerImage Imagem { get; } = new ImageFromDockerfileBuilder()
        .WithDockerfileDirectory(CommonDirectoryPath.GetSolutionDirectory(), "copias")
        .Build();

    public Task InitializeAsync() => Imagem.CreateAsync();

    public Task DisposeAsync() => Imagem.DisposeAsync().AsTask();
}

/// <summary>Cópia de segurança e restauração (S6 P5: CA118), com os scripts, o PostgreSQL e o MinIO reais.</summary>
[Collection(BancoColecao.Nome)]
public sealed class CopiasTestes(BancoFixture banco, MinioFixture minio, ImagemDeCopias imagem)
    : IAsyncLifetime, IClassFixture<MinioFixture>, IClassFixture<ImagemDeCopias>
{
    // Um par de buckets por teste: o MinIO é o mesmo para a classe inteira.
    private readonly string _bucket = $"maunz-{Guid.NewGuid():N}", _restaurado = $"volta-{Guid.NewGuid():N}";

    private ApiFactory _api = null!;
    private CenarioDePedido _c = null!;
    private IContainer _copias = null!;
    private string _origem = null!;

    public async Task InitializeAsync()
    {
        _origem = await banco.CriarBancoAsync();
        using (var cliente = minio.Cliente()) await cliente.PutBucketAsync(_bucket);
        var s3 = minio.Configuracao(300);
        s3["Armazenamento:Bucket"] = _bucket;
        _api = new ApiFactory(_origem, extra: s3);
        _c = await SemearAsync(_api);
        await _api.NoBancoAsync(async b =>
        {
            var parte = new Parte(Guid.NewGuid(), _c.Modelo, "fundo", "Foto de fundo", PermissaoParte.Livre, false, 2);
            b.AddRange(parte, new AreaPersonalizavel(Guid.NewGuid(), parte.Id, FacePeca.Frente, TipoArea.Imagem, 0m, 0m, 254m, 254m, true, false, 1, null, null, null));
            return await b.SaveChangesAsync();
        });

        var pg = new NpgsqlConnectionStringBuilder(_origem);
        _copias = new ContainerBuilder(imagem.Imagem)
            .WithEnvironment(new Dictionary<string, string>
            {
                ["PGHOST"] = banco.EnderecoInterno,
                ["PGUSER"] = pg.Username!,
                ["PGPASSWORD"] = pg.Password!,
                ["PGDATABASE"] = pg.Database!,
                ["S3_ENDERECO"] = minio.EnderecoInterno,
                ["S3_USUARIO"] = s3["Armazenamento:Usuario"]!,
                ["S3_SENHA"] = s3["Armazenamento:Senha"]!,
                ["S3_BUCKET"] = _bucket,
                ["COPIAS_SENHA"] = "senha-so-dos-testes",
            })
            .WithEntrypoint("sleep")
            .WithCommand("infinity")
            .Build();
        await _copias.StartAsync();
    }

    public async Task DisposeAsync()
    {
        await _copias.DisposeAsync();
        await _api.DisposeAsync();
    }

    private async Task<string> ShellAsync(string comando, bool falha = false)
    {
        var r = await _copias.ExecAsync(["sh", "-c", comando]);
        var saida = r.Stdout + r.Stderr;
        Assert.True(falha == (r.ExitCode != 0), $"{comando}: saiu com {r.ExitCode}\n{saida}");
        return saida;
    }

    /// <summary>Uma foto num pedido entregue há <paramref name="dias"/> dias; devolve a foto.</summary>
    private async Task<Guid> FotoEntregueAsync(int dias)
    {
        var ana = _api.ClienteCom(GeradorDeToken.GerarCliente(Guid.NewGuid(), "Ana", "ana@exemplo.com"));
        using var preta = Image.Black(40, 30, bands: 3);
        var jpeg = new ByteArrayContent(preta.JpegsaveBuffer());
        jpeg.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        var foto = await LerAsync<ArquivoResposta>(await ana.PostAsync("/api/v1/arquivos",
            new MultipartFormDataContent { { jpeg, "arquivo", "f.jpg" } }), HttpStatusCode.Created);
        var pedido = await LerAsync<PedidoResposta>(await ana.PostAsJsonAsync("/api/v1/pedidos",
            new PedidoEntrada(Itens: [new(_c.Modelo, 1, [_c.Azul], new(null, new(Frente: new(foto.Id))))])), HttpStatusCode.Created);
        var em = DateTimeOffset.UtcNow.AddDays(-dias);
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE pedido SET status = 'entregue', entregue_em = {em} WHERE id = {pedido.Id}"));
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE arquivo SET criado_em = {em} WHERE id = {foto.Id}"));
        return foto.Id;
    }

    /// <summary>Um banco vazio e, no mesmo contêiner, as variáveis que apontam a restauração para ele e para outro bucket.</summary>
    private async Task<(string Conexao, string Variaveis)> DestinoVazioAsync()
    {
        var conexao = await banco.CriarBancoVazioAsync();
        return (conexao, $"PGDATABASE={Banco(conexao)} S3_BUCKET={_restaurado}");
    }

    private static string Banco(string conexao) => new NpgsqlConnectionStringBuilder(conexao).Database!;

    private static async Task ExecutarAsync(string conexao, string sql)
    {
        await using var c = new NpgsqlConnection(conexao);
        await c.OpenAsync();
        await using var comando = new NpgsqlCommand(sql, c);
        await comando.ExecuteNonQueryAsync();
    }

    private async Task<SortedDictionary<string, string>> ObjetosAsync(string bucket)
    {
        using var s3 = minio.Cliente();
        var objetos = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var o in (await s3.ListObjectsV2Async(new() { BucketName = bucket })).S3Objects ?? [])
        {
            using var objeto = await s3.GetObjectAsync(bucket, o.Key);
            using var conteudo = new MemoryStream();
            await objeto.ResponseStream.CopyToAsync(conteudo);
            objetos[o.Key] = $"{objeto.Headers.ContentType} {Convert.ToBase64String(conteudo.ToArray())}";
        }
        return objetos;
    }

    private static async Task<List<string>> LinhasAsync(string conexao)
    {
        await using var c = new NpgsqlConnection(conexao);
        await c.OpenAsync();
        var tabelas = new List<string>();
        await using (var comando = new NpgsqlCommand("SELECT tablename FROM pg_tables WHERE schemaname = 'public' ORDER BY 1", c))
        await using (var leitor = await comando.ExecuteReaderAsync())
            while (await leitor.ReadAsync()) tabelas.Add(leitor.GetString(0));
        var linhas = new List<string>();
        foreach (var tabela in tabelas)
        {
            await using var comando = new NpgsqlCommand($"SELECT coalesce(md5(string_agg(t::text, '|' ORDER BY t::text)), '') FROM \"{tabela}\" t", c);
            linhas.Add($"{tabela} {await comando.ExecuteScalarAsync()}");
        }
        return linhas;
    }

    [Fact]
    public async Task backup_restaura_em_banco_vazio()
    {
        await FotoEntregueAsync(1);
        Assert.Contains("nenhuma", await ShellAsync("restaurar.sh ultima", falha: true));
        // O banco do Keycloak, aqui um banco qualquer com uma tabela.
        var (keycloak, keycloakNovo) = (await banco.CriarBancoVazioAsync(), await banco.CriarBancoVazioAsync());
        await ExecutarAsync(keycloak, "CREATE TABLE user_entity(username text); INSERT INTO user_entity VALUES ('ana')");
        await ShellAsync($"KEYCLOAK_BANCO={Banco(keycloak)} copiar.sh");
        // Cifrado: nem o cabeçalho do dump nem o do tar aparecem.
        await ShellAsync("grep -qa -e PGDMP -e ustar /copias/20*/*", falha: true);
        var (conexao, destino) = await DestinoVazioAsync();

        Assert.Contains("KEYCLOAK_BANCO", await ShellAsync($"{destino} restaurar.sh ultima", falha: true));
        destino += $" KEYCLOAK_BANCO={Banco(keycloakNovo)}";
        await ShellAsync($"COPIAS_SENHA=outra-senha-qualquer {destino} restaurar.sh ultima", falha: true);
        await ShellAsync($"{destino} restaurar.sh ultima");
        Assert.Equal(await LinhasAsync(keycloak), await LinhasAsync(keycloakNovo));

        Assert.Equal(await LinhasAsync(_origem), await LinhasAsync(conexao));
        var originais = await ObjetosAsync(_bucket);
        Assert.Equal(2, originais.Count);
        Assert.Equal(originais, await ObjetosAsync(_restaurado));
        // Nada é sobrescrito: a segunda restauração no mesmo lugar é recusada.
        Assert.Contains("não está vazio", await ShellAsync($"{destino} restaurar.sh ultima", falha: true));
    }

    [Fact]
    public async Task copia_com_mais_de_30_dias_removida()
    {
        // O padrão corta aos 29 dias: a rodada é diária, e nenhuma cópia chega aos 30.
        string Nome(int dias) => DateTime.UtcNow.AddDays(-dias).ToString("yyyyMMdd'T'HHmmss'Z'");
        var (velha, recente) = (Nome(30), Nome(28));
        await ShellAsync($"mkdir -p /copias/{velha} /copias/{recente} /copias/{Nome(1)}.parcial");

        await ShellAsync("copiar.sh");

        var restantes = (await ShellAsync("ls /copias")).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.DoesNotContain(velha, restantes);
        Assert.Contains(recente, restantes);
        Assert.DoesNotContain(restantes, n => n.EndsWith(".parcial"));
        Assert.Equal(2, restantes.Count(n => n.StartsWith("20"))); // a recente e a de agora
    }

    [Fact]
    public async Task exclusoes_reaplicadas()
    {
        var foto = await FotoEntregueAsync(91);
        await ShellAsync("copiar.sh");
        var copia = (await ShellAsync("ls -d /copias/20*")).Trim().Split('/')[^1];
        // Depois da cópia, um cliente é anonimizado; a cópia seguinte registra só o id dele.
        var cliente = await _api.NoBancoAsync(b => b.Database.SqlQuery<Guid>($"SELECT id AS \"Value\" FROM cliente").FirstAsync());
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE cliente SET anonimizado_em = now() WHERE id = {cliente}"));
        await ShellAsync("sleep 1; copiar.sh");
        var (conexao, destino) = await DestinoVazioAsync();

        var saida = await ShellAsync($"{destino} restaurar.sh {copia}");
        Assert.Contains(cliente.ToString(), saida);
        Assert.Equal(2, (await ObjetosAsync(_restaurado)).Count); // a cópia traz a foto de volta

        await ApagarFotosVencidasAsync(conexao);

        Assert.Empty(await ObjetosAsync(_restaurado));
        await using var c = new NpgsqlConnection(conexao);
        await c.OpenAsync();
        await using var comando = new NpgsqlCommand($"SELECT excluido_em IS NOT NULL FROM arquivo WHERE id = '{foto}'", c);
        Assert.Equal(true, await comando.ExecuteScalarAsync());
    }

    /// <summary>O comando do roteiro de restauração, em outro processo, como na vida real.</summary>
    private async Task ApagarFotosVencidasAsync(string conexao)
    {
        var inicio = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet", ["Maunz.Api.dll", "apagar-fotos-vencidas"])
        {
            WorkingDirectory = AppContext.BaseDirectory,
            RedirectStandardOutput = true,
        };
        inicio.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        inicio.Environment["ConnectionStrings__Maunz"] = conexao;
        inicio.Environment["Banco__MigrarAoIniciar"] = "false";
        inicio.Environment["Fotos__SimularExclusao"] = "false";
        foreach (var (chave, valor) in minio.Configuracao(300)) inicio.Environment[chave.Replace(":", "__")] = valor;
        inicio.Environment["Armazenamento__Bucket"] = _restaurado;

        using var processo = Process.Start(inicio)!;
        using var prazo = new CancellationTokenSource(TimeSpan.FromMinutes(1));
        var saida = await processo.StandardOutput.ReadToEndAsync(prazo.Token);
        await processo.WaitForExitAsync(prazo.Token);
        Assert.True(processo.ExitCode == 0, saida);
        Assert.Contains("Fotos vencidas: 1.", saida);
    }
}
