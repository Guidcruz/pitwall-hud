using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace PitWall.App.Pages.Config;

/// <summary>
/// Segurar e arrastar uma linha de ordem (colunas, informações) para o lugar de outra. Ligado no
/// <c>OrderRowTemplate</c>: <c>cfg:DragReorder.IsEnabled="True"</c> na borda da linha, cujo DataContext é o
/// <see cref="OrderRow"/>. Clicar nas setas ou nas pílulas não começa um arraste.
/// </summary>
public static class DragReorder
{
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(DragReorder), new PropertyMetadata(false, OnIsEnabledChanged));

    /// <summary>Verdadeiro enquanto outra linha está sendo arrastada por cima desta (o modelo destaca a borda).</summary>
    public static readonly DependencyProperty IsDropTargetProperty = DependencyProperty.RegisterAttached(
        "IsDropTarget", typeof(bool), typeof(DragReorder), new PropertyMetadata(false));

    /// <summary>Verdadeiro na linha que está sendo arrastada (o modelo a deixa esmaecida).</summary>
    public static readonly DependencyProperty IsDraggingProperty = DependencyProperty.RegisterAttached(
        "IsDragging", typeof(bool), typeof(DragReorder), new PropertyMetadata(false));

    private static readonly DependencyProperty StartProperty = DependencyProperty.RegisterAttached(
        "Start", typeof(Point?), typeof(DragReorder), new PropertyMetadata(null));

    public static bool GetIsEnabled(DependencyObject d) => (bool)d.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject d, bool value) => d.SetValue(IsEnabledProperty, value);

    public static bool GetIsDropTarget(DependencyObject d) => (bool)d.GetValue(IsDropTargetProperty);

    public static void SetIsDropTarget(DependencyObject d, bool value) => d.SetValue(IsDropTargetProperty, value);

    public static bool GetIsDragging(DependencyObject d) => (bool)d.GetValue(IsDraggingProperty);

    public static void SetIsDragging(DependencyObject d, bool value) => d.SetValue(IsDraggingProperty, value);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element)
            return;
        if ((bool)e.NewValue)
        {
            element.AllowDrop = true;
            element.PreviewMouseLeftButtonDown += OnMouseDown;
            element.PreviewMouseMove += OnMouseMove;
            element.PreviewMouseLeftButtonUp += OnMouseUp;
            element.DragEnter += OnDragOver;
            element.DragOver += OnDragOver;
            element.DragLeave += OnDragLeave;
            element.Drop += OnDrop;
        }
        else
        {
            element.AllowDrop = false;
            element.PreviewMouseLeftButtonDown -= OnMouseDown;
            element.PreviewMouseMove -= OnMouseMove;
            element.PreviewMouseLeftButtonUp -= OnMouseUp;
            element.DragEnter -= OnDragOver;
            element.DragOver -= OnDragOver;
            element.DragLeave -= OnDragLeave;
            element.Drop -= OnDrop;
        }
    }

    private static void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        var element = (FrameworkElement)sender;
        // Setas e pílulas continuam sendo cliques.
        if (IsInsideButton(e.OriginalSource as DependencyObject, element))
            return;
        element.SetValue(StartProperty, e.GetPosition(element));
    }

    private static void OnMouseUp(object sender, MouseButtonEventArgs e) => ((DependencyObject)sender).ClearValue(StartProperty);

    private static void OnMouseMove(object sender, MouseEventArgs e)
    {
        var element = (FrameworkElement)sender;
        if (element.GetValue(StartProperty) is not Point start || e.LeftButton != MouseButtonState.Pressed
            || element.DataContext is not OrderRow row)
            return;
        var delta = e.GetPosition(element) - start;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
            return;
        element.ClearValue(StartProperty);
        SetIsDragging(element, true);
        try
        {
            DragDrop.DoDragDrop(element, new DataObject(typeof(OrderRow), row), DragDropEffects.Move);
        }
        finally
        {
            SetIsDragging(element, false);
        }
    }

    private static void OnDragOver(object sender, DragEventArgs e)
    {
        var element = (FrameworkElement)sender;
        var ok = e.Data.GetData(typeof(OrderRow)) is OrderRow source && element.DataContext is OrderRow target
                 && target.CanDrop(source);
        e.Effects = ok ? DragDropEffects.Move : DragDropEffects.None;
        SetIsDropTarget(element, ok);
        e.Handled = true;
    }

    private static void OnDragLeave(object sender, DragEventArgs e) => SetIsDropTarget((DependencyObject)sender, false);

    private static void OnDrop(object sender, DragEventArgs e)
    {
        var element = (FrameworkElement)sender;
        SetIsDropTarget(element, false);
        if (e.Data.GetData(typeof(OrderRow)) is OrderRow source && element.DataContext is OrderRow target)
            target.Drop(source);
        e.Handled = true;
    }

    private static bool IsInsideButton(DependencyObject? node, DependencyObject stop)
    {
        while (node is not null && !ReferenceEquals(node, stop))
        {
            if (node is ButtonBase)
                return true;
            node = node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);
        }
        return false;
    }
}
