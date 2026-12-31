"""Gera os ResourceDictionary do tema (src/PitWall.UI/Theme) a partir de design/tokens.json.

Uso: python tools/gen-theme.py   (rodar de novo sempre que tokens.json mudar)
"""
import json, os, re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TOKENS = os.path.join(ROOT, "design", "tokens.json")
OUT = os.path.join(ROOT, "src", "PitWall.UI", "Theme")

HEADER = ('<!-- Gerado por tools/gen-theme.py a partir de design/tokens.json. Não editar à mão. -->\n'
          '<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"\n'
          '                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"\n'
          '                    xmlns:sys="clr-namespace:System;assembly=System.Runtime">\n')
FOOTER = '</ResourceDictionary>\n'


def pascal(name):
    return name[0].upper() + name[1:]


def to_argb(value):
    """#RRGGBB ou rgba(r,g,b,a) -> #AARRGGBB / #RRGGBB. Retorna None para valores derivados."""
    if value.startswith("#"):
        return value.upper()
    m = re.fullmatch(r"rgba\((\d+),\s*(\d+),\s*(\d+),\s*([\d.]+)\)", value)
    if not m:
        return None
    r, g, b = (int(m.group(i)) for i in range(1, 4))
    a = round(float(m.group(4)) * 255)
    return f"#{a:02X}{r:02X}{g:02X}{b:02X}"


def brush(key, value):
    argb = to_argb(value)
    if argb is None:
        return ""
    return (f'    <Color x:Key="{key}Color">{argb}</Color>\n'
            f'    <SolidColorBrush x:Key="{key}" Color="{argb}" />\n')


def write(rel, body):
    path = os.path.join(OUT, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\r\n") as f:
        f.write(HEADER + body + FOOTER)


def main():
    t = json.load(open(TOKENS, encoding="utf-8"))

    for name, colors in t["themes"].items():
        write(f"Themes/{pascal(name)}.xaml", "".join(brush(pascal(k), v) for k, v in colors.items()))

    for name, acc in t["accents"].items():
        write(f"Accents/{pascal(name)}.xaml",
              "".join(brush(pascal(k), v) for k, v in acc.items() if isinstance(v, str)))

    # O acento da interface do app, por tema (rodada "tema claro", 2026-11-23; docs/02 §Cor de destaque). As chaves Acc* de
    # Accents/ servem também aos overlays, que ficam sobre o jogo e não seguem o tema; por isso a interface usa as AppAcc*,
    # num dicionário por tema e acento. No escuro, os valores são os mesmos de Accents/ (a interface não muda); no claro, os
    # de "appLight". AppAccText é o acento como texto (no escuro, o próprio acc).
    for name, acc in t["accents"].items():
        dark = {"accText": acc["acc"], "accHi": acc["accHi"], "accBg": acc["accBg"], "accBd": acc["accBd"],
                "accBd2": acc["accBd2"]}
        for theme, values in (("Dark", dark), ("Light", acc["appLight"])):
            write(f"AppAccents/{theme}/{pascal(name)}.xaml",
                  "".join(brush("App" + pascal(k), values[k]) for k in dark))

    body = "    <!-- Status -->\n"
    body += "".join(brush(pascal(k), v) for k, v in t["status"].items())
    body += "\n    <!-- Amostras das cores de destaque (bolinhas em Configurações › Aparência) -->\n"
    body += "".join(brush("AccentSwatch" + pascal(name), acc["acc"]) for name, acc in t["accents"].items())
    body += "\n    <!-- Corrida -->\n"
    race = t["race"]
    for k, v in race.items():
        if isinstance(v, str):
            body += brush("Race" + pascal(k), v)
    for i, c in enumerate(race["classFallback"], 1):
        body += brush(f"RaceClass{i}Bg", c["bg"]) + brush(f"RaceClass{i}Fg", c["fg"])
    for lic, c in race["license"].items():
        for part, v in c.items():
            body += brush(f"License{pascal(lic.lower())}{pascal(part)}", v)
    for k in ("bg", "fg"):
        body += brush("RaceFasterClassBanner" + pascal(k), race["fasterClassBanner"][k])
    body += f'    <sys:Double x:Key="OverlayOpacityDefault">{race["overlayOpacityDefault"]}</sys:Double>\n'
    write("Colors.xaml", body)

    s = t["sizes"]
    body = f'    <sys:Double x:Key="OverlayBasePx">{s["overlayBasePx"]}</sys:Double>\n'
    body += f'    <sys:Double x:Key="RowHeightEm">{s["rowHeightEm"]}</sys:Double>\n'
    body += f'    <sys:Double x:Key="RowHeightCompactEm">{s["rowHeightCompactEm"]}</sys:Double>\n'
    for k, v in s["radius"].items():
        if k.endswith("Em"):
            body += f'    <sys:Double x:Key="Radius{pascal(k)}">{v}</sys:Double>\n'
        else:
            body += f'    <CornerRadius x:Key="Radius{pascal(k)}">{v}</CornerRadius>\n'
    body += f'    <sys:Double x:Key="TouchTarget">{s["touchTarget"]}</sys:Double>\n'
    body += f'    <sys:Double x:Key="EditGrid">{s["editGrid"]}</sys:Double>\n'
    # Medidas da moldura do app (redesenho de 2026-11-18, docs/02 §Tokens e medidas do redesenho).
    body += "\n    <!-- Moldura do app (layout) -->\n"
    for k, v in t["layout"].items():
        body += f'    <sys:Double x:Key="{pascal(k)}">{v}</sys:Double>\n'
    write("Sizes.xaml", body)

    fonts = t["fonts"]
    base = "pack://application:,,,/PitWall.UI;component/Resources/Fonts/"
    # Uma pasta por família (Resources/Fonts/BarlowCondensed/...), ver PitWall.UI.csproj.
    body = "".join(f'    <FontFamily x:Key="Font{pascal(role)}">{base}{f["family"].replace(" ", "")}/#{f["family"]}</FontFamily>\n'
                   for role, f in fonts.items())
    write("Fonts.xaml", body)
    print("tema gerado em", OUT)


if __name__ == "__main__":
    main()
