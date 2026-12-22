using System.Collections.ObjectModel;
using Doqua.GUI;

namespace Doqua.Controls;

/// <summary>
/// Hierarchy of <see cref="TreeNode"/>s with expand boxes, lines (if the style draws them), optional icons
/// (<see cref="TreeNode.Icon"/>) and a highlighted selection, drawn by <see cref="Style.Current"/>. Click a node to select it, its box (or double-click it) to expand or collapse it.
/// Keys: Up / Down / Home / End / PageUp / PageDown move the selection; Right expands (then goes to the first
/// child); Left collapses (then goes to the parent); Enter toggles. Scroll bars appear when needed. A right click selects
/// the node, too; <see cref="ContextMenuOpening"/> can supply a menu for it.
/// </summary>
public class TreeView : Control
{
    private const int EdgeSize = 2;
    private const int Indent = 19;
    private const int BoxSize = 9;
    private const int TextGap = 3;
    private const int IconGap = 4; // Between the icon and the text.
    private const int WheelRows = 3;

    private readonly ClassicScrollBar _verticalBar;
    private readonly ClassicScrollBar _horizontalBar;
    private TreeNode? _selectedNode;
    private int _scrollX;
    private int _scrollY;
    private Font? _font;
    private Color? _color;
    private Color? _disabledColor;
    private Color? _background;
    private Color? _lineColor;
    private Color? _selectionBackground;
    private Color? _selectionColor;
    private Color? _inactiveSelectionBackground;
    private (int X, int Y)? _lastRightPress; // Where the context menu is about to open; null when the keyboard opens it.

    /// <summary>Creates an empty tree view, 200 x 240 pixels.</summary>
    public TreeView()
    {
        Nodes = new TreeNodeCollection(this, null);
        _verticalBar = new ClassicScrollBar(this, () => _scrollY, value => ScrollTo(_scrollX, value));
        _horizontalBar = new ClassicScrollBar(this, () => _scrollX, value => ScrollTo(value, _scrollY)) { IsHorizontal = true };
        Focusable = true;
        Width = 200;
        Height = 240;
    }

    /// <summary>The top-level nodes.</summary>
    public TreeNodeCollection Nodes { get; }

    /// <summary>Raised after <see cref="SelectedNode"/> changes, by the user or from code.</summary>
    public event EventHandler? SelectionChanged;

    /// <summary>
    /// Raised before the context menu opens (right click, or Shift+F10 for the selected node). Set
    /// <see cref="TreeContextMenuEventArgs.Menu"/> to the menu to show (it starts as <see cref="Control.ContextMenu"/>),
    /// or to null for none.
    /// </summary>
    public event EventHandler<TreeContextMenuEventArgs>? ContextMenuOpening;

    /// <summary>
    /// The selected node, or null. Setting a node expands its parents and scrolls it into view; it must belong to
    /// this tree view.
    /// </summary>
    public TreeNode? SelectedNode
    {
        get => _selectedNode;
        set
        {
            if (value != null && value.TreeView != this)
                throw new ArgumentException(Localization.Get("Doqua.Error.NodeNotInTree"), nameof(value));
            if (value == _selectedNode)
                return;
            for (var parent = value?.Parent; parent != null; parent = parent.Parent)
                parent.SetExpanded(true);
            _selectedNode = value;
            if (value != null)
                ScrollIntoView(value);
            Invalidate();
            OnSelectionChanged(EventArgs.Empty);
        }
    }

    /// <summary>Font of the node texts; <see cref="GUI.Font.Default"/> unless set.</summary>
    public Font Font
    {
        get => _font ??= Font.Default;
        set
        {
            _font = value ?? throw new ArgumentNullException(nameof(value));
            Invalidate();
        }
    }

    /// <summary>Text color.</summary>
    public Color Color
    {
        get => _color ?? Style.Current.Text;
        set => SetColor(ref _color, value);
    }

    /// <summary>Text color while disabled.</summary>
    public Color DisabledColor
    {
        get => _disabledColor ?? Style.Current.DisabledText;
        set => SetColor(ref _disabledColor, value);
    }

    /// <summary>Background color.</summary>
    public Color Background
    {
        get => _background ?? Style.Current.FieldBackground;
        set => SetColor(ref _background, value);
    }

