using ViaPermanente.Dominio.Ia.Dtos;

namespace ViaPermanente.Dominio.Ia;

/// <summary>A conversa com o container da IA (Python), fora do back. A IA não toca no banco: recebe a foto e devolve o resultado.</summary>
public interface IIaRepository
{
    /// <summary>Manda a foto com o número do pedido e devolve a resposta; lança IaSemRespostaException se a IA não responder direito.</summary>
    Task<RespostaIa> Analisar(int pedido, byte[] foto, string extensao, CancellationToken ct = default);
    /// <summary>O /hc da IA deu 200?</summary>
    Task<bool> EstaNoAr(CancellationToken ct = default);
}
