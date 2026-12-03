namespace ViaPermanente.Dominio.Ia.Models;

/// <summary>ANALISE_IA_DORMENTE: uma linha por dormente que a IA achou na foto; só insere.</summary>
public class AnaliseIaDormente
{
    /// <summary>O id da linha.</summary>
    public int IdAnaliseDormente { get; set; }
    /// <summary>A análise da foto (→ ANALISE_IA).</summary>
    public int IdAnalise { get; set; }
    /// <summary>O dormente ao longo da via, a partir de 1 (a mesma contagem do prever.py).</summary>
    public int Numero { get; set; }
    /// <summary>Canto esquerdo da caixa, em pixels da foto.</summary>
    public int CaixaX { get; set; }
    /// <summary>Topo da caixa, em pixels da foto.</summary>
    public int CaixaY { get; set; }
    /// <summary>Largura da caixa, em pixels.</summary>
    public int CaixaLargura { get; set; }
    /// <summary>Altura da caixa, em pixels.</summary>
    public int CaixaAltura { get; set; }
    /// <summary>Confiança do detector, de 0 a 1.</summary>
    public decimal ConfiancaDeteccao { get; set; }
    /// <summary>A qualidade que a IA sugere.</summary>
    public QualidadeDormenteIa Qualidade { get; set; }
    /// <summary>Confiança da qualidade, de 0 a 1.</summary>
    public decimal ConfiancaQualidade { get; set; }
    /// <summary>A caixa encosta na borda da foto: o dormente pode estar cortado.</summary>
    public bool Cortado { get; set; }
    /// <summary>Por que um especialista deve olhar (motivos separados por vírgula); nulo se nenhum.</summary>
    public string? Revisar { get; set; }
}
