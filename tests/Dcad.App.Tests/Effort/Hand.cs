// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Dcad.Canvas.Avalonia;
using Dcad.Core;

namespace Dcad.App.Tests.Effort;

/// <summary>
/// A hand on the app's own window (CR-55): it presses only what is on the screen, with the mouse and the keyboard, and counts what it
/// did. One operation = one click, one drag, one key, or one text typed in a field. A dialog that opens, another ribbon tab and another
/// document tab are counted beside them: each takes the eye off the drawing.
/// </summary>
internal sealed class Hand(WholeAppRun app)
{
    private Window? _on;
    private string? _ribbon;
    private string? _document;
    private Point _pressedAt;

    public int Operations { get; private set; }

    public int Switches { get; private set; }

    /// <summary>What was done, a line each, for a person to read.</summary>
    public List<string> Log { get; } = [];

    private Window On => _on ?? app.Window;

    /// <summary>Every text on the screen, to find out what a person reads there.</summary>
    public string Texts() => string.Join(" | ", On.GetVisualDescendants().OfType<TextBlock>().Where(InSight).Select(t => t.Text).Where(t => !string.IsNullOrWhiteSpace(t)));

    public string Summary => string.Create(CultureInfo.InvariantCulture, $"{Operations} operations, {Switches} switches");

    /// <summary>The next dialog is worked by <paramref name="work"/>; that it opens is a switch.</summary>
    public void InNextDialog(Action work) => app.Answers.Enqueue(dialog =>
    {
        Switched("dialog " + dialog.GetType().Name);
        _on = dialog;
        try
        {
            WholeAppRun.Settle();
            work();
        }
        finally
        {
            _on = null;
        }

        return Task.CompletedTask;
    });

    /// <summary>Clicks the control that shows <paramref name="caption"/>; what is not on the screen cannot be pressed.</summary>
    public void Press(string caption, int clicks = 1) => Click(Shown(caption), caption, clicks);

    /// <summary>As <see cref="Press(string, int)"/>, where the same words stand in two places.</summary>
    public void PressIn(string caption, Rect place) => Click(
        Pressable().First(c => Says(c, caption) && place.Contains(Place(c).Center)), caption);

    /// <summary>Clicks a text that is no button of its own (a row of a navigator).</summary>
    public void PressText(string text) => Click(
        On.GetVisualDescendants().OfType<TextBlock>().First(t => InSight(t) && t.Text == text), text);

    public void Press<T>(Func<T, bool> which, string said, int clicks = 1)
        where T : Control =>
        Click(On.GetVisualDescendants().OfType<T>().First(c => InSight(c) && which(c)), said, clicks);

    /// <summary>Clicks the field captioned <paramref name="caption"/> and types; Enter when the field waits for it.</summary>
    public void Fill(string caption, string text, bool enter = false)
    {
        Click(Field(caption), caption);
        Type(text, enter);
    }

    /// <summary>Types into what has the focus: one operation, whatever its length.</summary>
    public void Type(string text, bool enter = false)
    {
        if (TopLevel.GetTopLevel(On)!.FocusManager!.GetFocusedElement() is TextBox box)
        {
            box.SelectAll();
        }

        Done($"type \"{text}\"");
        On.KeyTextInput(text);
        WholeAppRun.Settle();
        if (enter)
        {
            Key(Avalonia.Input.Key.Enter);
        }
    }

    /// <summary>Opens the drop-down captioned <paramref name="caption"/> and takes the item <paramref name="which"/> says.</summary>
    public void Choose(string caption, Func<object, bool> which)
    {
        var combo = Assert.IsAssignableFrom<ComboBox>(Field(caption, c => c is ComboBox));
        Click(combo, caption);
        var at = combo.Items.ToList().FindIndex(i => i is not null && which(i));
        Assert.True(at >= 0, $"{caption} does not offer it: {string.Join(", ", combo.Items)}");
        combo.ScrollIntoView(at);
        WholeAppRun.Settle();
        Click(combo.ContainerFromIndex(at)!, $"{caption} = {combo.Items[at]}");
    }

