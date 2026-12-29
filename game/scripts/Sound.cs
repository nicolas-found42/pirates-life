using Godot;
using FileAccess = Godot.FileAccess;

namespace OnTheAccount.Game;

public enum Music { None, Calm, Chase, Battle, Port, Epilogue }

/// <summary>
/// Everything heard. Lives for as long as the game does. The three pieces for the open sea are one tune in three
/// settings, kept in step, so moving between them is only a change of volume.
/// </summary>
public partial class Sound : Node
{
    private const int Voices = 24;
    private static readonly string[] Buses = ["Music", "Effects", "Surroundings"];
    private static Sound? heard;

    private readonly Dictionary<string, AudioStream?> streams = [];
    private readonly AudioStreamPlayer[] voices = new AudioStreamPlayer[Voices];
    private readonly Dictionary<string, (AudioStreamPlayer Player, float Wanted, float Pitch)> loops = [];
    private readonly AudioStreamSynchronized tune = new() { StreamCount = 3 };
    private readonly float[] parts = [0, 0, 0];
    private readonly AudioStreamPlayer atSea = new(), inPort = new(), epilogue = new();
    private readonly Dictionary<string, ulong> last = [];
    private Music wanted;
    private float seaLevel, portLevel, epilogueLevel, hush;
    private bool wasEpilogue;
    private int next;

    public static void Start(Node root)
    {
        if (heard is not null) return;
        root.CallDeferred(Node.MethodName.AddChild, heard = new Sound { Name = "Sound", ProcessMode = ProcessModeEnum.Always });
    }

    public override void _Ready()
    {
        foreach (var bus in Buses)
        {
            AudioServer.AddBus();
            AudioServer.SetBusName(AudioServer.BusCount - 1, bus);
        }

        if (DevCapture.Rehearsing) AudioServer.SetBusMute(0, true);
        for (var i = 0; i < Voices; i++) AddChild(voices[i] = new AudioStreamPlayer { Bus = "Effects" });
        foreach (var (name, i) in new[] { ("music_calm", 0), ("music_chase", 1), ("music_battle", 2) })
        {
            tune.SetSyncStream(i, Stream(name, loop: true));
            tune.SetSyncStreamVolume(i, -60);
        }

        (atSea.Stream, atSea.Bus) = (tune, "Music");
        (inPort.Stream, inPort.Bus) = (Stream("music_port", loop: true), "Music");
        (epilogue.Stream, epilogue.Bus, epilogue.VolumeDb) = (Stream("coda_epilogue", loop: false), "Music", -60);
        AddChild(atSea);
        AddChild(inPort);
        AddChild(epilogue);
        Options.Changed += SetVolumes;
        SetVolumes();
    }

    /// <summary>Give the mixer time to release fading streams before the audio server goes away.</summary>
    public static async void Finish(SceneTree tree, int code = 0)
    {
        if (heard is null) return;
        heard.SetProcess(false);
        foreach (var player in heard.GetChildren().OfType<AudioStreamPlayer>()) player.Stop();
        heard = null;
        tree.Paused = true;
        // The frame that saved a screenshot can itself take longer than a mix cycle.
        // Use real time so even a long final frame cannot skip the drain.
        await Task.Delay(100);
        tree.Quit(code);
    }

    public override void _ExitTree()
    {
        Options.Changed -= SetVolumes;
        heard = null;
    }

    private static void SetVolumes()
    {
        var now = Options.Now;
        foreach (var (bus, volume) in new[] { ("Music", now.Music), ("Effects", now.Effects), ("Surroundings", now.Surroundings) })
        {
            var index = AudioServer.GetBusIndex(bus);
            AudioServer.SetBusVolumeDb(index, Mathf.LinearToDb((float)Math.Max(0.0001, volume * volume)));
            AudioServer.SetBusMute(index, volume <= 0);
        }
    }

    /// <summary>Plays a sound once. A name ending in * picks one of its numbered versions.</summary>
    public static void Play(string name, float volume = 1, float pitch = 1, float after = 0)
    {
        if (heard is null || !heard.IsNodeReady() || volume < 0.01f) return;
        if (after > 0) heard.GetTree().CreateTimer(after).Timeout += () => Play(name, volume, pitch);
        else heard.Say(name, volume, pitch);
    }

