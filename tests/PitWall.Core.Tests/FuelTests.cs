using PitWall.Core.Calc;

namespace PitWall.Core.Tests;

/// <summary>Exemplos numéricos de docs/05 §5.1 e docs/10 (os mesmos do mockup Fuel.dc.html).</summary>
public class FuelCalculatorTests
{
    // "Na corrida": total 90, volta 41 com 40% feita, 61,4 L, média 2,84, margem 1 volta, tanque 100.
    private static readonly FuelInputs Racing = new(61.4, 2.84, 41, 0.4, 90, 1, 100);

    private static FuelPlan Plan(FuelInputs i) => FuelCalculator.Compute(i)!;

    [Fact]
    public void Racing_example()
    {
        var p = Plan(Racing);
        p.LapsInTank.Should().BeApproximately(21.6, 0.05);
        p.LapsLeft.Should().BeApproximately(49.6, 1e-9);
        p.Add.Should().BeApproximately(82.3, 0.05);
        p.Stops.Should().Be(1);
        p.WindowStart.Should().Be(56);
        p.WindowEnd.Should().Be(61);
        p.BoxThisLap.Should().BeFalse();
        p.NoStop.Should().BeFalse();
        p.NeedSave.Should().BeFalse();
    }

    [Fact]
    public void Low_fuel_means_box_this_lap()
    {
        // Volta 59, 5,2 L → winEnd 59 → "ENTRE NO BOX NESTA VOLTA"; abastecer 87,4 L.
        var p = Plan(Racing with { Lap = 59, FuelLiters = 5.2 });
        p.WindowEnd.Should().Be(59);
        p.BoxThisLap.Should().BeTrue();
        p.Add.Should().BeApproximately(87.4, 0.05);
        p.LapsInTank.Should().BeApproximately(1.8, 0.05);
    }

    [Fact]
    public void No_stop_needed()
    {
        // Total 30, volta 12 (40%), 60,2 L → sobra 7,4 L e 2,6 voltas.
        var p = Plan(Racing with { TotalLaps = 30, Lap = 12, FuelLiters = 60.2 });
        p.NoStop.Should().BeTrue();
        p.Stops.Should().Be(0);
        p.LapsLeft.Should().BeApproximately(18.6, 1e-9);
        p.FinishSpare.Should().BeApproximately(7.4, 0.05);
        p.FinishSpareLaps.Should().BeApproximately(2.6, 0.05);
        p.StretchStatus.Should().Be(StretchStatus.NotNeeded);
    }

    [Fact]
    public void At_the_limit_can_make_it_by_saving()
    {
        // 51,0 L → meta 2,74 L/v (−0,10) ou splash de ~4,7 L.
        var p = Plan(Racing with { TotalLaps = 30, Lap = 12, FuelLiters = 51.0 });
        p.NoStop.Should().BeFalse();
        p.NeedSave.Should().BeTrue();
        p.TargetToFinish.Should().BeApproximately(2.74, 0.005);
        (2.84 - p.TargetToFinish).Should().BeApproximately(0.10, 0.005);
        p.Add.Should().BeApproximately(4.7, 0.05);
    }

    [Fact]
    public void Mandatory_stop_without_fuel()
    {
        // Sem parada + parada obrigatória → "Parada obrigatória · sem abastecer", janela 13–29.
        var p = Plan(Racing with { TotalLaps = 30, Lap = 12, FuelLiters = 60.2, MandatoryStop = true });
        p.Mandatory.Should().BeTrue();
        p.NoStop.Should().BeTrue();
        p.Stops.Should().Be(1);
        p.WindowStart.Should().Be(13);
        p.WindowEnd.Should().Be(29);
        p.BoxThisLap.Should().BeFalse();
    }

    [Fact]
    public void Stretch_the_stint()
    {
        // 61,4 L, média 2,84 → 2,67 L/v (−0,17) para fazer +2 voltas.
        var p = Plan(Racing);
        p.Stretch.Should().BeApproximately(2.67, 0.005);
        (2.84 - p.Stretch).Should().BeApproximately(0.17, 0.005);
        p.StretchStatus.Should().Be(StretchStatus.Ok);
    }

