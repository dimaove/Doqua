using Doqua.GUI;

namespace Doqua.Controls;

/// <summary>
/// Horizontal slider: a thumb on a track selects an integer <see cref="Value"/> between <see cref="Min"/> (left) and
/// <see cref="Max"/> (right). The user drags the thumb, or presses anywhere on the track to move it there; the keys
/// Left / Right and Up / Down and the mouse wheel change the value by <see cref="Step"/>, PageUp / PageDown by
/// <see cref="LargeChange"/>, and Home / End select the ends of the range. Drawn by <see cref="Style.Current"/>.
/// </summary>
public class Slider : Control
{
    private const int ThumbWidth = 11;
    private const int ThumbHeight = 21;
    private const int TrackHeight = 4;

    private int _value;
    private int _min;
    private int _max = 100;
    private int _step = 1;
    private int _largeChange = 10;
    private int _grabOffset; // From the left edge of the thumb to the pointer while dragging.

    /// <summary>Creates a slider with the range 0 to 100, 160 pixels wide.</summary>
    public Slider()
    {
        Focusable = true;
        Width = 160;
        Height = ThumbHeight + 4;
    }

    /// <summary>
    /// Raised after <see cref="Value"/> changes, by the user or from code; while the thumb is dragged, for every new value.
    /// </summary>
    public event EventHandler? ValueChanged;

    /// <summary>The selected value; setting it clamps it into [<see cref="Min"/>, <see cref="Max"/>].</summary>
    public int Value
    {
        get => _value;
        set
        {
            value = Math.Clamp(value, _min, _max);
            if (value == _value)
                return;
            _value = value;
            Invalidate();
            OnValueChanged(EventArgs.Empty);
        }
    }

    /// <summary>Value at the left end (default 0). Raising it above <see cref="Max"/> raises Max too.</summary>
    public int Min
    {
        get => _min;
        set
        {
            _min = value;
            if (_max < value)
                _max = value;
            Value = _value; // Clamp.
            Invalidate();
        }
    }

    /// <summary>Value at the right end (default 100). Lowering it below <see cref="Min"/> lowers Min too.</summary>
    public int Max
    {
        get => _max;
        set
        {
            _max = value;
            if (_min > value)
                _min = value;
            Value = _value;
            Invalidate();
        }
    }

    /// <summary>
    /// How much the arrow keys and the wheel change the value (default 1). With the mouse, the user selects
    /// <see cref="Min"/> plus a multiple of it, or <see cref="Max"/>.
    /// </summary>
    public int Step
    {
        get => _step;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _step = value;
        }
    }

    /// <summary>How much PageUp and PageDown change the value (default 10).</summary>
    public int LargeChange
    {
        get => _largeChange;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _largeChange = value;
        }
    }

    /// <summary>True while the user drags the thumb.</summary>
    public bool IsDragging { get; private set; }

    protected virtual void OnValueChanged(EventArgs e) => ValueChanged?.Invoke(this, e);

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButton.Left)
            return;
        var thumb = ThumbBounds;
        var onThumb = e.X >= thumb.X && e.X < thumb.Right;
        _grabOffset = onThumb ? e.X - thumb.X : ThumbWidth / 2;
        IsDragging = true;
        if (!onThumb)
            DragTo(e.X);
        Invalidate();
    }

    protected override void OnMouseMove(MouseMoveEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsDragging && IsEffectivelyEnabled)
            DragTo(e.X);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButton.Left || !IsDragging)
            return;
        IsDragging = false;
        Invalidate();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (e.Handled)
            return;
        e.Handled = true;
        ChangeBy((long)e.Delta * _step);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.Modifiers != KeyModifiers.None)
            return;
        switch (e.Key)
        {
            case Key.Left or Key.Down:
                ChangeBy(-_step);
                break;
            case Key.Right or Key.Up:
                ChangeBy(_step);
                break;
            case Key.PageDown:
                ChangeBy(-_largeChange);
                break;
            case Key.PageUp:
                ChangeBy(_largeChange);
                break;
            case Key.Home:
                Value = _min;
                break;
            case Key.End:
                Value = _max;
                break;
            default:
                return;
        }
        e.Handled = true;
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        Invalidate();
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    /// <summary>Draws the slider with <see cref="Style.DrawSlider"/>.</summary>
    protected override void OnRender(DrawingContext dc)
    {
        var state = PartState.Normal;
        if (!IsEffectivelyEnabled)
            state = PartState.Disabled;
        else if (IsDragging)
            state = PartState.Pressed;
        else if (IsMouseOver)
            state = PartState.Hot;
        if (Focused)
            state |= PartState.Focused;
        // The track ends below the middle of the thumb at Min and Max.
        var track = new Rect(ThumbWidth / 2, (Height - TrackHeight) / 2, Math.Max(0, Width - ThumbWidth + 1), TrackHeight);
        Style.Current.DrawSlider(dc, new Rect(0, 0, Width, Height), track, ThumbBounds, state);
    }

    /// <summary>How far the thumb can move, in pixels.</summary>
    private int Room => Math.Max(0, Width - ThumbWidth);

    private Rect ThumbBounds
    {
        get
        {
            var range = (long)_max - _min;
            var x = range == 0 ? 0 : (int)(((long)_value - _min) * Room / range);
            return new Rect(x, (Height - ThumbHeight) / 2, ThumbWidth, ThumbHeight);
        }
    }

    /// <summary>Selects the value nearest to the pointer.</summary>
    private void DragTo(int pointerX)
    {
        var room = Room;
        if (room == 0)
            return;
        var x = Math.Clamp(pointerX - _grabOffset, 0, room);
        var range = (long)_max - _min;
        if (x == room)
        {
            Value = _max; // Also if it is not a whole number of steps from Min.
            return;
        }
        var steps = Math.Round((double)x * range / room / _step);
        Value = (int)Math.Min(_min + (long)steps * _step, _max);
    }

    private void ChangeBy(long amount) => Value = (int)Math.Clamp(_value + amount, _min, _max);
}