    public void Key(Key key, KeyModifiers modifiers = KeyModifiers.None)
    {
        Done($"key {(modifiers == KeyModifiers.None ? string.Empty : modifiers + "+")}{key}");
        var raw = (RawInputModifiers)modifiers;
        var on = On; // a key may close the dialog it is pressed in
        on.KeyPress(key, raw, PhysicalKey.None, key is >= Avalonia.Input.Key.A and <= Avalonia.Input.Key.Z ? key.ToString().ToLowerInvariant() : null);
        if (on.IsVisible && modifiers == KeyModifiers.None && key is >= Avalonia.Input.Key.A and <= Avalonia.Input.Key.Z)
        {
            on.KeyTextInput(key.ToString().ToLowerInvariant());
        }

        if (on.IsVisible)
        {
            on.KeyRelease(key, raw, PhysicalKey.None, null);
        }

        WholeAppRun.Settle();
    }

    /// <summary>A click on the open page, at a place in millimetres.</summary>
    public void ClickPage(double x, double y, int clicks = 1, KeyModifiers modifiers = KeyModifiers.None)
    {
        Done(string.Create(CultureInfo.InvariantCulture, $"click page {x:0.#},{y:0.#}{(clicks > 1 ? " twice" : string.Empty)}"));
        Mouse(app.Window, OnPage(x, y), clicks, (RawInputModifiers)modifiers);
    }

    public void DragPage(Point2 from, Point2 to)
    {
        Done(string.Create(CultureInfo.InvariantCulture, $"drag page {from.X:0.#},{from.Y:0.#} to {to.X:0.#},{to.Y:0.#}"));
        Drag(app.Window, OnPage(from.X, from.Y), OnPage(to.X, to.Y));
    }

    public bool Sees(string caption) => Find(caption) is not null;

    private Point OnPage(double x, double y)
    {
        var canvas = app.Window.GetVisualDescendants().OfType<CadCanvasControl>().Single(InSight);
        var at = canvas.Viewport.WorldToScreen(new Point2(x, y));
        Assert.True(at.X >= 0 && at.Y >= 0 && at.X <= canvas.Bounds.Width && at.Y <= canvas.Bounds.Height, $"{x},{y} is not on the screen");
        return canvas.TranslatePoint(new Point(at.X, at.Y), app.Window)!.Value;
    }

    private Control Shown(string caption) => Find(caption)
        ?? throw new InvalidOperationException($"\"{caption}\" is not on the screen. There is: {string.Join(" | ", On.GetVisualDescendants().OfType<TextBlock>().Where(InSight).Select(t => t.Text).Where(t => !string.IsNullOrWhiteSpace(t)).Distinct())}");

    private IEnumerable<Control> Pressable() => On.GetVisualDescendants().OfType<Control>()
        .Where(c => c is Button or ListBoxItem or TreeViewItem or TabItem or CheckBox && InSight(c) && c.IsEffectivelyEnabled);

    private Control? Find(string caption) => Pressable()
        .Where(c => Says(c, caption))
        .OrderBy(c => c.Bounds.Width * c.Bounds.Height)
        .FirstOrDefault();

    private static bool Says(Control control, string caption) =>
        control.GetVisualDescendants().OfType<TextBlock>().Any(t => t.IsEffectivelyVisible && string.Equals(t.Text?.Trim(), caption, StringComparison.Ordinal))
        || (ToolTip.GetTip(control) as string)?.StartsWith(caption, StringComparison.Ordinal) == true;

