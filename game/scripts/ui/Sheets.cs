using Godot;
using OnTheAccount.Sim;

namespace OnTheAccount.Game;

/// <summary>A pile of paper screens. Only the top one is seen, and going back shows the one below.</summary>
public partial class Sheets : CanvasLayer
{
    private readonly Stack<Sheet> pile = [];
    private ulong opened;

    public Sheets() => Layer = 5;

    public bool Any => pile.Count > 0;
    public Sheet? Top => pile.TryPeek(out var top) ? top : null;
    internal bool ReadingHistory => pile.TryPeek(out var top) && top is HistorySheet;

    // The input that dismissed the last sheet must not fire, change shot or put straight back into port.
    public bool TakesInput => Any || opened == Engine.GetProcessFrames();

    public void Open(Sheet sheet)
    {
        if (pile.TryPeek(out var under)) under.Cover();
        sheet.Pile = this;
        pile.Push(sheet);
        AddChild(sheet);
        opened = Engine.GetProcessFrames();
        Sound.Play("page", 0.5f);
    }

    /// <summary>Takes this sheet off, and any on top of it.</summary>
    public void Close(Sheet sheet)
    {
        while (pile.Count > 0)
        {
            var top = pile.Pop();
            top.QueueFree();
            if (top == sheet) break;
        }

        opened = Engine.GetProcessFrames();
        if (!pile.TryPeek(out var next)) return;
        next.Visible = true;
        next.Refresh();
    }

    public void CloseAll()
    {
        while (pile.TryPop(out var top)) top.QueueFree();
    }

    public override void _Process(double delta)
    {
        // The press that opened a sheet must not also close it.
        if (!pile.TryPeek(out var top) || Engine.GetProcessFrames() <= opened + 1) return;
        if (Input.IsActionJustPressed("ui_cancel") || Input.IsActionJustPressed("back")) top.Back();
        else if (Input.IsActionJustPressed("tab_left")) top.Turn(-1);
        else if (Input.IsActionJustPressed("tab_right")) top.Turn(1);
        else if (Input.IsActionJustPressed("detail") && !top.Typing)
            top.Detail();
    }
}

/// <summary>One paper screen: a painting behind, and a column of text and buttons that is built again after every action.</summary>
public abstract partial class Sheet : Control
{
    private Label reply = null!, title = null!, subtitle = null!, taking = null!, takingRight = null!;
    private ScrollContainer scroll = null!;
    private TextureRect portrait = null!, flourish = null!;
    private PanelContainer paper = null!;
    private string? said;
    private bool refused;
    private int kept = -1;

    public Sheets Pile { get; set; } = null!;
    protected VBoxContainer Body { get; private set; } = null!;

    /// <summary>A pinned strip below the scrolling choices, for the one action that should always be to hand.</summary>
    protected VBoxContainer Footer { get; private set; } = null!;

    /// <summary>Fixed text at the foot, such as which buttons do what.</summary>
    protected HintLabel Foot { get; private set; } = null!;

    protected virtual string? Picture => null;
    protected virtual string? Portrait => null;
    protected abstract string Title { get; }
    protected virtual string Subtitle => "";

    /// <summary>Small lettering at the top right of the page, such as the place and date.</summary>
    protected virtual string RunningHead => "The Captain’s Ledger";

    /// <summary>Share of the screen's width where the paper starts and ends, with text of the ordinary size.</summary>
    protected virtual (float Left, float Right) Place => (0.44f, 0.985f);
    protected virtual bool CanGoBack => true;

    /// <summary>Whether larger text also makes the paper wider.</summary>
    protected virtual bool Widens => true;

    /// <summary>True while letters are going into a text box.</summary>
    public virtual bool Typing => false;

    /// <summary>Fills <see cref="Body"/>.</summary>
    protected abstract void Fill();

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        if (Picture is { } picture)
        {
            var ground = new ColorRect { Color = new Color("e7d6b4"), MouseFilter = MouseFilterEnum.Ignore };
            AddChild(ground);
            ground.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            var painting = new TextureRect { Texture = Art.Picture(picture), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore };
            AddChild(painting);
            painting.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            var shade = new TextureRect { Texture = Art.Picture("ui/vignette.png"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, 0.8f) };
            AddChild(shade);
            shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }
        else
        {
            var dim = new ColorRect { Color = new Color("17110d", 0.6f), MouseFilter = MouseFilterEnum.Ignore };
            AddChild(dim);
            dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }

