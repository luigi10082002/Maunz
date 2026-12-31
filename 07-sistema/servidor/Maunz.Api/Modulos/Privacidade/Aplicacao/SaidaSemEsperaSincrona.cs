namespace Maunz.Api.Modulos.Privacidade.Aplicacao;

/// <summary>
/// A resposta HTTP só aceita escrita assíncrona, e o ZipArchive ainda fecha cada entrada com escritas síncronas (o fim da
/// compressão e o resumo da entrada). Essas sobras, pequenas, ficam na memória e saem na próxima escrita assíncrona.
/// </summary>
internal sealed class SaidaSemEsperaSincrona(Stream destino) : Stream
{
    private readonly MemoryStream _sobras = new();

    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => true;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override void Write(byte[] buffer, int offset, int count) => _sobras.Write(buffer, offset, count);

    public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken ct = default)
    {
        await DescarregarAsync(ct);
        await destino.WriteAsync(buffer, ct);
    }

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken ct) =>
        WriteAsync(buffer.AsMemory(offset, count), ct).AsTask();

    private async ValueTask DescarregarAsync(CancellationToken ct)
    {
        if (_sobras.Length == 0) return;
        await destino.WriteAsync(_sobras.GetBuffer().AsMemory(0, (int)_sobras.Length), ct);
        _sobras.SetLength(0);
    }

    public override async Task FlushAsync(CancellationToken ct)
    {
        await DescarregarAsync(ct);
        await destino.FlushAsync(ct);
    }

    public override void Flush() { }
    public override async ValueTask DisposeAsync() => await DescarregarAsync(default);
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
}
