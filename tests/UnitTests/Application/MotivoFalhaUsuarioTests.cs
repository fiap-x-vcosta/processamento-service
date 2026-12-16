using System.Net;
using System.Net.Http;
using Application;

namespace UnitTests.Application;

public sealed class MotivoFalhaUsuarioTests
{
    [Fact]
    public void FromException_HttpRequestException_RetornaOriginalIndisponivel()
    {
        var ex = new HttpRequestException(
            "Response status code does not indicate success: 404 (Not Found).",
            null,
            HttpStatusCode.NotFound);

        Assert.Equal(MotivoFalhaUsuario.OriginalIndisponivel, MotivoFalhaUsuario.FromException(ex));
    }

    [Fact]
    public void FromException_HttpRequestExceptionAninhada_RetornaOriginalIndisponivel()
    {
        var ex = new InvalidOperationException(
            "wrapper",
            new HttpRequestException("404", null, HttpStatusCode.NotFound));

        Assert.Equal(MotivoFalhaUsuario.OriginalIndisponivel, MotivoFalhaUsuario.FromException(ex));
    }

    [Theory]
    [InlineData("Falha ao extrair frames com ffmpeg. Conversion failed")]
    [InlineData("ffmpeg entregou o frame 3, esperado 0.")]
    [InlineData("ffmpeg terminou sem extrair todas as amostras previstas.")]
    public void FromException_InvalidOperationDeExtracao_RetornaExtracaoFalhou(string message)
    {
        var ex = new InvalidOperationException(message);

        Assert.Equal(MotivoFalhaUsuario.ExtracaoFalhou, MotivoFalhaUsuario.FromException(ex));
    }

    [Fact]
    public void FromException_MensagemComZip_RetornaZipFalhou()
    {
        var ex = new IOException("Unable to write zip entry");

        Assert.Equal(MotivoFalhaUsuario.ZipFalhou, MotivoFalhaUsuario.FromException(ex));
    }

    [Fact]
    public void FromException_InvalidDataException_RetornaZipFalhou()
    {
        var ex = new InvalidDataException("End of Central Directory record could not be found.");

        Assert.Equal(MotivoFalhaUsuario.ZipFalhou, MotivoFalhaUsuario.FromException(ex));
    }

    [Fact]
    public void FromException_Desconhecida_RetornaGenericoSemPropagarMessage()
    {
        var ex = new Exception("SqlException: connection string leaked");

        var motivo = MotivoFalhaUsuario.FromException(ex);

        Assert.Equal(MotivoFalhaUsuario.Generico, motivo);
        Assert.DoesNotContain("SqlException", motivo, StringComparison.Ordinal);
        Assert.DoesNotContain("connection", motivo, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void FromException_Null_Lanca()
    {
        Assert.Throws<ArgumentNullException>(() => MotivoFalhaUsuario.FromException(null!));
    }
}