    /// <summary>The field to the right of a caption, or under it - as a person reads a form.</summary>
    private Control Field(string caption, Func<Control, bool>? kind = null)
    {
        var captions = On.GetVisualDescendants().OfType<TextBlock>().Where(t => InSight(t) && string.Equals(t.Text?.Trim(), caption, StringComparison.Ordinal)).ToList();
        Assert.True(captions.Count > 0, $"no field \"{caption}\" is on the screen. There is: {string.Join(" | ", On.GetVisualDescendants().OfType<TextBlock>().Where(InSight).Select(t => t.Text).Distinct())}");
        var fields = On.GetVisualDescendants().OfType<Control>().Where(c => c is TextBox or ComboBox && (kind?.Invoke(c) ?? true) && InSight(c) && (c is ComboBox || c.FindAncestorOfType<ComboBox>() is null)).ToList();
        return captions.SelectMany(t => fields.Select(f => (Field: f, Way: Way(Place(t), Place(f))))).Where(x => x.Way < 1000).OrderBy(x => x.Way).Select(x => x.Field).FirstOrDefault()
            ?? throw new InvalidOperationException($"\"{caption}\" has no field");

        static double Way(Rect t, Rect f) =>
            f.Center.Y > t.Top - 12 && f.Center.Y < t.Bottom + 12 && f.Left >= t.Left ? f.Left - t.Right + 1
            : f.Top >= t.Bottom - 2 && f.Left <= t.Right && f.Right >= t.Left ? f.Top - t.Bottom + 200
            : 1000;
    }

    private Rect Place(Control control) => new(control.TranslatePoint(default, On) ?? default, control.Bounds.Size);

    private static bool InSight(Control control)
    {
        if (!control.IsEffectivelyVisible || control.Bounds.Width <= 0 || TopLevel.GetTopLevel(control) is not { } top)
        {
            return false;
        }

        var middle = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), top);
        return middle is { } m && new Rect(top.ClientSize).Contains(m)
            && control.GetVisualAncestors().OfType<ScrollContentPresenter>().All(s => new Rect(s.Bounds.Size).Contains(top.TranslatePoint(m, s) ?? default));
    }

    private void Click(Control control, string said, int clicks = 1)
    {
        var top = TopLevel.GetTopLevel(control)!;
        var at = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), top)!.Value;
        Assert.True(control.IsEffectivelyEnabled, $"\"{said}\" is grey");
        Done((clicks > 1 ? "double-click " : "click ") + said);
        Mouse(top, at, clicks);
    }

    private static void Mouse(TopLevel top, Point at, int clicks = 1, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        top.MouseMove(at, modifiers);
        WholeAppRun.Settle();
        for (var i = 0; i < clicks; i++)
        {
            top.MouseDown(at, MouseButton.Left, modifiers);
            top.MouseUp(at, MouseButton.Left, modifiers);
        }

        WholeAppRun.Settle();
    }

    private void Drag(TopLevel top, Point from, Point to)
    {
        if (from == _pressedAt)
        {
            Thread.Sleep(600); // a person's second press on the same place comes later than a double click
        }

        _pressedAt = from;
        top.MouseMove(from);
        top.MouseDown(from, MouseButton.Left);
        for (var i = 1; i <= 4; i++)
        {
            top.MouseMove(from + ((to - from) * i / 4), RawInputModifiers.LeftMouseButton);
        }

        top.MouseUp(to, MouseButton.Left);
        WholeAppRun.Settle();
    }

    private void Done(string what)
    {
        See();
        Operations++;
        Log.Add($"{Operations,3} {what}");
    }

    /// <summary>Whether another ribbon tab or document came to the front since the last operation, by the hand or by itself.</summary>
    public void See()
    {
        if (app.Shell.Ribbon.SelectedTab is { } tab && tab.Label != _ribbon)
        {
            if (_ribbon is not null)
            {
                Switched("ribbon tab " + tab.Label);
            }

            _ribbon = tab.Label;
        }

        if (app.Shell.Host.ActiveDocument?.ToString() is { } document && document != _document)
        {
            if (_document is not null)
            {
                Switched("document " + document);
            }

            _document = document;
        }
    }

    private void Switched(string to)
    {
        Switches++;
        Log.Add($"    -> {to}");
    }
}
