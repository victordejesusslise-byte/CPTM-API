using ViaPermanente.Dominio.Ia;

namespace ViaPermanente.Api.Ia;

/// <summary>
/// A porta de entrada do relógio da IA: a cada Ia__ReleituraSegundos (30 s), relê o que ficou em processamento,
/// se a IA estiver no ar. É o "quando a IA voltar, ela pega esse ponto e relê" (Victor, 2026-12-03).
/// </summary>
public class ReleituraIaHandler(IServiceScopeFactory escopos, IaOpcoes opcoes, ILogger<ReleituraIaHandler> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken parar)
    {
        using var relogio = new PeriodicTimer(TimeSpan.FromSeconds(opcoes.ReleituraSegundos));
        while (await relogio.WaitForNextTickAsync(parar))
        {
            try
            {
                // Um escopo novo a cada rodada, porque o service usa o banco.
                using var escopo = escopos.CreateScope();
                var concluidas = await escopo.ServiceProvider.GetRequiredService<AnaliseIaService>().Releitura(parar);
                if (concluidas > 0)
                    log.LogInformation("IA: {Concluidas} análise(s) em processamento relida(s) e concluída(s).", concluidas);
            }
            catch (Exception erro) when (erro is not OperationCanceledException)
            {
                // Uma rodada que falha não derruba o back: fica no log e tenta na próxima.
                log.LogError(erro, "A releitura da IA falhou; tenta de novo na próxima rodada.");
            }
        }
    }
}
