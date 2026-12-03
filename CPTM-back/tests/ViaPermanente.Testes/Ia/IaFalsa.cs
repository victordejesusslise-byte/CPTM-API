using ViaPermanente.Dominio.Ia;
using ViaPermanente.Dominio.Ia.Dtos;

namespace ViaPermanente.Testes.Ia;

/// <summary>
/// A IA de mentira dos testes: responde o que o teste mandar, ou lança o erro que ele pedir, sem container nenhum.
/// Guarda os números de pedido que recebeu, na ordem, para conferir "qual é qual" e a ordem da releitura.
/// </summary>
public sealed class IaFalsa : IIaRepository
{
    /// <summary>O /hc da IA dá 200?</summary>
    public bool NoAr { get; set; } = true;
    /// <summary>Se preenchido, cada chamada lança este erro (IA fora do ar, demorou, erro da IA).</summary>
    public IaSemRespostaException? Erro { get; set; }
    /// <summary>A resposta para cada pedido; sem isto, devolve dois dormentes (bom e crítico).</summary>
    public Func<int, RespostaIa>? Responder { get; set; }
    /// <summary>Os pedidos recebidos, na ordem.</summary>
    public List<int> Pedidos { get; } = [];

    public Task<RespostaIa> Analisar(int pedido, byte[] foto, string extensao, CancellationToken ct = default)
    {
        Pedidos.Add(pedido);
        if (Erro is { } erro) throw erro;
        return Task.FromResult(Responder?.Invoke(pedido) ?? DoisDormentes(pedido));
    }

    public Task<bool> EstaNoAr(CancellationToken ct = default) => Task.FromResult(NoAr);

    /// <summary>A resposta padrão: um dormente bom e um crítico com dois motivos de revisar.</summary>
    public static RespostaIa DoisDormentes(int pedido) => new()
    {
        Pedido = pedido, VersaoDetector = "best.pt abc1234567", VersaoQualidade = "03/12/2026 13:32 · a0600234ed",
        FotoLegivel = true, Largura = 640, Altura = 480,
        Dormentes =
        [
            new() { Numero = 1, X1 = 10, Y1 = 20, X2 = 610, Y2 = 90, ConfiancaDeteccao = 0.91, Qualidade = "bom", ConfiancaQualidade = 0.87 },
            new() { Numero = 2, X1 = 0, Y1 = 200, X2 = 600, Y2 = 270, ConfiancaDeteccao = 0.42, Qualidade = "critico", ConfiancaQualidade = 0.55,
                    Cortado = true, Revisar = ["detecção incerta", "qualidade incerta"] }
        ]
    };
}