    private void Say(string name, float volume, float pitch)
    {
        if (name.EndsWith('*'))
        {
            var versions = Enumerable.Range(1, 9).TakeWhile(i => FileAccess.FileExists($"res://audio/{name[..^1]}{i}.ogg")).Count();
            name = $"{name[..^1]}{GD.RandRange(1, Math.Max(1, versions))}";
            pitch *= (float)GD.RandRange(0.94, 1.06);
        }

        // The same sound twice at the same moment is only louder, and not better.
        var now = Time.GetTicksMsec();
        if (last.TryGetValue(name, out var before) && now - before < 45) return;
        last[name] = now;
        if (Stream(name, loop: false) is not { } stream) return;
        var voice = voices.FirstOrDefault(v => !v.Playing) ?? voices[next = (next + 1) % Voices];
        (voice.Stream, voice.VolumeDb, voice.PitchScale) = (stream, Mathf.LinearToDb(volume), pitch);
        voice.Play();
        // Music steps back for a moment, so a sound with something to say isn't lost.
        if (name.StartsWith("sting_")) hush = 4;
    }

    /// <summary>How loud something is from this many metres away.</summary>
    public static float From(double metres) => (float)Math.Clamp(1.1 - metres / 520, 0.06, 1);

    /// <summary>Keeps a sound of the surroundings going at a volume. 0 fades it out.</summary>
    public static void Loop(string name, float volume, float pitch = 1)
    {
        if (heard is null) return;
        if (!heard.loops.TryGetValue(name, out var loop))
        {
            if (volume <= 0) return;
            var player = new AudioStreamPlayer { Stream = heard.Stream(name, loop: true), Bus = "Surroundings", VolumeDb = -60 };
            heard.AddChild(player);
            loop = (player, 0, 1);
        }

        heard.loops[name] = (loop.Player, volume, pitch);
    }

    public static void Quiet()
    {
        if (heard is null) return;
        foreach (var name in heard.loops.Keys.ToArray()) Loop(name, 0);
    }

    public static void Play(Music music)
    {
        if (heard is not null) heard.wanted = music;
    }

    public override void _Process(double delta)
    {
        var step = (float)delta;
        var ending = wanted == Music.Epilogue;
        foreach (var (player, volume, pitch) in loops.Values)
        {
            var target = ending ? 0 : volume;
            var now = Mathf.MoveToward(Mathf.DbToLinear(player.VolumeDb), target, step * 0.7f);
            player.VolumeDb = Mathf.LinearToDb(Mathf.Max(0.001f, now));
            player.PitchScale = Mathf.Lerp(player.PitchScale, pitch, 1 - Mathf.Exp(-step * 2));
            if (now > 0.002f && !player.Playing) player.Play();
            else if (now <= 0.002f && target <= 0 && player.Playing) player.Stop();
        }

        hush = Mathf.Max(0, hush - step);
        var full = hush > 0 ? 0.35f : 1;
        seaLevel = Mathf.MoveToward(seaLevel, wanted is Music.Calm or Music.Chase or Music.Battle ? full : 0, step * 0.5f);
        portLevel = Mathf.MoveToward(portLevel, wanted == Music.Port ? full : 0, step * 0.5f);
        Level(atSea, seaLevel);
        Level(inPort, portLevel);
        if (ending && !wasEpilogue && epilogue.Stream is not null) epilogue.Play();
        // The coda is played once on entry, even if the screen is left open.
        wasEpilogue = ending;
        epilogueLevel = Mathf.MoveToward(epilogueLevel, ending ? 1 : 0, step * 0.8f);
        epilogue.VolumeDb = Mathf.LinearToDb(Mathf.Max(0.001f, epilogueLevel * 0.8f));
        if (epilogueLevel <= 0 && epilogue.Playing) epilogue.Stop();
        for (var i = 0; i < 3; i++)
        {
            // Building up is quicker than dying down.
            var target = (int)wanted == i + 1 ? 1f : 0f;
            parts[i] = Mathf.MoveToward(parts[i], target, step * (wanted == Music.Calm ? 0.28f : 0.6f));
            tune.SetSyncStreamVolume(i, Mathf.LinearToDb(Mathf.Max(0.001f, Mathf.Sin(parts[i] * Mathf.Pi / 2))));
        }
    }

    private static void Level(AudioStreamPlayer player, float level)
    {
        player.VolumeDb = Mathf.LinearToDb(Mathf.Max(0.001f, level * 0.8f));
        if (level > 0 && !player.Playing) player.Play();
        else if (level <= 0 && player.Playing) player.Stop();
    }

    private AudioStream? Stream(string name, bool loop)
    {
        if (streams.TryGetValue(name, out var stream)) return stream;
        var made = AudioStreamOggVorbis.LoadFromFile($"res://audio/{name}.ogg");
        if (made is null) GD.PushWarning($"Could not load res://audio/{name}.ogg. Run tools/audio/build to make it again.");
        else made.Loop = loop;
        return streams[name] = made;
    }
}