    [Fact]
    public void Stretch_out_of_reach_with_a_nearly_empty_tank()
    {
        // 3 L: +2 voltas exigiria 1,0 L/v, muito abaixo de 2,84.
        Plan(Racing with { FuelLiters = 3 }).StretchStatus.Should().Be(StretchStatus.OutOfReach);
    }

    [Fact]
    public void Several_stops_fill_the_tank()
    {
        // 90 voltas a partir da volta 1 com 50 L: ~208 L a mais → 3 paradas; a próxima é encher o tanque.
        var p = Plan(Racing with { Lap = 1, LapPct = 0, FuelLiters = 50 });
        p.Stops.Should().Be(3);
        p.MultiStop.Should().BeTrue();
        p.NextAdd.Should().BeLessThanOrEqualTo(100).And.BeGreaterThan(90);
    }

    [Fact]
    public void Tank_does_not_reach_the_window()
    {
        // 44 L na volta 41: 1 parada, janela a partir da 56, mas o tanque só dá até a 55 → pare o quanto antes.
        var p = Plan(Racing with { FuelLiters = 44 });
        p.Stops.Should().Be(1);
        p.WindowStart.Should().Be(56);
        p.WindowEnd.Should().Be(55);
        p.StopAsap.Should().BeTrue();
    }

    [Fact]
    public void Without_average_there_is_no_plan()
    {
        FuelCalculator.Compute(Racing with { AvgPerLap = 0 }).Should().BeNull();
    }
}

public class PitStopModelTests
{
    private static readonly PitLossParams Defaults = new();

    [Fact]
    public void Pit_loss_sequential_and_simultaneous()
    {
        // add 82,3, pit lane 18, vazão 4, pneus 8 → sequencial ~47 s, simultâneo ~39 s.
        PitStopModel.Loss(82.3, true, Defaults).Should().BeApproximately(46.6, 0.05);
        PitStopModel.Loss(82.3, true, Defaults with { Mode = PitServiceMode.Simultaneous }).Should().BeApproximately(38.6, 0.05);
        PitStopModel.Loss(82.3, false, Defaults).Should().BeApproximately(38.6, 0.05);
    }

    private static readonly (int, double)[] Rivals =
        [(1, 0), (2, 1.902), (3, 5.33), (4, 8.019), (5, 11.204), (6, 13.381), (7, 19.77), (8, 55.115)];

    [Fact]
    public void Position_after_the_stop()
    {
        // Gap 12,46 em P6: ~47 s → P9 (−3); ~39 s → P8 (−2).
        var withTires = PitStopModel.Project(12.46, 6, Rivals, PitStopModel.Loss(82.3, true, Defaults));
        withTires.Position.Should().Be(9);
        withTires.Delta.Should().Be(3);
        withTires.CarAhead!.Value.CarIdx.Should().Be(8);

        var noTires = PitStopModel.Project(12.46, 6, Rivals, PitStopModel.Loss(82.3, false, Defaults));
        noTires.Position.Should().Be(8);
        noTires.Delta.Should().Be(2);
        noTires.CarBehind!.Value.CarIdx.Should().Be(8);
        noTires.CarBehind!.Value.Gap.Should().BeApproximately(55.115 - (12.46 + 38.575), 1e-6);
    }

    [Fact]
    public void Lapped_cars_stay_behind()
    {
        var p = PitStopModel.Project(0, 1, [(2, 3.0), (3, double.PositiveInfinity)], 30);
        p.Position.Should().Be(2);
        p.CarBehind.Should().BeNull();
    }
}

public class FuelStrategyTests
{
    private static readonly FuelInputs Racing = new(61.4, 2.84, 41, 0.4, 90, 1, 100);
    private static readonly FuelInputs Tight = Racing with { TotalLaps = 30, Lap = 12, FuelLiters = 51.0 };