    /// <summary>Color of the dotted lines and of the expand boxes' frames.</summary>
    public Color LineColor
    {
        get => _lineColor ?? Style.Current.TreeLine;
        set => SetColor(ref _lineColor, value);
    }

    /// <summary>Background of the selected node while the tree view has the focus.</summary>
    public Color SelectionBackground
    {
        get => _selectionBackground ?? Style.Current.SelectionBackground;
        set => SetColor(ref _selectionBackground, value);
    }

    /// <summary>Text color of the selected node while the tree view has the focus.</summary>
    public Color SelectionColor
    {
        get => _selectionColor ?? Style.Current.SelectionText;
        set => SetColor(ref _selectionColor, value);
    }

    /// <summary>Background of the selected node while the tree view does not have the focus.</summary>
    public Color InactiveSelectionBackground
    {
        get => _inactiveSelectionBackground ?? Style.Current.InactiveSelectionBackground;
        set => SetColor(ref _inactiveSelectionBackground, value);
    }

    /// <summary>Scrolls so that <paramref name="node"/> (which must be visible, i.e. its parents expanded) is shown.</summary>
    public void ScrollIntoView(TreeNode node)
    {
        var index = VisibleNodes().FindIndex(item => item.Node == node);
        if (index < 0)
            return;
        var layout = GetLayout();
        var top = index * ItemHeight;
        if (top < _scrollY)
            ScrollTo(_scrollX, top);
        else if (top + ItemHeight > _scrollY + layout.Body.Height)
            ScrollTo(_scrollX, top + ItemHeight - layout.Body.Height);
    }

    protected virtual void OnSelectionChanged(EventArgs e) => SelectionChanged?.Invoke(this, e);

    protected virtual void OnContextMenuOpening(TreeContextMenuEventArgs e) => ContextMenuOpening?.Invoke(this, e);

    /// <summary>The context menu for the node under the last right-button press, decided by <see cref="ContextMenuOpening"/>.</summary>
    protected override PopupMenu? GetContextMenu()
    {
        var node = _lastRightPress is var (x, y) ? NodeAt(x, y) : _selectedNode;
        _lastRightPress = null;
        var e = new TreeContextMenuEventArgs(node, ContextMenu);
        OnContextMenuOpening(e);
        return e.Menu;
    }

    /// <summary>The node in the row at a point of the control, or null.</summary>
    private TreeNode? NodeAt(int x, int y)
    {
        var body = GetLayout().Body;
        if (!body.Contains(x, y))
            return null;
        var visible = VisibleNodes();
        var index = (y - body.Y + _scrollY) / ItemHeight;
        return index < visible.Count ? visible[index].Node : null;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButton.Right)
        {
            _lastRightPress = (e.X, e.Y);
            if (NodeAt(e.X, e.Y) is { } pressed)
                SelectedNode = pressed; // The context menu is then for the selected node.
            return;
        }
        if (e.Button != MouseButton.Left)
            return;
        var layout = GetLayout();
        SyncBars(layout);
        if (layout.Vertical && _verticalBar.Bounds.Contains(e.X, e.Y))
        {
            _verticalBar.Press(e.X, e.Y);
            return;
        }
        if (layout.Horizontal && _horizontalBar.Bounds.Contains(e.X, e.Y))
        {
            _horizontalBar.Press(e.X, e.Y);
            return;
        }
        if (!layout.Body.Contains(e.X, e.Y))
            return;

