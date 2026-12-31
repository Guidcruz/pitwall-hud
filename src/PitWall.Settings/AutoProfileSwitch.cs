namespace PitWall.Settings;

/// <summary>
/// Troca de perfil por carro (docs/03 §1.1): cada perfil guarda os carros que o ativam; ao entrar
/// num desses carros, o perfil troca sozinho. Um carro fica em um perfil só.
/// </summary>
public static class AutoProfileSwitch
{
    /// <summary>O perfil que tem este carro na lista, ou nulo.</summary>
    public static string? ProfileFor(IReadOnlyList<Profile> profiles, string? car)
    {
        if (string.IsNullOrWhiteSpace(car))
            return null;
        return profiles.FirstOrDefault(p => p.AutoSwitchCars.Any(c => Same(c, car)))?.Name;
    }

    /// <summary>Põe o carro no perfil e tira dos outros. Devolve só os perfis que mudaram.</summary>
    public static IReadOnlyList<Profile> AssignCar(IReadOnlyList<Profile> profiles, string profileName, string car)
    {
        car = car.Trim();
        var changed = new List<Profile>();
        foreach (var p in profiles)
        {
            var mine = string.Equals(p.Name, profileName, StringComparison.CurrentCultureIgnoreCase);
            var has = p.AutoSwitchCars.Any(c => Same(c, car));
            if (mine && !has)
                changed.Add(p with { AutoSwitchCars = [.. p.AutoSwitchCars, car] });
            else if (!mine && has)
                changed.Add(p with { AutoSwitchCars = p.AutoSwitchCars.Where(c => !Same(c, car)).ToList() });
        }
        return changed;
    }

    private static bool Same(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
}
