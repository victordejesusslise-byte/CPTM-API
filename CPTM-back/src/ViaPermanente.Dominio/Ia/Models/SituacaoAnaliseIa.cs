namespace ViaPermanente.Dominio.Ia.Models;

/// <summary>A situação da análise. Não existe "falhou": se a IA cair, a foto fica em processamento e é relida (Victor, 2026-12-03).</summary>
public enum SituacaoAnaliseIa
{
    /// <summary>Esperando a resposta da IA (ou a IA fora do ar, com o motivo).</summary>
    EmProcessamento,
    /// <summary>A IA respondeu e os dormentes estão gravados.</summary>
    Concluida
}