        var visible = VisibleNodes();
        var index = (e.Y - layout.Body.Y + _scrollY) / ItemHeight;
        if (index < 0 || index >= visible.Count)
            return;
        var (node, level) = visible[index];
        var boxCenter = layout.Body.X - _scrollX + level * Indent + Indent / 2;
        if (node.Nodes.Count > 0 && Math.Abs(e.X - boxCenter) <= BoxSize / 2 + 2)
        {
            node.Toggle(); // A click on the box only expands or collapses.
            return;
        }
        SelectedNode = node;
        if (e.ClickCount == 2 && node.Nodes.Count > 0)
            node.Toggle();
    }

    protected override void OnMouseMove(MouseMoveEventArgs e)
    {
        base.OnMouseMove(e);
        _verticalBar.Drag(e.X, e.Y);
        _horizontalBar.Drag(e.X, e.Y);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _verticalBar.Release();
        _horizontalBar.Release();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (e.Handled)
            return;
        var layout = GetLayout();
        var horizontal = layout.Horizontal && (e.Modifiers.HasFlag(KeyModifiers.Shift) || !layout.Vertical);
        if (horizontal)
            ScrollTo(_scrollX - e.Delta * 3 * Indent, _scrollY);
        else if (layout.Vertical)
            ScrollTo(_scrollX, _scrollY - e.Delta * WheelRows * ItemHeight);
        else
            return;
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        _lastRightPress = null;
        if (e.Handled || e.Modifiers != KeyModifiers.None)
            return;
        var visible = VisibleNodes();
        if (visible.Count == 0)
            return;
        var index = _selectedNode == null ? -1 : visible.FindIndex(item => item.Node == _selectedNode);
        var page = Math.Max(1, GetLayout().Body.Height / ItemHeight - 1);
        var node = _selectedNode;
        switch (e.Key)
        {
            case Key.Up:
                SelectedNode = visible[Math.Max(0, index - 1)].Node;
                break;
            case Key.Down:
                SelectedNode = visible[Math.Min(visible.Count - 1, index + 1)].Node;
                break;
            case Key.PageUp:
                SelectedNode = visible[Math.Max(0, index - page)].Node;
                break;
            case Key.PageDown:
                SelectedNode = visible[Math.Min(visible.Count - 1, Math.Max(0, index) + page)].Node;
                break;
            case Key.Home:
                SelectedNode = visible[0].Node;
                break;
            case Key.End:
                SelectedNode = visible[^1].Node;
                break;
            case Key.Right when node != null:
                if (node.Nodes.Count > 0 && !node.IsExpanded)
                    node.Expand();
                else if (node.Nodes.Count > 0)
                    SelectedNode = node.Nodes[0];
                break;
            case Key.Left when node != null:
                if (node.IsExpanded)
                    node.Collapse();
                else if (node.Parent != null)
                    SelectedNode = node.Parent;
                break;
            case Key.Enter when node is { Nodes.Count: > 0 }:
                node.Toggle();
                break;
            default:
                return;
        }
        e.Handled = true;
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

    protected override void OnRender(DrawingContext dc)
    {
        var enabled = IsEffectivelyEnabled;
        var style = Style.Current;
        var bounds = new Rect(0, 0, Width, Height);
        style.DrawField(dc, bounds, Background, Input.FieldState(enabled, Focused, IsMouseOver));

        var layout = GetLayout();
        ClampScroll(layout);
        var body = layout.Body;
        var font = Font;
        var itemHeight = ItemHeight;
        var active = enabled && Focused && GetWindow()?.IsActive == true;
        var visible = VisibleNodes();

        using (dc.PushClip(body))
        {
            var first = Math.Max(0, _scrollY / itemHeight);
            var last = Math.Min(visible.Count - 1, (_scrollY + body.Height) / itemHeight);
            for (var index = first; index <= last; index++)
            {
                var (node, level) = visible[index];
                var top = body.Y + index * itemHeight - _scrollY;
                var left = body.X - _scrollX;
                var centerY = top + itemHeight / 2;
                var boxX = left + level * Indent + Indent / 2;

                if (style.TreeLines)
                {
                    // Vertical lines of the ancestors that have more children below this row.
                    var ancestor = node.Parent;
                    for (var ancestorLevel = level - 1; ancestorLevel >= 0 && ancestor != null; ancestorLevel--, ancestor = ancestor.Parent)
                    {
                        if (NextSibling(ancestor) != null)
                            DottedVertical(dc, left + ancestorLevel * Indent + Indent / 2, top, top + itemHeight);
                    }
                    // This node: up to the previous node (not for the very first one), down if a sibling follows,
                    // and across to the text.
                    var isFirst = node.Parent == null && Nodes.Count > 0 && Nodes[0] == node;
                    DottedVertical(dc, boxX, isFirst ? centerY : top, NextSibling(node) != null ? top + itemHeight : centerY + 1);
                    DottedHorizontal(dc, boxX, left + (level + 1) * Indent - 1, centerY);
                }

                if (node.Nodes.Count > 0)
                {
                    var box = new Rect(boxX - BoxSize / 2, centerY - BoxSize / 2, BoxSize, BoxSize);
                    style.DrawTreeExpander(dc, box, node.IsExpanded, Background, enabled ? PartState.Normal : PartState.Disabled);
                }

                var textX = left + (level + 1) * Indent + TextGap;
                if (node.Icon is { } icon)
                {
                    var size = IconSize(icon, itemHeight);
                    var iconY = top + (itemHeight - size.Height) / 2;
                    if (size.Height == icon.Height)
                        dc.DrawBitmap(icon, textX, iconY);
                    else
                        dc.DrawBitmap(icon, new Rect(textX, iconY, size.Width, size.Height));
                    textX += size.Width + IconGap;
                }
                var textWidth = font.MeasureText(node.Text).Width;
                var textRect = new Rect(textX - 2, top, textWidth + 4, itemHeight);
                var selected = node == _selectedNode;
                if (selected)
                    dc.FillRectangle(textRect, active ? SelectionBackground : InactiveSelectionBackground);
                var color = !enabled ? DisabledColor : selected && active ? SelectionColor : Color;
                dc.DrawText(node.Text, font, color, textX, top + (itemHeight - (font.Ascent + font.Descent)) / 2);
                if (selected && active)
                    style.DrawFocusRectangle(dc, textRect, SelectionColor);
            }
        }

        if (layout.Vertical || layout.Horizontal)
            SyncBars(layout);
        if (layout.Vertical)
            _verticalBar.Draw(dc, enabled);
        if (layout.Horizontal)
            _horizontalBar.Draw(dc, enabled);
        if (layout.Vertical && layout.Horizontal)
            style.DrawScrollBarCorner(dc, new Rect(body.Right, body.Bottom, ClassicScrollBar.Thickness, ClassicScrollBar.Thickness));
    }

    internal void OnTreeChanged()
    {
        ClampScroll(GetLayout());
        Invalidate();
    }

    /// <summary>Called when <paramref name="node"/> collapses: a selection hidden inside it moves to the node.</summary>
    internal void OnCollapsed(TreeNode node)
    {
        for (var ancestor = _selectedNode?.Parent; ancestor != null; ancestor = ancestor.Parent)
        {
            if (ancestor == node)
            {
                SelectedNode = node;
                break;
            }
        }
        OnTreeChanged();
    }

    /// <summary>Called when a subtree is removed: if it held the selection, nothing is selected any more.</summary>
    internal void OnRemoved(TreeNode subtree)
    {
        for (var node = _selectedNode; node != null; node = node.Parent)
        {
            if (node == subtree)
            {
                SelectedNode = null;
                break;
            }
        }
        OnTreeChanged();
    }

    private int ItemHeight => Math.Max(BoxSize + 4, Font.LineHeight + 2);

    /// <summary>Size an icon is drawn at: its own, or reduced in proportion if it is taller than a row.</summary>
    private static Size IconSize(Bitmap icon, int itemHeight) => icon.Height <= itemHeight
        ? new Size(icon.Width, icon.Height)
        : new Size(Math.Max(1, (int)((long)icon.Width * itemHeight / icon.Height)), itemHeight);

    /// <summary>Nodes shown, top to bottom (children of collapsed nodes are skipped), with their depth.</summary>
    private List<(TreeNode Node, int Level)> VisibleNodes()
    {
        var result = new List<(TreeNode, int)>();
        void Add(TreeNodeCollection nodes, int level)
        {
            foreach (var node in nodes)
            {
                result.Add((node, level));
                if (node.IsExpanded)
                    Add(node.Nodes, level + 1);
            }
        }
        Add(Nodes, 0);
        return result;
    }

    private TreeNode? NextSibling(TreeNode node)
    {
        var siblings = node.Parent?.Nodes ?? Nodes;
        var index = siblings.IndexOf(node);
        return index >= 0 && index + 1 < siblings.Count ? siblings[index + 1] : null;
    }

    private TreeLayout GetLayout()
    {
        var visible = VisibleNodes();
        var font = Font;
        var itemHeight = ItemHeight;
        int IconSpace(TreeNode node) => node.Icon is { } icon ? IconSize(icon, itemHeight).Width + IconGap : 0;
        var contentWidth = visible.Count == 0 ? 0
            : visible.Max(item => (item.Level + 1) * Indent + TextGap + IconSpace(item.Node) + font.MeasureText(item.Node.Text).Width + 4);
        var contentHeight = visible.Count * itemHeight;
        int innerWidth = Math.Max(0, Width - 2 * EdgeSize), innerHeight = Math.Max(0, Height - 2 * EdgeSize);
        bool vertical = false, horizontal = false;
        int viewWidth = innerWidth, viewHeight = innerHeight;
        for (var pass = 0; pass < 2; pass++)
        {
            vertical = contentHeight > viewHeight;
            horizontal = contentWidth > viewWidth;
            viewWidth = Math.Max(0, innerWidth - (vertical ? ClassicScrollBar.Thickness : 0));
            viewHeight = Math.Max(0, innerHeight - (horizontal ? ClassicScrollBar.Thickness : 0));
        }
        return new TreeLayout(new Rect(EdgeSize, EdgeSize, viewWidth, viewHeight), contentWidth, contentHeight, vertical, horizontal);
    }

    /// <summary>Classic dotted line: every other pixel, aligned to the grid so that joining lines match.</summary>
    private void DottedVertical(DrawingContext dc, int x, int y1, int y2)
    {
        for (var y = y1 + ((x + y1) & 1); y < y2; y += 2)
            dc.FillRectangle(x, y, 1, 1, LineColor);
    }

    private void DottedHorizontal(DrawingContext dc, int x1, int x2, int y)
    {
        for (var x = x1 + ((x1 + y) & 1); x < x2; x += 2)
            dc.FillRectangle(x, y, 1, 1, LineColor);
    }

    private void ScrollTo(int x, int y)
    {
        var layout = GetLayout();
        x = Math.Clamp(x, 0, Math.Max(0, layout.ContentWidth - layout.Body.Width));
        y = Math.Clamp(y, 0, Math.Max(0, layout.ContentHeight - layout.Body.Height));
        if ((x, y) == (_scrollX, _scrollY))
            return;
        (_scrollX, _scrollY) = (x, y);
        Invalidate();
    }

    private void ClampScroll(TreeLayout layout)
    {
        _scrollX = Math.Clamp(_scrollX, 0, Math.Max(0, layout.ContentWidth - layout.Body.Width));
        _scrollY = Math.Clamp(_scrollY, 0, Math.Max(0, layout.ContentHeight - layout.Body.Height));
    }

    private void SyncBars(TreeLayout layout)
    {
        var body = layout.Body;
        _verticalBar.Bounds = new Rect(body.Right, body.Y, ClassicScrollBar.Thickness, body.Height);
        _verticalBar.Maximum = Math.Max(0, layout.ContentHeight - body.Height);
        _verticalBar.ViewSize = body.Height;
        _verticalBar.ContentSize = layout.ContentHeight;
        _verticalBar.SmallChange = ItemHeight;
        _verticalBar.LargeChange = Math.Max(ItemHeight, body.Height - ItemHeight);

        _horizontalBar.Bounds = new Rect(body.X, body.Bottom, body.Width, ClassicScrollBar.Thickness);
        _horizontalBar.Maximum = Math.Max(0, layout.ContentWidth - body.Width);
        _horizontalBar.ViewSize = body.Width;
        _horizontalBar.ContentSize = layout.ContentWidth;
        _horizontalBar.SmallChange = Indent;
        _horizontalBar.LargeChange = Math.Max(Indent, body.Width - Indent);
    }

    private void SetColor(ref Color? field, Color value)
    {
        field = value;
        Invalidate();
    }

    private readonly record struct TreeLayout(Rect Body, int ContentWidth, int ContentHeight, bool Vertical, bool Horizontal);
}

