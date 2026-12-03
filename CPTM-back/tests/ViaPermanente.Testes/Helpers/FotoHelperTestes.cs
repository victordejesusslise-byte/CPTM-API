using ViaPermanente.Dominio.Helpers;

namespace ViaPermanente.Testes.Helpers;

/// <summary>
/// A foto inteira ou cortada (2026-12-03): o celular mandou fotos deitadas (1600×900) sem o final do arquivo, e a IA respondia
/// "não conseguiu ler". O helper confere o formato pelo conteúdo: JPEG precisa chegar ao marcador de fim; PNG, ao bloco IEND.
/// </summary>
public class FotoHelperTestes
{
    /// <summary>JPEG mínimo: começo (FFD8), dados comprimidos (FFDA) e fim (FFD9).</summary>
    public static byte[] JpegMinimo(bool comFim = true)
    {
        byte[] corpo = [0xFF, 0xD8, 0xFF, 0xDA, 0x00, 0x02, 0x12, 0x34];
        return comFim ? [.. corpo, 0xFF, 0xD9] : corpo;
    }

    [Fact]
    public void Jpeg_com_marcador_de_fim_esta_completo() => Assert.True(FotoHelper.Completa(JpegMinimo()));

    [Fact]
    public void Jpeg_sem_marcador_de_fim_esta_cortado() => Assert.False(FotoHelper.Completa(JpegMinimo(comFim: false)));

    [Fact]
    public void Jpeg_com_byte_ff_nos_dados_nao_confunde_com_o_fim()
    {
        // FF00 nos dados é o FF "escapado"; FFD0 a FFD7 são marcadores de reinício: nenhum dos dois é o fim.
        byte[] cortado = [0xFF, 0xD8, 0xFF, 0xDA, 0x00, 0x02, 0x11, 0xFF, 0x00, 0x22, 0xFF, 0xD3, 0x33];
        Assert.False(FotoHelper.Completa(cortado));
        Assert.True(FotoHelper.Completa([.. cortado, 0xFF, 0xD9]));
    }

    [Fact]
    public void Miniatura_do_exif_com_o_proprio_fim_nao_engana()
    {
        // O APP1 (Exif) leva uma miniatura que também termina em FFD9; a foto principal cortada depois dela continua cortada.
        byte[] exif = [0xFF, 0xD8, 0xFF, 0xE1, 0x00, 0x0C, 0x45, 0x78, 0x69, 0x66, 0x00, 0x00, 0xFF, 0xD8, 0xFF, 0xD9];
        byte[] dados = [0xFF, 0xDA, 0x00, 0x02, 0x12, 0x34];
        Assert.False(FotoHelper.Completa([.. exif, .. dados]));
        Assert.True(FotoHelper.Completa([.. exif, .. dados, 0xFF, 0xD9]));
    }

    [Fact]
    public void Jpeg_com_lixo_depois_do_fim_continua_completo()
        => Assert.True(FotoHelper.Completa([.. JpegMinimo(), 0x00, 0x00, 0x00]));

    [Fact]
    public void Foto_de_exemplo_inteira_esta_completa_e_pela_metade_esta_cortada()
    {
        var foto = File.ReadAllBytes(Path.Combine(PastaDosExemplos(), "exemplo-1.jpg"));
        Assert.True(FotoHelper.Completa(foto));
        Assert.False(FotoHelper.Completa(foto[..(foto.Length / 2)]));
        Assert.False(FotoHelper.Completa(foto[..^1]));
    }

    [Fact]
    public void Png_ate_o_iend_esta_completo_e_sem_ele_esta_cortado()
    {
        byte[] assinatura = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        // Cada bloco: tamanho (4 bytes), tipo (4), dados (aqui 1 byte) e CRC (4).
        byte[] ihdr = [0, 0, 0, 1, (byte)'I', (byte)'H', (byte)'D', (byte)'R', 0xAA, 0, 0, 0, 0];
        byte[] iend = [0, 0, 0, 0, (byte)'I', (byte)'E', (byte)'N', (byte)'D', 0xAE, 0x42, 0x60, 0x82];
        Assert.True(FotoHelper.Completa([.. assinatura, .. ihdr, .. iend]));
        Assert.False(FotoHelper.Completa([.. assinatura, .. ihdr]));
        Assert.False(FotoHelper.Completa([.. assinatura, .. ihdr, .. iend[..8]]));
    }

    [Theory]
    [InlineData(new byte[] { })]
    [InlineData(new byte[] { 1, 2, 3 })]
    [InlineData(new byte[] { 0xFF, 0xD8 })]
    public void O_que_nao_e_foto_ou_e_curto_demais_nao_vale(byte[] conteudo) => Assert.False(FotoHelper.Completa(conteudo));

    /// <summary>A pasta ia-exemplos, subindo a partir da pasta dos testes (no PC, CPTM-back; no Docker, /src).</summary>
    private static string PastaDosExemplos()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "ia-exemplos"))) return Path.Combine(d.FullName, "ia-exemplos");
        throw new DirectoryNotFoundException("ia-exemplos");
    }
}
