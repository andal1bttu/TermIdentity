using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace TermIdentity.App;

/// <summary>Borderless, transparent, click-through window that shows one (possibly animated) sticker.</summary>
public sealed class StickerWindow : Window
{
    readonly Image _image = new() { Stretch = Stretch.Uniform };
    readonly DispatcherTimer _timer = new();
    List<Frame> _frames = [];
    int _index;

    public StickerWindow()
    {
        SystemDecorations = SystemDecorations.None;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        CanResize = false;
        Focusable = false;
        IsHitTestVisible = false;
        Width = Height = 96;
        Content = _image;
        _timer.Tick += (_, _) => Next();
    }

    public void SetFrames(List<Frame> frames, double opacity)
    {
        _frames = frames;
        _index = 0;
        Opacity = opacity;
        _image.Source = frames.Count > 0 ? frames[0].Bitmap : null;
        _timer.Stop();
        if (frames.Count > 1 && IsVisible) Schedule();
    }

    public void SetShown(bool shown)
    {
        if (shown == IsVisible) return;
        if (shown) { Show(); if (_frames.Count > 1) Schedule(); }
        else { _timer.Stop(); Hide(); }
    }

    void Next()
    {
        _timer.Stop();
        if (_frames.Count < 2) return;
        _index = (_index + 1) % _frames.Count;
        _image.Source = _frames[_index].Bitmap;
        Schedule();
    }

    void Schedule()
    {
        _timer.Interval = TimeSpan.FromMilliseconds(Math.Max(20, _frames[_index].DurationMs));
        _timer.Start();
    }

    protected override void OnClosed(EventArgs e) { _timer.Stop(); base.OnClosed(e); }
}