/// <summary>A node of a <see cref="TreeView"/>: its text, an optional <see cref="Icon"/>, its child <see cref="Nodes"/> and any application data in <see cref="Tag"/>.</summary>
public class TreeNode
{
    private string _text;
    private Bitmap? _icon;
    private bool _isExpanded;

    /// <summary>Creates a node with a text and child nodes.</summary>
    public TreeNode(string text, params TreeNode[] children)
    {
        _text = text ?? throw new ArgumentNullException(nameof(text));
        Nodes = new TreeNodeCollection(null, this);
        foreach (var child in children)
            Nodes.Add(child);
    }

    /// <summary>Text shown for the node.</summary>
    public string Text
    {
        get => _text;
        set
        {
            _text = value ?? throw new ArgumentNullException(nameof(value));
            TreeView?.OnTreeChanged();
        }
    }

    /// <summary>
    /// Image shown before the text, or null (the default) for none. It is drawn at its own size, centered in the row;
    /// 16 x 16 pixels suits the default font. An image taller than the row is reduced to fit. Nodes can share a bitmap.
    /// </summary>
    public Bitmap? Icon
    {
        get => _icon;
        set
        {
            _icon = value;
            TreeView?.OnTreeChanged();
        }
    }

    /// <summary>Child nodes.</summary>
    public TreeNodeCollection Nodes { get; }

