using Microsoft.EntityFrameworkCore;
using ViaPermanente.Dominio.Ia;
using ViaPermanente.Dominio.Ia.Dtos;
using ViaPermanente.Dominio.Ia.Models;
using ViaPermanente.Dominio.Pecas.Models;

namespace ViaPermanente.Dados.Ia;

/// <summary>
/// ANALISE_IA e ANALISE_IA_DORMENTE no SQL Server. A análise só muda enquanto está em processamento:
/// todas as mudanças conferem a situação no próprio UPDATE, então o job e o "Ler de novo" nunca concluem duas vezes.
/// </summary>
public class AnaliseIaRepository(ViaPermanenteContext db) : IAnaliseIaRepository
{
    public Task<bool> PecaExiste(int idDormente) => db.Set<Dormente>().AnyAsync(d => d.IdDormente == idDormente);

    public async Task<AnaliseIa> Criar(AnaliseIa analise)
    {
        db.Add(analise);
        await db.SaveChangesAsync();
        return analise;
    }

    public Task<AnaliseIa?> Buscar(int idAnalise)
        => db.Set<AnaliseIa>().AsNoTracking().FirstOrDefaultAsync(a => a.IdAnalise == idAnalise);

    public async Task<IReadOnlyList<AnaliseIa>> Ultimas(int quantas)
        => await db.Set<AnaliseIa>().AsNoTracking().OrderByDescending(a => a.IdAnalise).Take(quantas).ToListAsync();

    public async Task<IReadOnlyList<AnaliseIaDormente>> Dormentes(IReadOnlyCollection<int> idsAnalise)
        => await db.Set<AnaliseIaDormente>().AsNoTracking().Where(d => idsAnalise.Contains(d.IdAnalise)).ToListAsync();

    // A fila da releitura: em processamento e com menos erros da IA que o limite, da mais antiga para a mais nova.
    public async Task<IReadOnlyList<int>> NaFila(int errosMaximos, int quantas)
        => await db.Set<AnaliseIa>().AsNoTracking()
            .Where(a => a.Situacao == SituacaoAnaliseIa.EmProcessamento && a.ErrosIa < errosMaximos)
            .OrderBy(a => a.DataPedido).ThenBy(a => a.IdAnalise).Select(a => a.IdAnalise).Take(quantas).ToListAsync();

    public async Task<bool> Concluir(int idAnalise, RespostaIa resposta, IReadOnlyList<AnaliseIaDormente> dormentes, DateTime quando, int tempoMs)
    {
        // Numa transação: só conclui se ainda está em processamento (o UPDATE confere), e só então grava os dormentes.
        await using var transacao = await db.Database.BeginTransactionAsync();
        var mudou = await db.Set<AnaliseIa>()
            .Where(a => a.IdAnalise == idAnalise && a.Situacao == SituacaoAnaliseIa.EmProcessamento)
            .ExecuteUpdateAsync(s => s
                .SetProperty(a => a.Situacao, SituacaoAnaliseIa.Concluida)
                .SetProperty(a => a.Motivo, (string?)null)
                .SetProperty(a => a.Tentativas, a => a.Tentativas + 1)
                .SetProperty(a => a.FotoLegivel, resposta.FotoLegivel)
                .SetProperty(a => a.VersaoDetector, resposta.VersaoDetector)
                .SetProperty(a => a.VersaoQualidade, resposta.VersaoQualidade)
                .SetProperty(a => a.DataResposta, quando)
                .SetProperty(a => a.TempoMs, tempoMs));
        if (mudou == 0)
            return false;
        db.AddRange(dormentes);
        await db.SaveChangesAsync();
        await transacao.CommitAsync();
        return true;
    }

    // Mais uma tentativa, com o motivo; o erro da própria IA conta para tirar a foto da fila.
    public Task Pendurar(int idAnalise, string motivo, bool erroDaIa)
        => db.Set<AnaliseIa>()
            .Where(a => a.IdAnalise == idAnalise && a.Situacao == SituacaoAnaliseIa.EmProcessamento)
            .ExecuteUpdateAsync(s => s
                .SetProperty(a => a.Motivo, motivo)
                .SetProperty(a => a.Tentativas, a => a.Tentativas + 1)
                .SetProperty(a => a.ErrosIa, a => a.ErrosIa + (erroDaIa ? 1 : 0)));

    // "Ler de novo": zera os erros da IA, e a foto volta para a fila automática.
    public Task VoltarParaFila(int idAnalise, string motivo)
        => db.Set<AnaliseIa>()
            .Where(a => a.IdAnalise == idAnalise && a.Situacao == SituacaoAnaliseIa.EmProcessamento)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.ErrosIa, 0).SetProperty(a => a.Motivo, motivo));
}
