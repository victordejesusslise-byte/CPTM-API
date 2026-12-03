namespace ViaPermanente.Dominio.Ia.Models;

/// <summary>
/// ANALISE_IA: uma linha por foto mandada à IA dos dormentes. O id é o "número do pedido" que vai e volta da IA.
/// Só muda enquanto está em processamento (motivo, tentativas) e uma vez ao concluir; depois de concluída, nada muda.
/// </summary>
public class AnaliseIa
{
    /// <summary>O id da análise: o número do pedido que vai para a IA e volta na resposta.</summary>
    public int IdAnalise { get; set; }
    /// <summary>Quem mandou a foto (→ USUARIO).</summary>
    public int IdUsuario { get; set; }
    /// <summary>A peça escolhida na tela, opcional (→ DORMENTE): "qual é qual".</summary>
    public int? IdDormente { get; set; }
    /// <summary>A foto, na pasta de fotos; o banco guarda só o caminho.</summary>
    public string FotoArquivo { get; set; } = "";
    /// <summary>De onde veio a foto: câmera, arquivo ou foto de exemplo.</summary>
    public OrigemAnaliseIa Origem { get; set; }
    /// <summary>Em processamento ou concluída (não existe "falhou": decisão do Victor, 2026-12-03).</summary>
    public SituacaoAnaliseIa Situacao { get; set; }
    /// <summary>Por que ainda está em processamento (ex.: IA fora do ar); nulo quando concluída.</summary>
    public string? Motivo { get; set; }
    /// <summary>Quantas vezes a foto foi mandada à IA.</summary>
    public int Tentativas { get; set; }
    /// <summary>Quantas vezes a própria IA devolveu erro para esta foto; no limite, ela sai da fila automática.</summary>
    public int ErrosIa { get; set; }
    /// <summary>Resposta da IA: a foto deu para ler? Nulo até concluir.</summary>
    public bool? FotoLegivel { get; set; }
    /// <summary>A versão do detector que respondeu (o acerto é medido por versão).</summary>
    public string? VersaoDetector { get; set; }
    /// <summary>A versão do classificador de qualidade que respondeu.</summary>
    public string? VersaoQualidade { get; set; }
    /// <summary>Quando a foto foi mandada.</summary>
    public DateTime DataPedido { get; set; }
    /// <summary>Quando a IA respondeu; nulo até concluir.</summary>
    public DateTime? DataResposta { get; set; }
    /// <summary>Quanto a IA levou, em milissegundos, na tentativa que deu certo.</summary>
    public int? TempoMs { get; set; }
}