    /// <summary>The parent node, or null for a top-level node.</summary>
    public TreeNode? Parent { get; internal set; }

    /// <summary>The tree view the node is shown in, or null while it is not part of one.</summary>
    public TreeView? TreeView { get; internal set; }

    /// <summary>Depth: 0 for a top-level node.</summary>
    public int Level => Parent == null ? 0 : Parent.Level + 1;

    /// <summary>Any data the application wants to keep with the node.</summary>
    public object? Tag { get; set; }

    /// <summary>Whether the children are shown. Collapsing a node that contains the selection selects the node.</summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetExpanded(value);
    }

    /// <summary>Shows the children.</summary>
    public void Expand() => IsExpanded = true;

    /// <summary>Hides the children.</summary>
    public void Collapse() => IsExpanded = false;

    /// <summary>Expands a collapsed node, collapses an expanded one.</summary>
    public void Toggle() => IsExpanded = !IsExpanded;

    /// <summary>Expands this node and all nodes below it.</summary>
    public void ExpandAll()
    {
        IsExpanded = true;
        foreach (var child in Nodes)
            child.ExpandAll();
    }

    /// <summary>The node's text.</summary>
    public override string ToString() => _text;

    internal void SetExpanded(bool expanded)
    {
        if (_isExpanded == expanded)
            return;
        _isExpanded = expanded;
        if (expanded)
            TreeView?.OnTreeChanged();
        else
            TreeView?.OnCollapsed(this);
    }

    /// <summary>Sets the tree view of this node and all nodes below it.</summary>
    internal void Attach(TreeView? treeView)
    {
        TreeView = treeView;
        foreach (var child in Nodes)
            child.Attach(treeView);
    }
}

