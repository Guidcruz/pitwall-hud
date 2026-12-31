using PitWall.Core.Formatting;

namespace PitWall.Core.Tests;

/// <summary>Nomes de carros da lista oficial do iRacing e a logo que ela usa para cada um (conferido em 2026-10-09).</summary>
public class CarBrandsTests
{
    [Theory]
    [InlineData("Global Mazda MX-5 Cup", "mazda")]
    [InlineData("Mazda MX-5 Cup", "mazda")]                         // como o jogo mandou na corrida de conferência
    [InlineData("[Legacy] Pro Mazda", "promazda")]
    [InlineData("Ferrari 296 GT3", "ferrari")]
    [InlineData("Porsche 911 GT3 R (992)", "porsche")]
    [InlineData("Mercedes-AMG GT3 2020", "amg")]
    [InlineData("Mercedes-AMG W12 E Performance", "mercedesf1")]
    [InlineData("Mercedes-AMG W13 E Performance", "mercedes")]
    [InlineData("Aston Martin Vantage GT3 EVO", "astonmartin")]
    [InlineData("Williams-Toyota FW31", "williams")]
    [InlineData("Super Formula SF23 - Toyota", "superformulasf23")]
    [InlineData("Super Formula Lights", "superformulalights")]
    [InlineData("NASCAR Cup Series Next Gen Toyota Camry", "toyota")]
    [InlineData("ARCA Menards Chevrolet Impala", "chevrolet")]
    [InlineData("Legends Ford '34 Coupe", "legends")]
    [InlineData("Dirt Legends Ford '34 Coupe", "legends")]
    [InlineData("SCCA Spec Racer Ford", "scca")]
    [InlineData("Formula Renault 2.0", "formularenault20")]
    [InlineData("Renault Clio", "renault")]
    [InlineData("Lucas Oil Off Road Pro 2 Truck", "pro2truck")]
    [InlineData("NASCAR Truck RAM", "dodgeram")]
    [InlineData("VW Beetle - Lite", "volkswagen")]
    [InlineData("Ruf RT 12R Track", "ruf")]
    [InlineData("Ray FF1600", "rayracing")]
    [InlineData("Lotus 79", "lotus")]
    [InlineData("HPD ARX-01c", "hpd")]
    [InlineData("Acura NSX GT3 EVO 22", "acura")]
    [InlineData("Hyundai Elantra N TCR", "hyundai")]
    public void Picks_the_logo_by_the_first_brand_in_the_name(string car, string logo)
    {
        CarBrands.LogoKey(car).Should().Be(logo);
    }

    [Theory]
    [InlineData("Sprint Car")]
    [InlineData("Modified - SK")]
    [InlineData("Raymond Special")]   // "Ray" só como palavra inteira
    [InlineData("")]
    [InlineData(null)]
    public void Unknown_brand_has_no_logo(string? car)
    {
        CarBrands.LogoKey(car).Should().BeNull();
    }

    [Theory]
    [InlineData("BRA", "br")]
    [InlineData("USA", "us")]
    [InlineData("GBR", "gb")]
    [InlineData("PSE", "ps")]
    public void Flag_file_uses_two_letters(string alpha3, string alpha2)
    {
        Countries.Alpha2(alpha3).Should().Be(alpha2);
        Countries.Alpha3("Palestine").Should().Be("PSE");
    }
}
