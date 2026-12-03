namespace ViaPermanente.Dominio.Helpers;

/// <summary>
/// Confere se a foto chegou inteira, sem decodificar a imagem: JPEG precisa chegar ao marcador de fim (FFD9); PNG, ao bloco IEND.
/// O formato vem do conteúdo, não do nome. Motivo (2026-12-03): fotos deitadas chegaram do celular sem o final do arquivo, e a IA
/// respondia "não conseguiu ler"; assim o erro aparece na hora, dizendo que a foto veio cortada.
/// </summary>
public static class FotoHelper
{
    private static readonly byte[] AssinaturaPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Verdadeiro se é um JPEG ou PNG que vai até o fim; falso se está cortado ou se não é nenhum dos dois.</summary>
    public static bool Completa(byte[] foto)
    {
        if (foto.Length >= 2 && foto[0] == 0xFF && foto[1] == 0xD8) return JpegCompleto(foto);
        if (foto.Length >= AssinaturaPng.Length && foto.AsSpan(0, AssinaturaPng.Length).SequenceEqual(AssinaturaPng)) return PngCompleto(foto);
        return false;
    }

    /// <summary>
    /// Anda pelos blocos do JPEG (cada um traz o próprio tamanho, então a miniatura do Exif não confunde) e, nos dados comprimidos,
    /// procura o próximo marcador de verdade. Chegou ao FFD9: inteiro. Acabou o arquivo antes: cortado.
    /// </summary>
    private static bool JpegCompleto(byte[] b)
    {
        var i = 2;
        while (i + 1 < b.Length)
        {
            if (b[i] != 0xFF) return false;                       // fora do formato
            var marcador = b[i + 1];
            if (marcador == 0xFF) { i++; continue; }              // byte de enchimento
            if (marcador == 0xD9) return true;                    // fim da imagem
            // Marcadores sem tamanho: começo, 0x01 e os de reinício (D0 a D7).
            if (marcador == 0xD8 || marcador == 0x01 || (marcador >= 0xD0 && marcador <= 0xD7)) { i += 2; continue; }
            if (i + 3 >= b.Length) return false;
            var tamanho = (b[i + 2] << 8) | b[i + 3];
            if (tamanho < 2) return false;
            i += 2 + tamanho;                                     // pula o bloco inteiro
            if (marcador != 0xDA) continue;                       // só o bloco SOS é seguido de dados comprimidos
            // Dados comprimidos: FF00 é um FF "escapado" e FFD0 a FFD7 são reinícios; qualquer outro marcador encerra os dados.
            while (i + 1 < b.Length && !(b[i] == 0xFF && b[i + 1] != 0x00 && b[i + 1] != 0xFF && !(b[i + 1] >= 0xD0 && b[i + 1] <= 0xD7)))
                i++;
        }
        return false;
    }

    /// <summary>Anda pelos blocos do PNG (tamanho, tipo, dados e CRC) até o IEND; um bloco que passa do fim do arquivo é corte.</summary>
    private static bool PngCompleto(byte[] b)
    {
        long i = AssinaturaPng.Length;
        while (i + 12 <= b.Length)
        {
            long tamanho = ((long)b[i] << 24) | ((long)b[i + 1] << 16) | ((long)b[i + 2] << 8) | b[i + 3];
            var fim = i + 12 + tamanho;                           // tamanho + tipo + dados + CRC
            if (fim > b.Length) return false;
            if (b[i + 4] == 'I' && b[i + 5] == 'E' && b[i + 6] == 'N' && b[i + 7] == 'D') return true;
            i = fim;
        }
        return false;
    }
}