/// <summary>Children of a <see cref="TreeNode"/>, or the top-level nodes of a <see cref="TreeView"/>.</summary>
public sealed class TreeNodeCollection : Collection<TreeNode>
{
    private readonly TreeView? _treeView;
    private readonly TreeNode? _owner;

    internal TreeNodeCollection(TreeView? treeView, TreeNode? owner)
    {
        _treeView = treeView;
        _owner = owner;
    }

    private TreeView? TreeView => _treeView ?? _owner?.TreeView;

    protected override void InsertItem(int index, TreeNode item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Parent != null || item.TreeView != null)
            throw new InvalidOperationException(Localization.Get("Doqua.Error.NodeHasParent"));
        for (var ancestor = _owner; ancestor != null; ancestor = ancestor.Parent)
        {
            if (ancestor == item)
                throw new InvalidOperationException(Localization.Get("Doqua.Error.NodeInsideItself"));
        }
        item.Parent = _owner;
        item.Attach(TreeView);
        base.InsertItem(index, item);
        TreeView?.OnTreeChanged();
    }

    protected override void RemoveItem(int index)
    {
        var item = this[index];
        var treeView = TreeView;
        base.RemoveItem(index);
        Detach(item, treeView);
    }

    protected override void SetItem(int index, TreeNode item)
    {
        if (ReferenceEquals(this[index], item))
            return;
        RemoveItem(index);
        InsertItem(index, item);
    }

    protected override void ClearItems()
    {
        while (Count > 0)
            RemoveItem(Count - 1);
    }

    private static void Detach(TreeNode item, TreeView? treeView)
    {
        item.Parent = null;
        item.Attach(null);
        treeView?.OnRemoved(item);
    }
}

/// <summary>The context menu of a <see cref="TreeView"/> is about to open for a node (or outside the nodes: null).</summary>
public class TreeContextMenuEventArgs(TreeNode? node, PopupMenu? menu) : EventArgs
{
    /// <summary>The right-clicked node, or null outside the nodes.</summary>
    public TreeNode? Node { get; } = node;

    /// <summary>The menu to show; starts as the tree view's ContextMenu. Set it to null to show none.</summary>
    public PopupMenu? Menu { get; set; } = menu;
}
