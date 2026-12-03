namespace ViaPermanente.Dominio.Ia.Models;

/// <summary>A qualidade que a IA sugere para o dormente. A IA sugere, a pessoa decide.</summary>
public enum QualidadeDormenteIa
{
    /// <summary>bom: dormente em bom estado.</summary>
    Bom,
    /// <summary>razoavel: desgaste, ainda serve.</summary>
    Razoavel,
    /// <summary>ruim: deve ser acompanhado.</summary>
    Ruim,
    /// <summary>critico: a classe de atenção da IA (ela pega pelo menos 90% deles).</summary>
    Critico,
    /// <summary>nao_avaliavel: coberto, tremido ou cortado na borda; vai para revisão.</summary>
    NaoAvaliavel,
    /// <summary>nao_madeira: o detector achou algo que não é dormente de madeira; vai para revisão.</summary>
    NaoMadeira
}
