namespace ViaPermanente.Dominio.Ia.Dtos;

/// <summary>A resposta do container da IA ao POST /analisar (o contrato do Plano da integração da IA).</summary>
public class RespostaIa
{
    /// <summary>O número do pedido que foi mandado (→ ANALISE_IA): tem de voltar igual.</summary>
    public int Pedido { get; set; }
    /// <summary>A versão do detector (best.pt e o começo do sha1 dos pesos).</summary>
    public string? VersaoDetector { get; set; }
    /// <summary>A versão do classificador de qualidade (data do treino e versão das características).</summary>
    public string? VersaoQualidade { get; set; }
    /// <summary>A foto deu para ler?</summary>
    public bool FotoLegivel { get; set; }
    /// <summary>Largura da foto, em pixels; nula se ilegível.</summary>
    public int? Largura { get; set; }
    /// <summary>Altura da foto, em pixels; nula se ilegível.</summary>
    public int? Altura { get; set; }
    /// <summary>Os dormentes achados, em ordem ao longo da via.</summary>
    public List<DormenteIa> Dormentes { get; set; } = [];
}

/// <summary>Um dormente na resposta da IA.</summary>
public class DormenteIa
{
    /// <summary>O dormente ao longo da via, a partir de 1.</summary>
    public int Numero { get; set; }
    /// <summary>Canto esquerdo da caixa, em pixels.</summary>
    public int X1 { get; set; }
    /// <summary>Topo da caixa, em pixels.</summary>
    public int Y1 { get; set; }
    /// <summary>Canto direito da caixa, em pixels.</summary>
    public int X2 { get; set; }
    /// <summary>Base da caixa, em pixels.</summary>
    public int Y2 { get; set; }
    /// <summary>Confiança do detector, de 0 a 1.</summary>
    public double ConfiancaDeteccao { get; set; }
    /// <summary>A classe de qualidade como a IA escreve (bom, razoavel, ruim, critico, nao_avaliavel, nao_madeira).</summary>
    public string Qualidade { get; set; } = "";
    /// <summary>Confiança da qualidade, de 0 a 1.</summary>
    public double ConfiancaQualidade { get; set; }
    /// <summary>A caixa encosta na borda da foto.</summary>
    public bool Cortado { get; set; }
    /// <summary>Os motivos para um especialista olhar.</summary>
    public List<string> Revisar { get; set; } = [];
}
