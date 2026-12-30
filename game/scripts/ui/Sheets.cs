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
    // A price detail or confirmation sheet belongs to the service beneath it.
    internal Music PortMusic
    {
        get
        {
            foreach (var sheet in pile)
                switch (sheet)
                {
                    case TavernSheet or MinorTavernSheet or BartenderSheet or BarmaidSheet or TavernTravelerSheet: return Music.Tavern;
                    case GovernorSheet or AudienceOfferSheet or PromotionCeremonySheet: return Music.Governor;
                    case MerchantSheet or CargoSaleSheet or SmugglingSheet: return Music.Merchant;
                    case YardSheet or YardRepairSheet or MinorYardSheet or FittingsSheet: return Music.Shipwright;
                }
            return Music.Port;
        }
    }

    internal bool ReadingHistory => pile.TryPeek(out var top) && top is HistorySheet;

    // The input that dismissed the last sheet must not fire, change shot or put straight back into port.
    public bool TakesInput => Any || opened == Engine.GetProcessFrames();

    public void Open(Sheet sheet)
    {
        Sound.StopGreetings();
        var before = Sound.Dispatched;
        if (pile.TryPeek(out var under)) under.Cover();
        sheet.Pile = this;
        pile.Push(sheet);
        AddChild(sheet);
        opened = Engine.GetProcessFrames();
        // Only rustle paper when the sheet did not announce itself with its own greeting, ceremony, or encounter cue.
        if (Sound.Dispatched == before && sheet is not (BartenderSheet or BarmaidSheet or TavernTravelerSheet or PromotionCeremonySheet { IsReplay: false }))
            Sound.Play("page", 0.5f);
    }

    /// <summary>Takes this sheet off, and any on top of it.</summary>
    public void Close(Sheet sheet)
    {
        Sound.LeavingSheet();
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
        Sound.LeavingSheet();
        while (pile.TryPop(out var top)) top.QueueFree();
    }

    public override void _Process(double delta)
    {
        // The press that opened a sheet must not also close it.
        if (!pile.TryPeek(out var top) || Engine.GetProcessFrames() <= opened + 1) return;
        if (Input.IsActionJustPressed("ui_cancel") || Controls.JustPressed("back")) top.Back();
        else if (Controls.JustPressed("tab_left")) top.Turn(-1);
        else if (Controls.JustPressed("tab_right")) top.Turn(1);
        else if (Controls.JustPressed("detail") && !top.Typing)
            top.Detail();
        else if (top is PauseSheet pause) pause.ReadShortcuts();
    }
}

/// <summary>One laid-paper folio screen: a painting behind, and a column of text and buttons rebuilt after every action.</summary>
public abstract partial class Sheet : Control
{
    private Label reply = null!, title = null!, subtitle = null!, taking = null!, takingRight = null!;
    private ScrollContainer scroll = null!;
    private Control portraitFrame = null!;
    private TextureRect portrait = null!, flourish = null!;
    private PaperPanel paper = null!;
    private string? said;
    private bool refused;
    private int kept = -1, keptScroll;
    private int layoutVersion;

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
    protected virtual (float Left, float Right) Place => (0.44f, 0.982f);
    protected virtual bool CanGoBack => true;

    /// <summary>Whether larger text also makes the paper wider.</summary>
    protected virtual bool Widens => true;

    /// <summary>When true, short sheets stay centered at a balanced height instead of stretching full height.</summary>
    protected virtual bool Compact => false;

    /// <summary>True while letters are going into a text box.</summary>
    public virtual bool Typing => false;

    /// <summary>Fills <see cref="Body"/>.</summary>
    protected abstract void Fill();

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;
        if (Picture is { } picture && Art.Illustration(picture) is { } backdrop)
        {
            var ground = new ColorRect { Color = new Color("e7d6b4"), MouseFilter = MouseFilterEnum.Ignore };
            AddChild(ground);
            ground.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            var painting = new TextureRect { Texture = backdrop, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore };
            AddChild(painting);
            painting.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            var shade = new TextureRect { Texture = Art.Picture("ui/vignette.png"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore, Modulate = new Color(1, 1, 1, 0.72f) };
            AddChild(shade);
            shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }
        else
        {
            var dim = new ColorRect { Color = new Color("150f0b", 0.56f), MouseFilter = MouseFilterEnum.Ignore };
            AddChild(dim);
            dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }

        Decorate();
        paper = new PaperPanel(PaperStyle.Ledger, 18) { AnchorTop = 0.032f, AnchorBottom = 0.968f };
        AddChild(paper);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 6);
        paper.AddChild(column);

