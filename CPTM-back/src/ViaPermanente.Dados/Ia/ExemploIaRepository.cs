using ViaPermanente.Dominio.Ia;

namespace ViaPermanente.Dados.Ia;

/// <summary>As fotos de exemplo numa pasta (ia-exemplos, na raiz do CPTM-back; no Docker, /app/ia-exemplos).</summary>
public class ExemploIaRepository(string pasta) : IExemploIaRepository
{
    public IReadOnlyList<string> Nomes()
        => Directory.Exists(pasta)
            ? Directory.GetFiles(pasta).Select(Path.GetFileName).OfType<string>()
                .Where(n => n.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                .Order(StringComparer.OrdinalIgnoreCase).ToList()
            : [];

    // Só abre um nome que está na lista: um nome com caminho (..\appsettings.json) não passa.
    public byte[]? Ler(string nome)
        => Nomes().Contains(nome, StringComparer.OrdinalIgnoreCase) ? File.ReadAllBytes(Path.Combine(pasta, nome)) : null;
}
