namespace ViaPermanente.Dominio.Ia;

/// <summary>
/// A IA não deu uma resposta que sirva. Não é falha da análise: a foto fica em processamento, com o motivo.
/// ErroDaIa diz se foi a própria IA que errou com esta foto (conta para tirar da fila) ou se ela estava fora do ar ou demorou (não conta).
/// </summary>
public class IaSemRespostaException(string motivo, bool erroDaIa) : Exception(motivo)
{
    /// <summary>O motivo que vai para a análise (ex.: IA fora do ar).</summary>
    public string Motivo { get; } = motivo;
    /// <summary>Verdadeiro se a IA respondeu com erro para esta foto; falso se estava fora do ar ou demorou.</summary>
    public bool ErroDaIa { get; } = erroDaIa;
}