        Decorate();
        paper = new PanelContainer { AnchorTop = 0.035f, AnchorBottom = 0.965f };
        paper.AddThemeStyleboxOverride("panel", Ui.Sheet(20));
        AddChild(paper);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 7);
        paper.AddChild(column);

        // Running head: the book's name at left, where and when at right.
        var running = new HBoxContainer();
        running.AddThemeConstantOverride("separation", 10);
        column.AddChild(running);
        taking = running.Text("On the Account", 14, Ui.Red);
        taking.AddThemeFontOverride("font", Ui.SmallCaps);
        running.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        takingRight = running.Text(size: 13, colour: Ui.Faded);
        takingRight.AddThemeFontOverride("font", Ui.SmallCaps);

        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 16);
        column.AddChild(head);
        portrait = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new Vector2(104, 128), Visible = false };
        head.AddChild(portrait);
        var names = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
        names.AddThemeConstantOverride("separation", 1);
        head.AddChild(names);
        title = names.Text(size: 40);
        title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        subtitle = names.Text(size: 18, colour: Ui.Soft);
        subtitle.AddThemeFontOverride("font", Ui.Italic);
        subtitle.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        flourish = new TextureRect { Texture = Art.Picture("ui/divider.png"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new Vector2(0, 24), MouseFilter = MouseFilterEnum.Ignore };
        column.AddChild(flourish);

        scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        column.AddChild(scroll);
        Ui.StyleScroll(scroll);
        // Room for the focus wash, which is drawn just outside the text column.
        var room = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        foreach (var side in (string[])["left", "right", "top", "bottom"]) room.AddThemeConstantOverride($"margin_{side}", side == "right" ? 13 : 2);
        scroll.AddChild(room);
        Body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        Body.AddThemeConstantOverride("separation", 1);
        room.AddChild(Body);

        reply = column.Text(size: 19, colour: Ui.Green);
        reply.AddThemeFontOverride("font", Ui.BodySemi);
        reply.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        Footer = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        Footer.AddThemeConstantOverride("separation", 4);
        column.AddChild(Footer);
        Foot = column.Hint("", "", 15, Ui.Faded);
        Foot.AddThemeFontOverride("font", Ui.Italic);
        Refresh();
    }

    /// <summary>Anything between the painting and the paper.</summary>
    protected virtual void Decorate() { }

    public virtual void Back()
    {
        if (!CanGoBack) return;
        Sound.Play("ui_back", 0.6f);
        Pile.Close(this);
    }

    /// <summary>Goes to the next or the last page, on sheets that have several.</summary>
    public virtual void Turn(int by) { }

    public virtual void Detail()
    {
        Options.Change(o => o.Figures = !o.Figures);
        Refresh();
    }

    /// <summary>Shows an answer at the foot of the sheet, with a sound to match, and builds the sheet again.</summary>
    protected void Say(Reply answer, string sound = "coins")
    {
        (said, refused) = (answer.Text, !answer.Done);
        Sound.Play(answer.Done ? sound : "ui_refuse", 0.8f);
        Refresh();
    }

    protected void Hush() => said = null;

    /// <summary>Another sheet goes on top. This one remembers where the focus was.</summary>
    public void Cover()
    {
        kept = GetViewport().GuiGetFocusOwner() is { } held ? Focusable(Body).ToList().IndexOf(held) : -1;
        Visible = false;
    }

    /// <summary>Builds the sheet again and puts the focus back where it was.</summary>
    public void Refresh() => Rebuild(keepFocus: true);

    /// <summary>A different page has different actions. Focus its first control and start at the top.</summary>
    protected void RefreshPage() => Rebuild(keepFocus: false);

    private void Rebuild(bool keepFocus)
    {
        if (!IsInsideTree()) return;
        var held = GetViewport().GuiGetFocusOwner();
        var before = Focusable(Body).ToList();
        var place = held is null ? -1 : before.IndexOf(held);
        if (place < 0) place = kept;
        if (!keepFocus) place = -1;
        kept = -1;
        foreach (var old in Body.GetChildren())
        {
            Body.RemoveChild(old);
            old.QueueFree();
        }
        foreach (var old in Footer.GetChildren())
        {
            Footer.RemoveChild(old);
            old.QueueFree();
        }

        Fit();
        (title.Text, subtitle.Text, subtitle.Visible) = (Title, Subtitle, Subtitle != "");
        (takingRight.Text, takingRight.Visible) = (RunningHead, RunningHead != "");
        portrait.Visible = Portrait is not null;
        if (Portrait is { } who) portrait.Texture = Art.Picture($"portraits/{who}.png");
        Fill();
        Footer.Visible = Footer.GetChildCount() > 0;
        (reply.Text, reply.Visible) = (said ?? "", said is not null);
        reply.AddThemeColorOverride("font_color", refused ? Ui.Red : Ui.Green);
        Foot.Visible = Foot.Text != "";
        var now = Focusable(Body).ToList();
        if (now.Count == 0) return;
        var next = place < 0 ? First(now) : now[Mathf.Clamp(place, 0, now.Count - 1)];
        next.GrabFocus();
        if (place < 0) scroll.SetDeferred(ScrollContainer.PropertyName.ScrollVertical, 0);
    }

    /// <summary>Sizes the parts that aren't built again, as the text size may have changed since.</summary>
    private void Fit()
    {
        var (left, right) = Place;
        var more = Widens ? (right - left) * (Ui.Scale - 1) : 0;
        // A sheet in the middle grows both ways, and one at the side only towards the painting.
        if (Mathf.IsEqualApprox(left + right, 1)) (left, right) = (left - more / 2, right + more / 2);
        else left -= more;
        (paper.AnchorLeft, paper.AnchorRight) = (Mathf.Max(0.02f, left), Mathf.Min(0.985f, right));
        foreach (var (label, size) in new[] { (title, 40), (subtitle, 18), (reply, 19), (Foot, 15), (taking, 14), (takingRight, 13) }) label.AddThemeFontSizeOverride("font_size", Ui.Points(size));
        Foot.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        flourish.CustomMinimumSize = new Vector2(0, Ui.Points(24));
    }

    /// <summary>What has the focus when the sheet opens.</summary>
    protected virtual Control First(List<Control> all) => all[0];

    private static IEnumerable<Control> Focusable(Node under)
    {
        foreach (var child in under.GetChildren())
        {
            if (child is Control { FocusMode: FocusModeEnum.All, Visible: true } control && child is not BaseButton { Disabled: true }) yield return control;
            foreach (var deeper in Focusable(child)) yield return deeper;
        }
    }

    // Pieces of a page

    protected Label Write(string text, int size = 18, Color? colour = null)
    {
        var label = Body.Text(text, size, colour);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }

    protected Button Choice(string text, Action pressed, string? closed = null)
    {
        var button = Body.Button(closed is null ? text : $"{text.Split('\n')[0]}\n{closed}", pressed, 20);
        button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        button.Disabled = closed is not null;
        return button;
    }

    /// <summary>A small hand-lettered heading with a trailing rule, to gather the choices below it.</summary>
    protected void Section(string label)
    {
        Body.AddChild(new Control { CustomMinimumSize = new Vector2(0, 5) });
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        Body.AddChild(row);
        var size = MathF.Max(5, MathF.Round(5 * Ui.Scale));
        var diamond = new ColorRect { Color = Ui.Red, CustomMinimumSize = new Vector2(size, size), SizeFlagsVertical = SizeFlags.ShrinkCenter, PivotOffset = new Vector2(size, size) * 0.5f, Rotation = Mathf.Pi * 0.25f };
        row.AddChild(diamond);
        var heading = row.Text(label, 15, Ui.Red);
        heading.AddThemeFontOverride("font", Ui.SmallCaps);
        var line = new ColorRect { Color = new Color(Ui.Red, 0.28f), CustomMinimumSize = new Vector2(0, 1), SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        row.AddChild(line);
    }

    protected HBoxContainer Row(int gap = 8)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", gap);
        Body.AddChild(row);
        return row;
    }

    /// <summary>A bar with a name in front and words behind.</summary>
    protected void Gauge(string name, double share, string words, Color colour, Texture2D? flag = null)
    {
        var row = Row(12);
        if (flag is not null) row.Icon(flag, 24);
        row.Text(name, 18).CustomMinimumSize = new Vector2(110, 0) * Ui.Scale;
        var bar = new ProgressBar { MaxValue = 1, Step = 0, Value = share, ShowPercentage = false, CustomMinimumSize = new Vector2(190, 15), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        Ui.StyleBar(bar, colour, 15);
        row.AddChild(bar);
        var label = row.Text(words, 17);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    protected void Rule()
    {
        Body.AddChild(new OrnamentRule());
    }
}
