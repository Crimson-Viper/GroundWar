using System.Diagnostics;
using Godot;

namespace GroundWar.Game;

/// <summary>
/// F3: a small readout of where each frame's time goes (docs/systems/performance.md, "In the game"). Averaged over
/// the last second: frames per second; milliseconds per frame running the battle (and how many 0.1 s steps a frame
/// ran), updating the soldiers and tanks, smoke/comms/map table/sound, and the HUD; the renderer's own CPU and GPU time;
/// draw calls. "Can't keep up" counts frames where the battle fell behind the chosen speed and was slowed down. It only
/// reads clocks: it never touches the battle.
/// </summary>
public sealed class FrameMeter
{
    private CanvasLayer? _layer;
    private Label? _label;
    private Viewport? _viewport;
    private double _sim, _soldiers, _effects, _hud, _span;
    private int _frames, _steps;
    public int Behind { get; set; }

    public void Toggle(Node owner)
    {
        if (_layer == null)
        {
            _layer = new CanvasLayer { Layer = 100 };
            _label = new Label { Position = new Vector2(10, 120) };
            _label.AddThemeFontSizeOverride("font_size", 13);
            _label.AddThemeColorOverride("font_outline_color", Colors.Black);
            _label.AddThemeConstantOverride("outline_size", 4);
            _label.Text = "frame meter: measuring...";
            _layer.AddChild(_label);
            owner.AddChild(_layer);
            _viewport = owner.GetViewport();
            RenderingServer.ViewportSetMeasureRenderTime(_viewport.GetViewportRid(), true);
            return;
        }
        _layer.Visible = !_layer.Visible;
        RenderingServer.ViewportSetMeasureRenderTime(_viewport!.GetViewportRid(), _layer.Visible);
    }

    private static double Ms(long a, long b) => (b - a) * 1000.0 / Stopwatch.Frequency;

    public void Add(double delta, int steps, long frameStart, long simEnd, long drawStart, long effectsStart, long hudStart, long hudEnd)
    {
        if (_layer is not { Visible: true }) return;
        _sim += Ms(frameStart, simEnd);
        _soldiers += Ms(drawStart, effectsStart);
        _effects += Ms(effectsStart, hudStart);
        _hud += Ms(hudStart, hudEnd);
        _steps += steps;
        _frames++;
        _span += delta;
        if (_span < 1.0) return;
        var rid = _viewport!.GetViewportRid();
        double renderCpu = RenderingServer.ViewportGetMeasuredRenderTimeCpu(rid) + RenderingServer.GetFrameSetupTimeCpu();
        double renderGpu = RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid);
        double n = _frames;
        _label!.Text =
            $"{n / _span:0} fps   ({1000.0 * _span / n:0.0} ms a frame)\n" +
            $"battle   {_sim / n,6:0.0} ms   ({_steps / n:0.0} steps a frame)\n" +
            $"soldiers {_soldiers / n,6:0.0} ms\n" +
            $"effects  {_effects / n,6:0.0} ms   (smoke, comms, map table, sound, battle cam)\n" +
            $"HUD      {_hud / n,6:0.0} ms\n" +
            $"render   {renderCpu,6:0.0} ms CPU, {renderGpu:0.0} ms GPU, " +
            $"{Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame):0} draw calls\n" +
            $"can't keep up: {Behind} frames";
        _sim = _soldiers = _effects = _hud = _span = 0;
        _frames = _steps = 0;
        Behind = 0;
    }
}
