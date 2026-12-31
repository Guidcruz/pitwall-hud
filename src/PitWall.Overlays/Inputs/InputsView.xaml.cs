using System.Diagnostics;
using System.Windows.Controls;
using System.Windows.Media;
using PitWall.Core.Abstractions;
using PitWall.Overlays.Hosting;
using PitWall.Settings;

namespace PitWall.Overlays.Inputs;

/// <summary>Uma parte do Inputs separado (docs/04 §4).</summary>
public enum InputsPart { Trace, Pedals, Wheel }

/// <summary>Atualiza a cada quadro da tela (CompositionTarget.Rendering), limitado a 30 ou 60 Hz.</summary>
public partial class InputsView : UserControl, IOverlayContent
{
    private readonly InputsViewModel _viewModel;
    private readonly Func<PerformanceSettings> _performance;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double _lastFrame = double.NegativeInfinity;
    private bool _active;
    private readonly Action _render;
    private readonly RpmBarPresenter _rpm = new();

    /// <param name="part">Uma parte do Inputs separado (a janela só com aquele bloco); nulo = o overlay inteiro.</param>
    public InputsView(ITelemetrySource telemetry, Func<InputsSettings> settings, Func<UnitSettings> units,
        Func<PerformanceSettings> performance, InputsPart? part = null)
    {
        InitializeComponent();
        _viewModel = new InputsViewModel(telemetry, settings, units, part);
        // Sozinho na janela, o bloco não precisa do espaço que o separava do próximo.
        if (part is not null)
            TracePanel.Margin = BarsPanel.Margin = new System.Windows.Thickness(0);
        _performance = performance;
        DataContext = _viewModel;
        _render = Render;
    }

    public void SetActive(bool active)
    {
        if (active == _active)
            return;
        _active = active;
        if (active)
            CompositionTarget.Rendering += OnRendering;
        else
            CompositionTarget.Rendering -= OnRendering;
    }

    // Um erro aqui não derruba os outros overlays: o guarda registra e mostra "—" (docs/11).
    private void OnRendering(object? sender, EventArgs e) => OverlayGuard.Run(this, OverlayIds.Inputs, _render);

    private void Render()
    {
        var s = _viewModel.Settings;
        var now = _clock.Elapsed.TotalSeconds;
        // Pequena folga para não perder quadros num monitor de 60 Hz.
        if (now - _lastFrame < 1.0 / Math.Clamp(_performance().InputsHz(s.RefreshHz), 10, 60) - 0.004)
            return;
        _lastFrame = now;
        if (!_viewModel.Update())
            return;
        if (_viewModel.ShowRpmBar)
            ShowRpm();
        TraceGraph.Configure(_viewModel.History, Math.Clamp(s.TraceSeconds, 1, 10), InputsViewModel.LineWidth(s.Line),
            s.Items.Throttle, s.Items.Brake, s.Items.Clutch);
        if (_viewModel.ShowTrace)
            TraceGraph.InvalidateVisual();
    }

    /// <summary>Largura e cor da barra de RPM, só quando mudam, com os valores prontos do <see cref="RpmBarPresenter"/>.</summary>
    private void ShowRpm()
    {
        if (_rpm.NextWidth(_viewModel.RpmFraction) is { } width)
            RpmScale.SetValue(ScaleTransform.ScaleXProperty, width);
        if (_rpm.NextBrush(_viewModel.ShiftLight, _viewModel.RpmLit) is { } brush)
            RpmFill.Background = brush;
    }
}