        // Running head: book title at left, place and date at right, with a crisp thin ink baseline beneath.
        var running = new HBoxContainer();
        running.AddThemeConstantOverride("separation", 10);
        column.AddChild(running);
        taking = running.Text("On the Account", 14, Ui.Red);
        taking.AddThemeFontOverride("font", Ui.SmallCaps);
        running.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        takingRight = running.Text(size: 13, colour: Ui.Faded);
        takingRight.AddThemeFontOverride("font", Ui.SmallCaps);
        column.AddChild(new ColorRect { Color = new Color(Ui.Ink, 0.14f), CustomMinimumSize = new Vector2(0, 1), MouseFilter = MouseFilterEnum.Ignore });

        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 16);
        column.AddChild(head);
        portraitFrame = Ui.PortraitMedallion(out portrait, 108, 114);
        head.AddChild(portraitFrame);
        var names = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
        names.AddThemeConstantOverride("separation", 2);
        head.AddChild(names);
        title = names.Text(size: 38);
        title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        subtitle = names.Text(size: 18, colour: Ui.Soft);
        subtitle.AddThemeFontOverride("font", Ui.Italic);
        subtitle.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        flourish = new TextureRect { Texture = Art.Picture("ui/divider.png"), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new Vector2(0, 34), MouseFilter = MouseFilterEnum.Ignore };
        column.AddChild(flourish);

        // ScrollContainer wrapped with subtle top/bottom paper fade curtains so rows never slice harshly.
        var scrollHost = new Control { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipContents = true };
        column.AddChild(scrollHost);
        scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
        scroll.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        scrollHost.AddChild(scroll);
        Ui.StyleScroll(scroll);
        scrollHost.AddChild(new ScrollFadeOverlay(scroll));

        var room = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        foreach (var side in (string[])["left", "right", "top", "bottom"]) room.AddThemeConstantOverride($"margin_{side}", side == "right" ? 13 : side == "bottom" ? 6 : 2);
        scroll.AddChild(room);
        Body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        Body.AddThemeConstantOverride("separation", 1);
        room.AddChild(Body);

        reply = column.Text(size: 18, colour: Ui.Green);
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
    protected void Say(Reply answer, string sound = "coins") => Say(answer, sound, "ui_refuse");

    protected void Say(Reply answer, string sound, string failureSound)
    {
        (said, refused) = (answer.Text, !answer.Done);
        Sound.Play(answer.Done ? sound : failureSound, 0.8f);
        Refresh();
    }

    protected void Hush() => said = null;

    protected int ScrollPosition => scroll.ScrollVertical;

    protected async void RestoreScroll(int y)
    {
        // Wrapped text can still be growing the scroll range during deferred layout.
        // Applying the offset earlier clamps it to the page we just left.
        var version = layoutVersion;
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (IsInstanceValid(this) && IsVisibleInTree() && layoutVersion == version)
            scroll.ScrollVertical = Math.Max(0, y);
    }

    /// <summary>Records a confirmation or warning from a closing child sheet without replaying its sound.</summary>
    internal void AcceptNotice(Reply answer) => (said, refused) = (answer.Text, !answer.Done);

    /// <summary>Another sheet goes on top. This one remembers where the focus and scroll were.</summary>
    public virtual void Cover()
    {
        var all = Focusable(Body).Concat(Focusable(Footer)).ToList();
        kept = GetViewport().GuiGetFocusOwner() is { } held ? all.IndexOf(held) : -1;
        keptScroll = scroll.ScrollVertical;
        Visible = false;
    }

    /// <summary>Builds the sheet again and puts the focus back where it was.</summary>
    public void Refresh() => Rebuild(keepFocus: true);

    /// <summary>A different page has different actions. Focus its first control and start at the top.</summary>
    protected void RefreshPage() => Rebuild(keepFocus: false);

    private void Rebuild(bool keepFocus)
    {
        if (!IsInsideTree()) return;
        layoutVersion++;
        var held = GetViewport().GuiGetFocusOwner();
        var before = Focusable(Body).Concat(Focusable(Footer)).ToList();
        var place = held is null ? -1 : before.IndexOf(held);
        var priorScroll = place >= 0 ? scroll.ScrollVertical : keptScroll;
        if (place < 0) place = kept;
        if (!keepFocus) (place, priorScroll) = (-1, 0);
        kept = -1;
        keptScroll = 0;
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
        portraitFrame.Visible = Portrait is not null;
        if (Portrait is { } who) portrait.Texture = Art.Picture($"portraits/{who}.png");
        Fill();
        Footer.Visible = Footer.GetChildCount() > 0;
        (reply.Text, reply.Visible) = (said ?? "", said is not null);
        reply.AddThemeColorOverride("font_color", refused ? Ui.Red : Ui.Green);
        Foot.Visible = Foot.Text != "";
        if (Compact) Callable.From(FitVertical).CallDeferred();
        else (paper.AnchorTop, paper.AnchorBottom) = (0.032f, 0.968f);

        var now = Focusable(Body).Concat(Focusable(Footer)).ToList();
        if (now.Count == 0) return;
        var next = place < 0 ? First(now) : now[Mathf.Clamp(place, 0, now.Count - 1)];
        next.GrabFocus();
        if (place < 0) scroll.SetDeferred(ScrollContainer.PropertyName.ScrollVertical, 0);
        else
        {
            var restoreY = priorScroll;
            Callable.From(() =>
            {
                if (!IsInsideTree() || !IsInstanceValid(next)) return;
                if (restoreY > 0) scroll.ScrollVertical = restoreY;
                if (Body.IsAncestorOf(next)) scroll.EnsureControlVisible(next);
            }).CallDeferred();
        }
    }

    private void FitVertical()
    {
        if (!IsInsideTree()) return;
        var screenH = GetViewportRect().Size.Y;
        if (screenH <= 100) return;
        // Measure natural content height so sparse sheets frame cleanly instead of showing 70% blank void.
        var bodyH = Body.GetCombinedMinimumSize().Y + 24f;
        var headerH = (portraitFrame.Visible ? 124f : 86f) + 74f;
        var footerH = (Footer.Visible ? Footer.GetCombinedMinimumSize().Y + 12f : 0f) + (Foot.Visible ? 26f : 0f) + (reply.Visible ? 32f : 0f);
        var desired = Math.Clamp(headerH + bodyH + footerH + 64f, screenH * 0.44f, screenH * 0.936f);
        var padFrac = Math.Clamp((1f - desired / screenH) * 0.5f, 0.032f, 0.28f);
        (paper.AnchorTop, paper.AnchorBottom) = (padFrac, 1f - padFrac);
    }

    /// <summary>Sizes the parts that aren't built again, as the text size may have changed since.</summary>
    private void Fit()
    {
        var (left, right) = Place;
        var more = Widens ? (right - left) * (Ui.Scale - 1) : 0;
        if (Mathf.IsEqualApprox(left + right, 1)) (left, right) = (left - more / 2, right + more / 2);
        else left -= more;
        (paper.AnchorLeft, paper.AnchorRight) = (Mathf.Max(0.02f, left), Mathf.Min(0.985f, right));
        foreach (var (label, size) in new[] { (title, 38), (subtitle, 18), (reply, 18), (Foot, 15), (taking, 14), (takingRight, 13) }) label.AddThemeFontSizeOverride("font_size", Ui.Points(size));
        Foot.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        flourish.CustomMinimumSize = new Vector2(0, Ui.Points(34));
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

    /// <summary>An illuminated section header with a bespoke woodcut emblem and double trailing rule.</summary>
    protected void Section(string label)
    {
        Body.AddChild(new Control { CustomMinimumSize = new Vector2(0, 7) });
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        Body.AddChild(row);
        row.Glyph(SectionIcon(label), 18f);
        var heading = row.Text(label, 15, Ui.Red);
        heading.AddThemeFontOverride("font", Ui.SmallCaps);
        var rules = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        rules.AddThemeConstantOverride("separation", 2);
        rules.AddChild(new ColorRect { Color = new Color(Ui.Red, 0.36f), CustomMinimumSize = new Vector2(0, 1.2f), MouseFilter = MouseFilterEnum.Ignore });
        rules.AddChild(new ColorRect { Color = new Color(Ui.Gold, 0.42f), CustomMinimumSize = new Vector2(0, 1f), MouseFilter = MouseFilterEnum.Ignore });
        row.AddChild(rules);
        var pipSize = MathF.Max(4.5f, MathF.Round(4.6f * Ui.Scale));
        row.AddChild(new ColorRect { Color = Ui.Gold, CustomMinimumSize = new Vector2(pipSize, pipSize), SizeFlagsVertical = SizeFlags.ShrinkCenter, PivotOffset = new Vector2(pipSize, pipSize) * 0.5f, Rotation = Mathf.Pi * 0.25f, MouseFilter = MouseFilterEnum.Ignore });
    }

    private static string SectionIcon(string label)
    {
        var lo = label.ToLowerInvariant();
        if (lo.Contains("ashore") || lo.Contains("harbour") || lo.Contains("port") || lo.Contains("town")) return "sec_ashore";
        if (lo.Contains("ship") || lo.Contains("fleet") || lo.Contains("flagship") || lo.Contains("prize") || lo.Contains("voyage") || lo.Contains("sail")) return "sec_ship";
        if (lo.Contains("chart") || lo.Contains("overlay") || lo.Contains("view") || lo.Contains("course") || lo.Contains("landmark") || lo.Contains("chronicle")) return "sec_charts";
        if (lo.Contains("cargo") || lo.Contains("trade") || lo.Contains("goods") || lo.Contains("provisions") || lo.Contains("plunder") || lo.Contains("gold")) return "trade";
        if (lo.Contains("gun") || lo.Contains("cannon") || lo.Contains("battle") || lo.Contains("fight") || lo.Contains("rival")) return "battle";
        if (lo.Contains("crew") || lo.Contains("captain") || lo.Contains("officer") || lo.Contains("people")) return "crew";
        if (lo.Contains("nation") || lo.Contains("standing") || lo.Contains("rank") || lo.Contains("governor")) return "nation";
        if (lo.Contains("audio") || lo.Contains("display") || lo.Contains("control") || lo.Contains("log") || lo.Contains("article") || lo.Contains("categor")) return "note";
        return "sec_arms";
    }

    protected HBoxContainer Row(int gap = 8)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", gap);
        Body.AddChild(row);
        return row;
    }

    /// <summary>A hand-engraved copperplate gauge with a name in front and words behind.</summary>
    protected void Gauge(string name, double share, string words, Color colour, Texture2D? flag = null)
    {
        var row = Row(12);
        if (flag is not null) row.Icon(flag, 24);
        row.Text(name, 18).CustomMinimumSize = new Vector2(110, 0) * Ui.Scale;
        var bar = new EngravedGauge(190f, 14f, colour) { Value = share };
        row.AddChild(bar);
        var label = row.Text(words, 17);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    protected void Rule() => Body.AddChild(new OrnamentRule());

    /// <summary>A quiet ledger hairline between dense tabular rows (such as merchant goods).</summary>
    protected void Hairline()
    {
        Body.AddChild(new Control { CustomMinimumSize = new Vector2(0, 2) });
        Body.AddChild(new ColorRect { Color = new Color(Ui.Ink, 0.16f), CustomMinimumSize = new Vector2(0, 1), MouseFilter = MouseFilterEnum.Ignore });
        Body.AddChild(new Control { CustomMinimumSize = new Vector2(0, 2) });
    }
}
