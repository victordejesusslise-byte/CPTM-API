using Microsoft.EntityFrameworkCore;
using ViaPermanente.Dominio.Ia.Models;
using ViaPermanente.Dominio.Pecas.Models;
using ViaPermanente.Dominio.Pessoas.Models;

namespace ViaPermanente.Dados.Configuracoes;

/// <summary>ANALISE_IA e ANALISE_IA_DORMENTE: as fotos mandadas à IA dos dormentes e o que ela achou em cada uma.</summary>
internal static class IaConfiguracao
{
    public static void Aplicar(ModelBuilder mb)
    {
        // A análise: chave, a fila (em processamento, da mais antiga para a mais nova) e as ligações a quem mandou e à peça.
        mb.Entity<AnaliseIa>(e =>
        {
            e.HasKey(x => x.IdAnalise);
            e.HasIndex(x => new { x.Situacao, x.DataPedido });
        });
        mb.Fk<AnaliseIa, Usuario>(x => x.IdUsuario);
        mb.Fk<AnaliseIa, Dormente>(x => x.IdDormente);

        // Cada dormente achado: as confianças vão de 0 a 1, como na DETECCAO_IMAGEM.
        mb.Entity<AnaliseIaDormente>(e =>
        {
            e.HasKey(x => x.IdAnaliseDormente);
            e.HasIndex(x => new { x.IdAnalise, x.Numero }).IsUnique();
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_ANALISE_IA_DORMENTE_confianca_deteccao", "[confianca_deteccao] BETWEEN 0 AND 1");
                t.HasCheckConstraint("CK_ANALISE_IA_DORMENTE_confianca_qualidade", "[confianca_qualidade] BETWEEN 0 AND 1");
            });
        });
        mb.Fk<AnaliseIaDormente, AnaliseIa>(x => x.IdAnalise);
    }
}
