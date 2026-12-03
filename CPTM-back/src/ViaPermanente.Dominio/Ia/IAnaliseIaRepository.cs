using ViaPermanente.Dominio.Ia.Dtos;
using ViaPermanente.Dominio.Ia.Models;

namespace ViaPermanente.Dominio.Ia;

/// <summary>ANALISE_IA e ANALISE_IA_DORMENTE no banco.</summary>
public interface IAnaliseIaRepository
{
    /// <summary>A peça existe (→ DORMENTE)?</summary>
    Task<bool> PecaExiste(int idDormente);
    /// <summary>Grava a análise nova e devolve com o id.</summary>
    Task<AnaliseIa> Criar(AnaliseIa analise);
    /// <summary>A análise pelo id; nula se não existe.</summary>
    Task<AnaliseIa?> Buscar(int idAnalise);
    /// <summary>As últimas análises, da mais nova para a mais velha.</summary>
    Task<IReadOnlyList<AnaliseIa>> Ultimas(int quantas);
    /// <summary>Os dormentes achados nas análises dadas.</summary>
    Task<IReadOnlyList<AnaliseIaDormente>> Dormentes(IReadOnlyCollection<int> idsAnalise);
    /// <summary>Os ids em processamento com menos erros da IA que o máximo, da mais antiga para a mais nova.</summary>
    Task<IReadOnlyList<int>> NaFila(int errosMaximos, int quantas);
    /// <summary>Conclui com a resposta e grava os dormentes, só se ainda estiver em processamento; devolve se concluiu.</summary>
    Task<bool> Concluir(int idAnalise, RespostaIa resposta, IReadOnlyList<AnaliseIaDormente> dormentes, DateTime quando, int tempoMs);
    /// <summary>Continua em processamento: mais uma tentativa (e mais um erro da IA, se foi ela), com o motivo.</summary>
    Task Pendurar(int idAnalise, string motivo, bool erroDaIa);
    /// <summary>Zera os erros da IA para a foto voltar à fila automática.</summary>
    Task VoltarParaFila(int idAnalise, string motivo);
}