    [Fact]
    public void Saving_avoids_the_stop_at_the_limit()
    {
        // No limite, X = 0,15 → compensa, ganho ~22 s.
        var plan = FuelCalculator.Compute(Tight)!;
        var save = FuelStrategy.Save(0.15, Tight, plan, new PitLossParams());
        save.AvoidsStop.Should().BeTrue();
        save.Worth.Should().BeTrue();
        save.GainSec.Should().BeApproximately(22, 0.5);
    }

    [Fact]
    public void Saving_is_not_worth_it_mid_race()
    {
        // Na corrida, X = 0,15 → 3,0 L a menos · −0,75 s no pit · custo ~6 s.
        var plan = FuelCalculator.Compute(Racing)!;
        var save = FuelStrategy.Save(0.15, Racing, plan, new PitLossParams());
        save.AvoidsStop.Should().BeFalse();
        save.LitersSaved.Should().BeApproximately(3.0, 1e-9);
        save.PitTimeSaved.Should().BeApproximately(0.75, 1e-9);
        save.TrackCostSec.Should().BeApproximately(6.0, 1e-9);
        save.Worth.Should().BeFalse();
    }

    [Fact]
    public void Early_and_late_stops()
    {
        var plan = FuelCalculator.Compute(Racing)!;
        var early = FuelStrategy.StopAt(plan.WindowStart, Racing, new PitLossParams());
        var late = FuelStrategy.StopAt(plan.WindowEnd, Racing, new PitLossParams());

        early.Lap.Should().Be(56);
        early.FinalStintLaps.Should().Be(34);
        late.Lap.Should().Be(61);
        late.FinalStintLaps.Should().Be(29);
        late.TankAtStop.Should().BeLessThan(early.TankAtStop);
        early.Add.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Planner_example()
    {
        // 90 voltas, 2,81 L/v, margem 1, tanque 100 → 2 paradas, largar com 85,2 L.
        var plan = FuelStrategy.Plan(90, 2.81, 1, 100);
        plan.Need.Should().BeApproximately(255.7, 0.05);
        plan.Stops.Should().Be(2);
        plan.StartFuel.Should().BeApproximately(85.2, 0.05);
    }

    [Fact]
    public void Planner_short_race_starts_with_what_it_needs()
    {
        var plan = FuelStrategy.Plan(20, 2.8, 1, 100);
        plan.Stops.Should().Be(0);
        plan.StartFuel.Should().BeApproximately(58.8, 1e-9);
    }
}

public class LapsRemainingTests
{
    [Fact]
    public void Leader_finishes_the_lap_in_which_time_runs_out()
    {
        // Líder em 20,5 voltas, ritmo 100 s, 600 s restantes: 50 s para fechar a volta + 6 voltas = 6,5.
        LapsRemaining.Timed(600, 100, 20.5, 20.5).Should().BeApproximately(6.5, 1e-9);
    }

    [Fact]
    public void Lapped_car_finishes_after_the_leader()
    {
        // Você 1,2 volta atrás (19,3): o líder recebe a bandeirada em 27,0; você está em 25,8 e cruza em 26.
        LapsRemaining.Timed(600, 100, 20.5, 19.3).Should().BeApproximately(6.7, 1e-9);
    }

    [Fact]
    public void Same_lap_but_behind_crosses_after_the_leader()
    {
        LapsRemaining.Timed(600, 100, 20.5, 20.3).Should().BeApproximately(6.7, 1e-9);
    }

    [Fact]
    public void Time_expired_finishes_the_current_lap()
    {
        LapsRemaining.Timed(0, 100, 20.5, 20.5).Should().BeApproximately(0.5, 1e-9);
    }

    [Fact]
    public void Equivalent_total_laps_for_the_fuel_plan()
    {
        LapsRemaining.TotalLapsEquivalent(41, 0.4, 49.6).Should().BeApproximately(90, 1e-9);
    }
}
