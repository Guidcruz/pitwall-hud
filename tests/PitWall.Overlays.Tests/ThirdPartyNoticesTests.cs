using System.Text.RegularExpressions;

namespace PitWall.Overlays.Tests;

/// <summary>
/// O THIRD-PARTY-NOTICES.txt (que vai ao lado do .exe) lista cada pacote que vai junto do app, com a versão certa:
/// trocar a versão de um pacote ou incluir um novo sem atualizar o aviso quebra aqui. Os pacotes que só aparecem no
/// build do app (transitivos) são conferidos no PitWall.App.Tests, que sempre compila o app antes.
/// </summary>
public class ThirdPartyNoticesTests
{
    private static readonly string Root = FindRoot();

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "THIRD-PARTY-NOTICES.txt")))
            dir = dir.Parent;
        return dir?.FullName ?? "";
    }

    private static readonly string Notices = File.ReadAllText(Path.Combine(Root, "THIRD-PARTY-NOTICES.txt"));

    private static bool Lists(string package, string version) =>
        Regex.IsMatch(Notices, $@"(?m)^\s+{Regex.Escape(package)}\s+{Regex.Escape(version)}\s");

    /// <summary>O LICENSE do repositório (a GPL-3.0), que vai na pasta do app como LICENSE.txt (GR-020.14).</summary>
    private static readonly string License = File.ReadAllText(Path.Combine(Root, "LICENSE"));

    private const string Gpl3Text = "\"This License\" refers to version 3 of the GNU General Public License.";
    private const string Lgpl21Text = "Version 2.1, February 1999";
    private const string Lgpl3Text = "0. Additional Definitions.";

    /// <summary>
    /// Licenças aceitas na tabela do começo do aviso, com o trecho que prova que o texto completo está lá. Regra 7 (desde
    /// o GR-020.8): só o que combina com a GPL-3.0-or-later do app (MIT, BSD, Apache-2.0, LGPL, GPL-3.0; a GPL-2.0 só
    /// "ou posterior"); nada GPL-2.0-only nem com licença comercial. O texto da GPL-3.0 pode estar só no LICENSE, que
    /// vai junto do app; a LGPL-3.0 completa a GPL-3.0 e usa o mesmo LICENSE. Os desenhos das pistas são do próprio
    /// jogo, não código: entram com o crédito, sem texto de licença.
    /// </summary>
    private static readonly Dictionary<string, string?> AllowedLicenses = new(StringComparer.Ordinal)
    {
        ["MIT"] = "Permission is hereby granted, free of charge",
        ["Apache-2.0"] = "TERMS AND CONDITIONS FOR USE, REPRODUCTION, AND DISTRIBUTION",
        ["BSD-2-Clause"] = "Redistribution and use in source and binary forms",
        ["BSD-3-Clause"] = "Redistribution and use in source and binary forms",
        ["OFL-1.1"] = "SIL OPEN FONT LICENSE Version 1.1",
        ["GPL-2.0-or-later"] = "Version 2, June 1991",
        ["GPL-3.0"] = Gpl3Text,
        ["GPL-3.0-only"] = Gpl3Text,
        ["GPL-3.0-or-later"] = Gpl3Text,
        ["LGPL-2.1-only"] = Lgpl21Text,
        ["LGPL-2.1-or-later"] = Lgpl21Text,
        ["LGPL-3.0-only"] = Lgpl3Text,
        ["LGPL-3.0-or-later"] = Lgpl3Text,
        ["Public domain"] = null,
        ["© iRacing.com"] = null,
    };

    /// <summary>As opções de uma licença dupla no formato SPDX ("GPL-2.0-only OR GPL-3.0-only"); uma licença só, ela mesma.</summary>
    private static string[] Alternatives(string license) =>
        license.Split(" OR ", StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Uma licença da tabela é aceita quando ela, ou uma das opções da licença dupla, está na lista (regra 7).</summary>
    internal static bool IsAllowedLicense(string license) => Alternatives(license).Any(AllowedLicenses.ContainsKey);

    /// <summary>O pacote "ou posterior" da GPL-2.0 traz o texto da GPL-2.0, cujo título só passa com ele na tabela.</summary>
    private static bool IsGpl2OrLater(string license) =>
        Alternatives(license).Contains("GPL-2.0-or-later", StringComparer.Ordinal);

    /// <summary>
    /// A tabela do começo (entre o título sublinhado e o primeiro texto de licença): linhas com dois espaços de recuo,
    /// colunas separadas por dois espaços ou mais; a última é a licença.
    /// </summary>
    private static List<(string Component, string License)> Table() =>
        IntroLines()
            .Where(l => Regex.IsMatch(l, @"^ {2}\S"))
            .Select(l => Regex.Split(l.Trim(), @"\s{2,}"))
            .Select(cols => (cols[0], cols[^1]))
            .ToList();

    /// <summary>O começo do aviso, entre o título sublinhado e o primeiro texto de licença.</summary>
    private static IEnumerable<string> IntroLines() =>
        Notices.Split('\n').Skip(2).TakeWhile(l => !l.StartsWith("=====", StringComparison.Ordinal));

    /// <summary>Uma frase exata, com qualquer espaço ou quebra de linha entre as palavras.</summary>
    private static Regex Phrase(string words) =>
        new(@"(?<![\p{L}\d])" + string.Join(@"\s+", words.Split(' ').Select(Regex.Escape)) + @"(?![\p{L}\d])",
            RegexOptions.IgnoreCase);

    /// <summary>
    /// Frases dos textos completos de licenças compatíveis que citam uma licença barrada só para dizer como ela se
    /// relaciona com a delas. Saem do texto antes da busca, sempre a frase inteira: o aviso de um pacote com outra
    /// redação continua barrado.
    /// </summary>
    private static readonly Regex[] CompatiblePassages =
    [
        // GPL-3.0, seção 13 (o LICENSE do app).
        Phrase("13. Use with the GNU Affero General Public License."),
        Phrase("combine any covered work with a work licensed under version 3 of the GNU Affero General Public License " +
               "into a single combined work"),
        Phrase("but the special requirements of the GNU Affero General Public License, section 13, concerning interaction"),
        // LGPL-2.1, seção 3: a cópia pode passar para a GPL comum, 2 "ou uma mais nova" (a frase seguinte).
        Phrase("so that they refer to the ordinary GNU General Public License, version 2, instead of to this License."),
        // MPL-2.0, 1.12: as "Secondary Licenses".
        Phrase("means either the GNU General Public License, Version 2.0, the GNU Lesser General Public License, " +
               "Version 2.1, the GNU Affero General Public License, Version 3.0, or any later versions of those licenses."),
    ];

    /// <summary>O título da GPL-2.0, que acompanha um pacote GPL-2.0-or-later (o texto é o mesmo do GPL-2.0-only).</summary>
    private static readonly Regex Gpl2Title = Phrase("GNU GENERAL PUBLIC LICENSE Version 2, June 1991");

    // Depois de uma GPL 1 ou 2: o "ou posterior" ("+", "-or-later", "or later", "or (at your option) any later") ou a
    // licença dupla com a 3 ("OR GPL-3.0", "or v3", "or (at your option) version 3", "/GPLv3").
    private const string OrLaterOrThree =
        @"(?:\(at\s+your\s+option\)\s+)?(?:(?:any\s+|a\s+)?later\b|(?:the\s+)?(?:GNU\s+)?(?:GPL[-_\s]*)?(?:v(?:ersion)?\.?\s*)?3(?!\d))";

    // Na mesma frase (até 80 letras, sem ponto nem ponto e vírgula), mesmo quebrada em linhas.
    private const string NotOrLaterInSentence = @"(?!\s*\+)(?![^.;]{0,80}\bor\s+" + OrLaterOrThree + ")";

    private static readonly Regex Incompatible = new(
        // AGPL: o nome e a sigla (AGPL, AGPLv3, AGPL-3.0-only). Só as frases exatas da GPL-3.0 e da MPL-2.0 passam
        // (CompatiblePassages); o aviso de um pacote ("licensed under version 3 of the GNU Affero…") é barrado.
        @"\bAFFERO\s+(?:GENERAL\s+PUBLIC|GPL)\b" +
        @"|(?<!\p{L})AGPL(?:v?\d+(?:\.\d+)*)?(?!\p{L})" +
        // GPL 1 ou 2 pela sigla (GPL-2.0, GPLv2, GPL_2.0, "GPL, version 2", "GPL (v2)", "GPL v2.0 only"), sem o
        // "ou posterior" nem a dupla com a 3 logo depois.
        @"|(?<!\p{L})GPL[-_\s,(]*(?:v(?:ersion)?\.?\s*)?[12](?:\.\d+)?(?:[-_\s]only)?" +
        @"(?![\d.]*(?:[-_\s]only)?(?:\+|[-_]or[-_]later\b|,?\s*(?:\bor\b|/)\s*" + OrLaterOrThree + @"))(?![\p{L}\d])" +
        // GPL 1 ou 2 por extenso, com o número depois ("GNU GENERAL PUBLIC LICENSE / Version 2, June 1991", "General
        // Public License (GPL) version 2", "General Public License (version 2)", "General Public License as published
        // by the Free Software Foundation; version 2"); o título da "Lesser" e da "Library" (LGPL) passa.
        @"|(?<!(?:LESSER|LIBRARY)\s+)\bGENERAL\s+PUBLIC\s+LICEN[CS]E(?:\s*\((?:GNU\s+)?GPL\))?" +
        @"(?:\s+as\s+published\s+by\s+the\s+Free\s+Software\s+Foundation)?(?:[,;]?\s+|\s*\()(?:either\s+)?" +
        @"(?:v(?:ersion)?\.?\s*)?[12](?:\.\d+)?(?!\.?\d)" + NotOrLaterInSentence +
        // Com o número antes ("version 2 of the GNU General Public License as published by…", o cabeçalho do kernel).
        @"|\bversion\s+[12](?:\.\d+)?(?!\.?\d)\s+of\s+the\s+GNU\s+(?:GENERAL\s+PUBLIC\s+LICEN[CS]E|GPL)\b" +
        @"(?:\s+as\s+published\s+by\s+the\s+Free\s+Software\s+Foundation)?" + NotOrLaterInSentence +
        // Só a fundação antes do número ("…by the Free Software Foundation, version 2"), fora de uma frase da LGPL.
        @"|(?<!\b(?:LESSER|LIBRARY|LGPL)\b[^.;]{0,160})\bFree\s+Software\s+Foundation[,;]?\s+(?:either\s+)?" +
        @"(?:version|v\.?)\s*[12](?:\.\d+)?(?!\.?\d)" + NotOrLaterInSentence +
        // Licença comercial ou proprietária, nos três idiomas.
        @"|\b(?:commercial|proprietary)\s+licen[cs]e" +
        @"|\blicen[çc]a\s+(?:comercial|propriet[áa]ria)|\blicencia\s+(?:comercial|propietaria)",
        RegexOptions.IgnoreCase);

    /// <summary>
    /// Menções às licenças que não combinam com a GPL-3.0-or-later do PitWall HUD (regra 7): a AGPL (por extenso ou
    /// pela sigla), a GPL 1 ou 2 sem o "ou posterior" (GPL-2.0-only, GPLv2, o texto "GNU GENERAL PUBLIC LICENSE /
    /// Version 2", "version 2 of the GNU General Public License"…) e a licença comercial ou proprietária. Passam a
    /// GPL-3.0 (a sigla e o texto), a GPL 2 "ou posterior", a dupla "GPL-2.0 OR GPL-3.0", a LGPL (a sigla, o título e o
    /// texto da 2.1 e da 3.0) e o texto da MPL-2.0. O título da GPL-2.0 só passa com <paramref name="gpl2OrLaterListed"/>:
    /// um pacote GPL-2.0-or-later na tabela, que traz esse texto.
    /// </summary>
    internal static List<string> IncompatibleLicenseMentions(string text, bool gpl2OrLaterListed = false)
    {
        foreach (var passage in CompatiblePassages)
            text = passage.Replace(text, " ");
        if (gpl2OrLaterListed)
            text = Gpl2Title.Replace(text, " ");
        return Incompatible.Matches(text).Select(m => m.Value).ToList();
    }

    [Fact]
    public void Lists_every_package_the_app_references()
    {
        var versions = Regex.Matches(File.ReadAllText(Path.Combine(Root, "Directory.Packages.props")),
                "<PackageVersion Include=\"(?<id>[^\"]+)\" Version=\"(?<v>[^\"]+)\"")
            .ToDictionary(m => m.Groups["id"].Value, m => m.Groups["v"].Value);
        var src = Path.Combine(Root, "src");
        // Sem o _wpftmp.csproj do build do App: ele some no meio da leitura se o build ainda roda (27/11).
        var used = Directory.EnumerateFiles(src, "*.csproj", SearchOption.AllDirectories)
            .Where(f => !RepositoryRulesTests.IsBuildOutput(src, f))
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), "<PackageReference Include=\"(?<id>[^\"]+)\"")
                .Select(m => m.Groups["id"].Value))
            .Distinct()
            .ToList();

        used.Should().NotBeEmpty();
        used.Where(id => !Lists(id, versions[id])).Should().BeEmpty();
    }

    [Theory]
    [InlineData("Permission is hereby granted, free of charge")]
    [InlineData("TERMS AND CONDITIONS FOR USE, REPRODUCTION, AND DISTRIBUTION")]
    [InlineData("SIL OPEN FONT LICENSE Version 1.1")]
    public void Has_the_full_license_texts(string text) => Notices.Should().Contain(text);

    [Fact]
    public void Has_no_license_that_conflicts_with_the_GPL3()
    {
        // O PitWall HUD é GPL-3.0-or-later (GR-020): o parágrafo da licença dele passa; um pacote GPL-2.0-only, AGPL ou
        // com licença comercial que entrasse traria o texto ou a sigla.
        var gpl2OrLaterListed = Table().Any(r => IsGpl2OrLater(r.License));
        string.Join(", ", IncompatibleLicenseMentions(Notices, gpl2OrLaterListed)).Should()
            .BeEmpty("regra 7: o app é GPL-3.0-or-later, e nada AGPL, GPL 1 ou 2 sem \"ou posterior\" nem com licença " +
                     "comercial vai junto dele");
    }

    [Fact]
    public void Says_the_app_is_GPL3_or_later()
    {
        var intro = string.Join('\n', IntroLines());
        Regex.Matches(intro, @"\bGPL-3\.0-or-later\b").Should()
            .HaveCount(3, "o parágrafo da licença, em pt-BR, en e es");
        Regex.Matches(intro, @"\bLICENSE\.txt\b").Should().HaveCount(3, "o nome do arquivo na pasta do app");
    }

    /// <summary>
    /// O texto da GPL-3.0 (o LICENSE do repositório) passa: um componente GPL-3.0 pode vir com ele no aviso, mesmo com
    /// a seção 13 citando a "GNU Affero General Public License".
    /// </summary>
    [Fact]
    public void The_GPL3_text_passes_the_check()
    {
        License.Should().Contain("Version 3, 29 June 2007").And.Contain("GNU Affero General Public License")
            .And.Contain(Gpl3Text);
        string.Join(", ", IncompatibleLicenseMentions(License)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("GNU AFFERO GENERAL PUBLIC LICENSE\n                       Version 3, 19 November 2007")]
    [InlineData("Licensed under the GNU Affero General Public License.")]
    [InlineData("Licensed under version 3 of the GNU Affero General Public License.")]
    [InlineData("a work licensed under version 3 of the GNU Affero General Public License")]
    [InlineData("Use with the GNU Affero General Public License only.")]
    [InlineData("Affero GPL")]
    [InlineData("(AGPL-3.0)")]
    [InlineData("AGPL-3.0-or-later")]
    [InlineData("YamlThing 1.0   AGPLv3")]
    [InlineData("GNU GENERAL PUBLIC LICENSE\n                       Version 2, June 1991")]
    [InlineData("GNU GENERAL PUBLIC LICENSE\r\n                       Version 1, February 1989")]
    [InlineData("under the terms of the GNU General Public License, version 2.")]
    [InlineData("YamlThing 1.0   GPL-2.0-only")]
    [InlineData("YamlThing 1.0   GPL-2.0")]
    [InlineData("YamlThing 1.0   GPLv2")]
    [InlineData("Licensed under the GPL v2.")]
    [InlineData("Released under the GPL, version 2.")]
    [InlineData("Licensed under the GPL (v2).")]
    [InlineData("YamlThing 1.0   GPL v2.0 only")]
    [InlineData("YamlThing 1.0   GPL-2.0 only")]
    [InlineData("the GNU General Public License as published by the Free Software Foundation, version 2.")]
    [InlineData("the GNU General Public License as published by the\nFree Software Foundation; version 2 of the " +
                "License.")]
    [InlineData("gpl-1.0-only")]
    // As formas da GPL-2.0-only que escapavam até o GR-020.8.
    [InlineData("the GNU General Public License (GPL) version 2.")]
    [InlineData("the GNU General Public License (GPL), version 2.")]
    [InlineData("the GNU General Public License (version 2).")]
    [InlineData("under the terms of version 2 of the GNU General Public License as published by\nthe Free Software " +
                "Foundation.")]
    [InlineData("under the terms of version 2 of the GNU GPL.")]
    [InlineData("the GNU GPL as published by the Free Software Foundation, version 2.")]
    [InlineData("published by the Free Software Foundation, version 2.")]
    [InlineData("YamlThing 1.0   GPL_2.0")]
    [InlineData("YamlThing 1.0   GPL_2.0_only")]
    // Só a frase inteira da LGPL-2.1 e da MPL-2.0 passa; o aviso de um pacote com outra redação, não.
    [InlineData("Licensed under the ordinary GNU General Public License, version 2.")]
    [InlineData("means either the GNU General Public License, Version 2.0.")]
    // A dupla só passa com a 3; com a AGPL, não.
    [InlineData("YamlThing 1.0   GPL-2.0-only OR AGPL-3.0-only")]
    [InlineData("YamlThing 1.0   GPL-2.0 OR GPL-1.0")]
    [InlineData("Available under a commercial license.")]
    [InlineData("Proprietary License")]
    [InlineData("Uso sob licença comercial.")]
    [InlineData("Uso bajo licencia comercial.")]
    public void The_license_check_finds_the_incompatible_ones(string text) =>
        IncompatibleLicenseMentions(text).Should().NotBeEmpty();

    [Theory]
    [InlineData("GNU GENERAL PUBLIC LICENSE\n                       Version 3, 29 June 2007")]
    [InlineData("software livre, sob a GPL-3.0-or-later (GNU\n       General Public License, versão 3 ou posterior")]
    [InlineData("free software under the GPL-3.0-or-later (GNU\n       General Public License, version 3 or later")]
    [InlineData("YamlThing 1.0   GPLv3")]
    [InlineData("YamlThing 1.0   GPL-3.0-only")]
    [InlineData("YamlThing 1.0   GPL-2.0-or-later")]
    [InlineData("YamlThing 1.0   GPLv2+")]
    [InlineData("YamlThing 1.0   GPL-2.0+")]
    [InlineData("Licensed under the GPL version 2 or later.")]
    [InlineData("Licensed under the GPL version 2, or (at your option) any later version.")]
    [InlineData("This file is licensed under the GPL v2, or a later version\nat the discretion of Linus.")]
    [InlineData("Licensed under the GPL (v2 or later).")]
    [InlineData("either version 2 of the License, or (at your option) any later version.")]
    [InlineData("the GNU General Public License, version 2, or (at your option) any later version.")]
    [InlineData("the GNU General Public License, version 2,\n or (at your option) any later version.")]
    [InlineData("the GNU General Public License as published by the Free Software Foundation; either version 2 of " +
                "the License, or (at your option) any later version.")]
    // Sem versão, a GPL deixa escolher qualquer uma (seção 14), então a 3 serve.
    [InlineData("Licensed under the GPL.")]
    [InlineData("GNU LESSER GENERAL PUBLIC LICENSE\n                       Version 2.1, February 1999")]
    [InlineData("GNU Library General Public License, version 2")]
    [InlineData("LGPL-2.1-only")]
    [InlineData("YamlThing 1.0   LGPL-3.0-or-later")]
    [InlineData("under the terms of the GNU Lesser General Public License as published by the Free Software " +
                "Foundation; version 2.1 of the License.")]
    [InlineData("under the terms of the GNU LGPL as published by the Free Software Foundation, version 2.1.")]
    // A LGPL-2.1, seção 3, como está no texto completo.
    [InlineData("you must alter all the notices that refer to this License, so\nthat they refer to the ordinary GNU " +
                "General Public License, version 2,\ninstead of to this License.  (If a newer version than version 2 " +
                "of the\nordinary GNU General Public License has appeared, then you can specify\nthat version instead " +
                "if you wish.)")]
    // A MPL-2.0, 1.12, como está no texto completo.
    [InlineData("1.12. \"Secondary License\"\n    means either the GNU General Public License, Version 2.0, the GNU\n" +
                "    Lesser General Public License, Version 2.1, the GNU Affero General\n    Public License, Version " +
                "3.0, or any later versions of those\n    licenses.")]
    // A dupla com a 3: dá para escolher a 3.
    [InlineData("YamlThing 1.0   GPL-2.0 OR GPL-3.0")]
    [InlineData("YamlThing 1.0   GPL-2.0-only OR GPL-3.0-only")]
    [InlineData("Licensed under the GPLv2 or v3.")]
    [InlineData("Licensed under the GPL v2 or GPL v3.")]
    [InlineData("YamlThing 1.0   GPLv2/GPLv3")]
    [InlineData("the GNU General Public License version 2 or version 3.")]
    [InlineData("under the terms of version 2 of the GNU General Public License or (at your option) version 3.")]
    [InlineData("the GNU General Public License as published by the Free Software Foundation; either version 2 of " +
                "the License or (at your option) version 3 or any later version accepted by the membership of KDE e.V.")]
    [InlineData("YamlThing 1.0   GPL_2.0_or_later")]
    // As três frases da seção 13 da GPL-3.0, como estão no LICENSE.
    [InlineData("13. Use with the GNU Affero General Public License.")]
    [InlineData("permission to link or combine any covered work with a work licensed\nunder version 3 of the GNU " +
                "Affero General Public License into a single\ncombined work")]
    [InlineData("but the special requirements of the GNU Affero General Public License,\nsection 13, concerning " +
                "interaction through a network")]
    [InlineData("SIGPLAN Notices")]
    [InlineData("GPLOT")]
    [InlineData("GNU Make")]
    [InlineData("Apache License 2.0 · MIT · OFL-1.1")]
    [InlineData("SIL OPEN FONT LICENSE Version 1.1")]
    [InlineData("Mozilla Public License 2.0")]
    [InlineData("(including but not limited to damages for loss of goodwill, work stoppage, computer failure or " +
                "malfunction, or any and all other commercial damages or losses)")]
    public void The_license_check_lets_the_compatible_ones_through(string text) =>
        IncompatibleLicenseMentions(text).Should().BeEmpty();

    /// <summary>
    /// O texto da GPL-2.0 que vem com um pacote GPL-2.0-or-later: o título só passa com esse pacote na tabela, e o aviso
    /// de um pacote GPL-2.0-only continua barrado.
    /// </summary>
    [Fact]
    public void The_GPL2_title_passes_only_with_a_GPL2_or_later_package()
    {
        const string title = "GNU GENERAL PUBLIC LICENSE\n                       Version 2, June 1991";
        IncompatibleLicenseMentions(title).Should().NotBeEmpty();
        IncompatibleLicenseMentions(title, gpl2OrLaterListed: true).Should().BeEmpty();
        IncompatibleLicenseMentions("under the terms of the GNU General Public License, version 2.", gpl2OrLaterListed: true)
            .Should().NotBeEmpty();
        IsGpl2OrLater("GPL-2.0-or-later").Should().BeTrue();
        IsGpl2OrLater("MIT OR GPL-2.0-or-later").Should().BeTrue();
        IsGpl2OrLater("GPL-2.0-only").Should().BeFalse();
    }

    [Theory]
    [InlineData("MIT", true)]
    [InlineData("GPL-3.0", true)]
    [InlineData("GPL-3.0-only", true)]
    [InlineData("GPL-3.0-or-later", true)]
    [InlineData("GPL-2.0-or-later", true)]
    [InlineData("LGPL-2.1-only", true)]
    [InlineData("LGPL-2.1-or-later", true)]
    [InlineData("LGPL-3.0-only", true)]
    [InlineData("LGPL-3.0-or-later", true)]
    [InlineData("GPL-2.0-only OR GPL-3.0-only", true)]
    [InlineData("MIT OR Apache-2.0", true)]
    [InlineData("GPL-2.0-only", false)]
    [InlineData("GPL-2.0", false)]
    [InlineData("GPL-1.0-or-later", false)]
    [InlineData("AGPL-3.0-only", false)]
    [InlineData("GPL-2.0-only OR AGPL-3.0-only", false)]
    [InlineData("MPL-2.0", false)]
    [InlineData("LicenseRef-Commercial", false)]
    [InlineData("gpl-3.0-only", false)]
    public void The_table_takes_only_the_licenses_of_rule_7(string license, bool allowed) =>
        IsAllowedLicense(license).Should().Be(allowed);

    [Fact]
    public void Every_component_has_an_allowed_license_with_its_text()
    {
        var table = Table();
        table.Should().HaveCountGreaterThan(5, "a tabela do começo do aviso precisa ser lida");

        string.Join(Environment.NewLine,
                table.Where(r => !IsAllowedLicense(r.License)).Select(r => $"{r.Component}: {r.License}"))
            .Should().BeEmpty("regra 7: só MIT, Apache-2.0, BSD, OFL, LGPL, GPL-3.0, GPL-2.0-or-later e domínio público; " +
                              "outra licença é decisão do Guilherme");
        // Numa licença dupla, basta o texto de uma das opções aceitas. O da GPL-3.0 pode estar só no LICENSE.
        string.Join(Environment.NewLine,
                table.Where(r => IsAllowedLicense(r.License) && !Alternatives(r.License).Any(HasItsText))
                    .Select(r => $"{r.Component}: {r.License}"))
            .Should().BeEmpty("cada licença da tabela tem o texto completo mais abaixo (a GPL-3.0, também no LICENSE)");
    }

    private static bool HasItsText(string license) =>
        AllowedLicenses.TryGetValue(license, out var text)
        && (text is null || Notices.Contains(text, StringComparison.Ordinal) || License.Contains(text, StringComparison.Ordinal));
}
