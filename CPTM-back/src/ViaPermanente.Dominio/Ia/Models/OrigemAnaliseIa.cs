namespace ViaPermanente.Dominio.Ia.Models;

/// <summary>De onde veio a foto mandada à IA.</summary>
public enum OrigemAnaliseIa
{
    /// <summary>Tirada na hora, pela câmera do computador ou do celular.</summary>
    Camera,
    /// <summary>Um arquivo escolhido pela pessoa.</summary>
    Arquivo,
    /// <summary>Uma das fotos de exemplo, para a demonstração sem dormente de verdade.</summary>
    Exemplo
}
