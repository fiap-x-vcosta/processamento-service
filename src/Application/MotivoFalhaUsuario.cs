using System.Net.Http;

namespace Application;

public static class MotivoFalhaUsuario
{
    public const string OriginalIndisponivel = "Não foi possível obter o arquivo original.";

    public const string ExtracaoFalhou = "Não foi possível extrair os frames do vídeo.";

    public const string ZipFalhou = "Não foi possível gerar o arquivo zip.";

    public const string Generico = "Não foi possível processar o vídeo.";

    public static string FromException(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is HttpRequestException)
            {
                return OriginalIndisponivel;
            }

            if (EhFalhaDeExtracao(current))
            {
                return ExtracaoFalhou;
            }

            if (EhFalhaDeZip(current))
            {
                return ZipFalhou;
            }
        }

        return Generico;
    }

    private static bool EhFalhaDeExtracao(Exception exception)
    {
        if (exception is not InvalidOperationException)
        {
            return false;
        }

        var message = exception.Message;
        return Contains(message, "ffmpeg")
               || Contains(message, "frame")
               || Contains(message, "amostra");
    }

    private static bool EhFalhaDeZip(Exception exception)
    {
        var message = exception.Message;
        return Contains(message, "zip")
               || exception is InvalidDataException;
    }

    private static bool Contains(string message, string token) =>
        message.Contains(token, StringComparison.OrdinalIgnoreCase);
}
