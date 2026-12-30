using System.Runtime.CompilerServices;
using Godot;
using OnTheAccount.Game;

// Run in a disposable project so the artificial delay never ships with the game.
public partial class ShutdownProbe : Node
{
    private sealed class SlowFinalizer
    {
        public static readonly ManualResetEventSlim Started = new();
        public static volatile bool Finished;

        ~SlowFinalizer()
        {
            Started.Set();
            Thread.Sleep(800);
            Finished = true;
        }
    }

    // Drop each local before forcing collection, even in a debug build.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void DelayFinalization() => _ = new SlowFinalizer();

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void DiscardControls()
    {
        _ = new StyleBoxEmpty();
        _ = new InputEventKey { Keycode = Key.Escape };
    }

    public override void _Ready() => Sound.Start(GetTree().Root);

    public override void _Process(double delta)
    {
        if (Engine.GetProcessFrames() < 3) return;
        SetProcess(false);
        DelayFinalization();
        GC.Collect();
        if (!SlowFinalizer.Started.Wait(5000))
        {
            GD.PushError("Finalizer did not start.");
            GetTree().Quit(1);
            return;
        }
        DiscardControls();
        GC.Collect();
        if (SlowFinalizer.Finished) GD.PushError("Missed the finalization backlog.");
        Sound.Finish(GetTree());
    }

    public override void _ExitTree()
    {
        if (SlowFinalizer.Finished) GD.Print("Finalizer drained before tree exit.");
        else GD.PushError("Tree exited with pending finalizers.");
    }
}
