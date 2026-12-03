using ViaPermanente.Dominio.Ia.Models;

namespace ViaPermanente.Dominio.Ia.Dtos;

/// <summary>Uma análise da IA como a tela vê: a situação, o motivo e os dormentes achados.</summary>
public class AnaliseIaDto
{
    /// <summary>O id da análise (→ ANALISE_IA).</summary>
    public int Id { get; set; }
    /// <summary>Em processamento ou concluída.</summary>
    public SituacaoAnaliseIa Situacao { get; set; }
    /// <summary>Por que ainda está em processamento; nulo quando concluída.</summary>
    public string? Motivo { get; set; }
    /// <summary>Verdadeiro se está em processamento e o back vai reler sozinho; falso se saiu da fila (use "Ler de novo").</summary>
    public bool NaFila { get; set; }
    /// <summary>Câmera, arquivo ou exemplo.</summary>
    public OrigemAnaliseIa Origem { get; set; }
    /// <summary>A peça escolhida (→ DORMENTE), se houver.</summary>
    public int? IdDormente { get; set; }
    /// <summary>Quantas vezes a foto foi mandada à IA.</summary>
    public int Tentativas { get; set; }
    /// <summary>A foto deu para ler? Nulo até concluir.</summary>
    public bool? FotoLegivel { get; set; }
    /// <summary>A versão do detector que respondeu.</summary>
    public string? VersaoDetector { get; set; }
    /// <summary>A versão do classificador de qualidade que respondeu.</summary>
    public string? VersaoQualidade { get; set; }
    /// <summary>Quando a foto foi mandada.</summary>
    public DateTime DataPedido { get; set; }
    /// <summary>Quando a IA respondeu.</summary>
    public DateTime? DataResposta { get; set; }
    /// <summary>Quanto a IA levou, em milissegundos.</summary>
    public int? TempoMs { get; set; }
    /// <summary>Os dormentes achados, em ordem.</summary>
    public List<AnaliseIaDormenteDto> Dormentes { get; set; } = [];
}

/// <summary>A IA está no ar? Para a etiqueta da tela (no app, o /hc não passa pelo Tailscale; o /api passa).</summary>
public class SaudeIaDto
{
    /// <summary>Verdadeiro se o /hc da IA deu 200.</summary>
    public bool NoAr { get; set; }
}

/// <summary>Um dormente achado na foto, com a caixa e a qualidade sugerida.</summary>
public class AnaliseIaDormenteDto
{
    /// <summary>O dormente ao longo da via, a partir de 1.</summary>
    public int Numero { get; set; }
    /// <summary>Canto esquerdo da caixa, em pixels.</summary>
    public int X { get; set; }
    /// <summary>Topo da caixa, em pixels.</summary>
    public int Y { get; set; }
    /// <summary>Largura da caixa, em pixels.</summary>
    public int Largura { get; set; }
    /// <summary>Altura da caixa, em pixels.</summary>
    public int Altura { get; set; }
    /// <summary>Confiança do detector, de 0 a 1.</summary>
    public decimal ConfiancaDeteccao { get; set; }
    /// <summary>A qualidade sugerida.</summary>
    public QualidadeDormenteIa Qualidade { get; set; }
    /// <summary>Confiança da qualidade, de 0 a 1.</summary>
    public decimal ConfiancaQualidade { get; set; }
    /// <summary>A caixa encosta na borda da foto.</summary>
    public bool Cortado { get; set; }
    /// <summary>Os motivos para um especialista olhar.</summary>
    public List<string> Revisar { get; set; } = [];
}
