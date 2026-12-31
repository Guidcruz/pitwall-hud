namespace PitWall.Settings;

/// <summary>
/// Quando "Atualizar automaticamente" (Sobre › Atualizações, docs/03 §6) age de fato: procurar pelo relógio, baixar
/// sozinho e instalar ao fechar o app ou ao abrir com o Windows. Só na pasta de dados padrão. Com
/// <c>PITWALL_DATA_DIR</c> (o ambiente de teste, regra 9), fica desligada, seja qual for a opção: um app de teste
/// baixaria a versão pública e a instalaria por cima do app de verdade do PC. O que só age pelo clique ("Verificar
/// atualizações", "Baixar e instalar", "Instalar agora") continua, contra o endereço do <c>PITWALL_UPDATE_URL</c>.
/// </summary>
public sealed class AutoUpdatePolicy
{
    /// <param name="defaultDataFolder">A pasta de dados é a padrão (<see cref="AppPaths.IsDefault"/>).</param>
    public AutoUpdatePolicy(bool defaultDataFolder) => Allowed = defaultDataFolder;

    /// <summary>A regra para as pastas do app.</summary>
    public static AutoUpdatePolicy For(AppPaths paths) => new(paths.IsDefault);

    /// <summary>A atualização automática pode agir (pasta de dados padrão).</summary>
    public bool Allowed { get; }

    /// <summary>Para o log: por que a atualização automática ficou desligada; nulo quando ela vale.</summary>
    public string? DisabledReason => Allowed
        ? null
        : "a pasta de dados não é a padrão (PITWALL_DATA_DIR, ambiente de teste): o app não procura, não baixa nem instala "
          + "sozinho; só pelo botão do Sobre";

    /// <summary>"Atualizar automaticamente" vale agora: a opção ligada e a regra permitindo.</summary>
    public bool IsOn(UpdateSettings updates) => Allowed && updates.Auto;
}
