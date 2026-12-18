using GuitarPractice.Audio.Midi;

namespace GuitarPractice.Audio.Tests;

/// <summary>Builds standard MIDI files byte by byte for the tests.</summary>
internal sealed class Smf(int ticksPerQuarter = 480, int format = 1)
{
    private readonly List<byte[]> _tracks = [];

    public Smf Track(params (long Delta, byte[] Bytes)[] events)
    {
        var data = new List<byte>();
        foreach (var (delta, bytes) in events)
        {
            data.AddRange(VarLen(delta));
            data.AddRange(bytes);
        }
        data.AddRange([0x00, 0xFF, 0x2F, 0x00]);
        _tracks.Add([.. data]);
        return this;
    }

    public byte[] Build()
    {
        var file = new List<byte>();
        file.AddRange("MThd"u8.ToArray());
        file.AddRange(BigEndian(6, 4));
        file.AddRange(BigEndian(format, 2));
        file.AddRange(BigEndian(_tracks.Count, 2));
        file.AddRange(BigEndian(ticksPerQuarter, 2));
        foreach (var t in _tracks)
        {
            file.AddRange("MTrk"u8.ToArray());
            file.AddRange(BigEndian(t.Length, 4));
            file.AddRange(t);
        }
        return [.. file];
    }

    public static byte[] Name(string name) => [0xFF, 0x03, (byte)name.Length, .. System.Text.Encoding.ASCII.GetBytes(name)];
    public static byte[] Tempo(double bpm)
    {
        var micro = (int)Math.Round(60_000_000 / bpm);
        return [0xFF, 0x51, 0x03, (byte)(micro >> 16), (byte)(micro >> 8), (byte)micro];
    }
    public static byte[] TimeSig(int numerator, int denominator) => [0xFF, 0x58, 0x04, (byte)numerator, (byte)Math.Log2(denominator), 24, 8];
    public static byte[] On(int channel, int note, int velocity = 100) => [(byte)(0x90 | channel), (byte)note, (byte)velocity];
    public static byte[] Off(int channel, int note) => [(byte)(0x80 | channel), (byte)note, 0];
    public static byte[] Program(int channel, int program) => [(byte)(0xC0 | channel), (byte)program];
    public static byte[] Control(int channel, int controller, int value) => [(byte)(0xB0 | channel), (byte)controller, (byte)value];

    private static byte[] BigEndian(int value, int bytes) => Enumerable.Range(0, bytes).Select(i => (byte)(value >> (8 * (bytes - 1 - i)))).ToArray();

    private static byte[] VarLen(long value)
    {
        var stack = new Stack<byte>();
        stack.Push((byte)(value & 0x7F));
        while ((value >>= 7) > 0) stack.Push((byte)((value & 0x7F) | 0x80));
        return [.. stack];
    }
}

/// <summary>Does nothing; for allocation tests.</summary>
internal sealed class SilentSynth : IMidiSynth
{
    public void Send(int channel, int command, int data1, int data2) { }
    public void Render(Span<float> left, Span<float> right) { left.Clear(); right.Clear(); }
    public void Reset() { }
}

/// <summary>Records what the engine sends and at which output sample.</summary>
internal sealed class FakeSynth : IMidiSynth
{
    private long _rendered;

    public List<(long Sample, int Channel, int Command, int Data1, int Data2)> Sent { get; } = [];
    public List<long> Resets { get; } = [];

    public IEnumerable<(long Sample, int Note)> NoteOns(int channel) =>
        Sent.Where(s => s.Channel == channel && s.Command == 0x90 && s.Data2 > 0).Select(s => (s.Sample, s.Data1));

    public void Send(int channel, int command, int data1, int data2) => Sent.Add((_rendered, channel, command, data1, data2));

    public void Render(Span<float> left, Span<float> right)
    {
        left.Clear();
        right.Clear();
        _rendered += left.Length;
    }

    public void Reset() => Resets.Add(_rendered);
}

public class MidiTests
{
    private const int Rate = 48_000;
    private const int Q = 480; // ticks per quarter
    private static readonly double[] EachLoopNotes = [2.0, 6.0];
    private static readonly double[] EachLoopAccents = [0.0, 4.0];

    /// <summary>
    /// Conductor: 120 BPM 4/4, 60 BPM from bar 3, 3/4 from bar 5. Guitar (ch 0, distortion) plays a quarter note at the
    /// start of every bar for 6 bars; drums (ch 9) a kick on beat 1 of bar 1 and 2; an empty "Notes" track.
    /// </summary>
    private static byte[] Song()
    {
        var conductor = new List<(long, byte[])>
        {
            (0, Smf.Name("Song")), (0, Smf.TimeSig(4, 4)), (0, Smf.Tempo(120)),
            (8 * Q, Smf.Tempo(60)),          // bar 3
            (8 * Q, Smf.TimeSig(3, 4)),      // bar 5
        };
        var guitar = new List<(long, byte[])> { (0, Smf.Name("Lead")), (0, Smf.Program(0, 30)), (0, Smf.Control(0, 7, 100)) };
        long[] barStarts = [0, 4 * Q, 8 * Q, 12 * Q, 16 * Q, 19 * Q];
        long last = 0;
        foreach (var start in barStarts)
        {
            guitar.Add((start - last, Smf.On(0, 64)));
            guitar.Add((Q, Smf.Off(0, 64)));
            last = start + Q;
        }
        return new Smf(Q)
            .Track([.. conductor])
            .Track([.. guitar])
            .Track((0, Smf.Name("Drums")), (0, Smf.On(9, 36)), (Q, Smf.Off(9, 36)), (3 * Q, Smf.On(9, 36)), (Q, Smf.Off(9, 36)))
            .Track((0, Smf.Name("Notes")))
            .Build();
    }

    private static MidiPlayerEngine Engine(MidiSong song, IMidiSynth synth, MidiPlayerSettings? settings = null)
    {
        var engine = new MidiPlayerEngine(Rate, synth);
        if (settings is not null) engine.Settings = settings;
        engine.Load(song);
        return engine;
    }

    private static void Render(MidiPlayerEngine engine, double seconds)
    {
        var buffer = new float[256];
        for (var done = 0; done < seconds * Rate; done += buffer.Length) engine.Render(buffer);
    }

    // ---- Reading ----

    [Fact]
    public void Reads_tracks_instruments_tempo_map_and_bars()
    {
        var song = MidiFileReader.Read(Song());

        Assert.Equal(["Lead", "Drums"], song.Tracks.Select(t => t.Name));                  // the empty track is left out
        Assert.Equal(("Distortion Guitar", false), (song.Tracks[0].Instrument, song.Tracks[0].IsDrums));
        Assert.Equal(("Drums", true, 2), (song.Tracks[1].Instrument, song.Tracks[1].IsDrums, song.Tracks[1].NoteCount));

        Assert.Equal(0.0, song.SecondsAt(0));
        Assert.Equal(4.0, song.SecondsAt(8 * Q), 9);         // 2 bars of 4/4 at 120
        Assert.Equal(12.0, song.SecondsAt(16 * Q), 9);       // + 2 bars at 60
        Assert.Equal(8 * Q, song.TickAt(4.0));
        Assert.Equal(60, song.QuarterBpmAt(5), 6);

        // Bars: 4/4 ×4, then 3/4: starts at 0, 4Q, 8Q, 12Q, 16Q, 19Q; the last note-off (20Q) is inside bar 6.
        Assert.Equal(6, song.BarCount);
        Assert.Equal([0L, 4 * Q, 8 * Q, 12 * Q, 16 * Q, 19 * Q], Enumerable.Range(1, 6).Select(song.BarStartTick));
        Assert.Equal(22 * Q, song.BarEndTick(6));
        Assert.Equal(song.SecondsAt(22 * Q), song.LengthSeconds, 9);
        Assert.Equal((5, 6), (song.BarAt(song.BarStartSeconds(5) + 0.1), song.BarAt(song.LengthSeconds)));
        Assert.Equal((3, 4), (song.TimeSignatureAt(17 * Q).Numerator, song.TimeSignatureAt(17 * Q).Denominator));
    }

    [Fact]
    public void Running_status_and_zero_velocity_note_offs_are_understood()
    {
        // On(60) then, with running status, On(62), then 60 and 62 "on" with velocity 0 (= off).
        var data = new Smf(Q, format: 0).Track(
            (0, [0x90, 60, 100]), (0, [62, 100]), (Q, [60, 0]), (0, [62, 0])).Build();

        var song = MidiFileReader.Read(data);

        Assert.Equal(4, song.Events.Count);
        Assert.Equal([true, true, false, false], song.Events.Select(e => e.IsNoteOn));
        Assert.All(song.Events.Skip(2), e => Assert.True(e.IsNoteOff));
        Assert.Equal((120.0, 4, 4), (song.QuarterBpmAt(0), song.TimeSignatures[0].Numerator, song.TimeSignatures[0].Denominator)); // defaults
        Assert.Equal("Acoustic Grand Piano", song.Tracks.Single().Instrument);
    }

    [Fact]
    public void Bad_files_say_why()
    {
        Assert.Contains("Not a MIDI file", Assert.Throws<InvalidDataException>(() => MidiFileReader.Read("RIFF0000WAVE"u8.ToArray())).Message);
        var smpte = Song();
        smpte[12] = 0xE7; // division with the SMPTE bit
        Assert.Contains("SMPTE", Assert.Throws<InvalidDataException>(() => MidiFileReader.Read(smpte)).Message);
        Assert.Throws<InvalidDataException>(() => MidiFileReader.Read(Song()[..40]));
        var format2 = Song();
        format2[9] = 2;
        Assert.Contains("format 2", Assert.Throws<InvalidDataException>(() => MidiFileReader.Read(format2)).Message);
    }

    [Fact]
    public void Crafted_lengths_and_huge_files_are_handled_cleanly()
    {
        // A header length of ~2 GB used to overflow the read position (IndexOutOfRangeException); now it skips to the end.
        var bogus = Song();
        bogus[4] = 0x7F;
        bogus[5] = bogus[6] = bogus[7] = 0xFF;
        var ex = Record.Exception(() => MidiFileReader.Read(bogus));
        Assert.True(ex is null or InvalidDataException, $"clean result or a clear error, not {ex?.GetType().Name}");

        // Files over the size limit are refused before being read.
        var path = Path.GetTempFileName();
        try
        {
            using (var file = File.OpenWrite(path)) file.SetLength(MidiFileReader.MaxFileBytes + 1);
            Assert.Contains("too large", Assert.Throws<InvalidDataException>(() => MidiFileReader.Read(path)).Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void A_dense_tempo_map_loads_quickly_and_times_every_event()
    {
        // 100,000 tempo changes (one every 10 ticks, as a DAW's tempo automation can write) under 400,000 note events: the
        // old linear tempo lookup took ~30 s here on the UI thread (events x tempo changes); a binary search takes well
        // under a second.
        const int tempoCount = 100_000, noteCount = 200_000;
        var conductor = new List<(long, byte[])>(tempoCount + 2) { (0, Smf.TimeSig(4, 4)) };
        for (var i = 0; i < tempoCount; i++) conductor.Add((i == 0 ? 0 : 10, Smf.Tempo(90 + i % 61)));
        conductor.Add((Q, Smf.TimeSig(3, 4))); // a second signature past the tempo map
        var notes = new List<(long, byte[])>(2 * noteCount);
        for (var i = 0; i < noteCount; i++)
        {
            notes.Add((i == 0 ? 0 : 3, Smf.On(0, 60)));
            notes.Add((2, Smf.Off(0, 60)));
        }
        var bytes = new Smf(Q).Track([.. conductor]).Track([.. notes]).Build();

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var song = MidiFileReader.Read(bytes);
        watch.Stop();
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), $"loading took {watch.Elapsed.TotalSeconds:0.0} s");
        Assert.Equal(2 * noteCount, song.Events.Count);

        // Every event's time = the tempo map walked with a forward cursor (the last change at or before its tick).
        var tempos = song.Tempos;
        double at = 0;
        var t = 0;
        for (var i = 0; i < song.Events.Count; i++)
        {
            var tick = song.Events[i].Tick;
            while (t + 1 < tempos.Count && tempos[t + 1].Tick <= tick)
            {
                at += (tempos[t + 1].Tick - tempos[t].Tick) * tempos[t].MicrosecondsPerQuarter / 1e6 / Q;
                t++;
            }
            Assert.Equal(at + (tick - tempos[t].Tick) * tempos[t].MicrosecondsPerQuarter / 1e6 / Q, song.EventSeconds[i], 6);
        }

        // Seconds -> tick goes back to the same tick, at tempo changes and between them.
        foreach (var tick in new long[] { 0, 1, 9, 10, 11, 12_345, 500_000, 999_990, 999_999, 1_000_000, song.LengthTicks })
            Assert.Equal(tick, song.TickAt(song.SecondsAt(tick)));
        Assert.Equal(0, song.TickAt(0));
        Assert.Equal(4, song.TimeSignatureAt(10L * (tempoCount - 1) + Q - 1).Numerator);
        Assert.Equal(3, song.TimeSignatureAt(10L * (tempoCount - 1) + Q).Numerator);
    }

    [Fact]
    public void Two_tempo_changes_on_the_same_tick_use_the_later_one()
    {
        var song = MidiFileReader.Read(new Smf(Q)
            .Track((0, Smf.Tempo(120)), (4 * Q, Smf.Tempo(30)), (0, Smf.Tempo(60)))
            .Track((0, Smf.On(0, 60)), (8 * Q, Smf.Off(0, 60)))
            .Build());
        Assert.Equal(2.0 + 4.0, song.SecondsAt(8 * Q), 9); // 4 beats at 120, then 4 at 60 (the 30 is overridden)
        Assert.Equal(60, song.QuarterBpmAt(3.0), 9);
    }

    [Fact]
    public void Many_tracks_each_get_their_own_summary()
    {
        // 20,000 one-note tracks: the summary now groups events by track in one pass (it used to filter every event once
        // per track: ~0.6 s here, minutes at the file size limit).
        var smf = new Smf(Q);
        for (var i = 0; i < 20_000; i++) smf.Track((i, Smf.On(i % 9, 60)), (Q, Smf.Off(i % 9, 60)));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var song = MidiFileReader.Read(smf.Build());
        watch.Stop();
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(5), $"loading took {watch.Elapsed.TotalSeconds:0.0} s");
        Assert.Equal(20_000, song.Tracks.Count);
        Assert.All(song.Tracks, track => Assert.Equal(1, track.NoteCount));
        Assert.Equal(19_999, song.Tracks[^1].Index);
    }

    /// <summary>One format-0 track of <paramref name="count"/> program changes, 2 bytes each (running status).</summary>
    private static byte[] DenseFile(int count)
    {
        var body = new byte[3 + 2 * (count - 1) + 4];
        body[0] = 0; body[1] = 0xC0; body[2] = 0; // delta 0, program change on channel 0
        for (var i = 1; i < count; i++) { body[1 + 2 * i] = 1; body[2 + 2 * i] = (byte)(i % 128); } // delta 1, program
        body[^4] = 0; body[^3] = 0xFF; body[^2] = 0x2F; body[^1] = 0; // end of track
        byte[] header = [.. "MThd"u8, 0, 0, 0, 6, 0, 0, 0, 1, 0x01, 0xE0, .. "MTrk"u8,
            (byte)(body.Length >> 24), (byte)(body.Length >> 16), (byte)(body.Length >> 8), (byte)body.Length];
        return [.. header, .. body];
    }

    [Fact]
    public void A_file_with_too_many_events_is_refused_and_one_at_the_limit_loads()
    {
        var atLimit = MidiFileReader.Read(DenseFile(MidiFileReader.MaxEvents));
        Assert.Equal(MidiFileReader.MaxEvents, atLimit.Events.Count);

        var ex = Assert.Throws<InvalidDataException>(() => MidiFileReader.Read(DenseFile(MidiFileReader.MaxEvents + 1)));
        Assert.Contains("too many for the player", ex.Message);
    }

    [Fact]
    public void Too_large_data_is_refused_before_it_is_parsed()
    {
        // Zeros aren't a MIDI file: the size check has to come first for "too large" to be the answer.
        var ex = Assert.Throws<InvalidDataException>(() => MidiFileReader.Read(new byte[MidiFileReader.MaxFileBytes + 1]));
        Assert.Contains("too large", ex.Message);
        Assert.Contains("limit is 4 MB", ex.Message);
    }

    [Fact]
    public void Loading_the_densest_allowed_file_stays_within_memory()
    {
        // MaxEvents 2-byte events (~2 MB): the most a file can expand to. The old tuple sort allocated ~80x the file size
        // (a 16 MB file took ~1.3 GB); the merge needs the event list, one merged copy and the event times.
        var bytes = DenseFile(MidiFileReader.MaxEvents);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var song = MidiFileReader.Read(bytes);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(MidiFileReader.MaxEvents, song.Events.Count);
        Assert.True(allocated < 100L * 1024 * 1024, $"loading allocated {allocated / 1048576.0:0} MB");
    }

    [Fact]
    public void Tracks_merge_in_time_order_with_ties_in_file_order()
    {
        // Eight tracks of controller messages on few distinct ticks (lots of ties), each event numbered within its track.
        var random = new Random(1234);
        var expected = new List<(long Tick, int Track, int Seq)>(); // file order
        var smf = new Smf(Q);
        for (var t = 0; t < 8; t++)
        {
            var events = new List<(long, byte[])>();
            long tick = 0;
            for (var seq = 0; seq < 400 + random.Next(200); seq++)
            {
                var delta = random.Next(4) == 0 ? random.Next(1, 3) : 0; // mostly the same tick as the previous event
                tick += delta;
                events.Add((delta, Smf.Control(t, seq / 128, seq % 128)));
                expected.Add((tick, t, seq));
            }
            smf.Track([.. events]);
        }
        var song = MidiFileReader.Read(smf.Build());

        var want = expected.OrderBy(e => e.Tick).ToList(); // LINQ OrderBy is stable: ties keep the file order
        var got = song.Events.Select(e => (e.Tick, e.Track, Seq: e.Data1 * 128 + e.Data2)).ToList();
        Assert.Equal(want, got);
        for (var i = 0; i < got.Count; i++)
            Assert.Equal(song.SecondsAt(got[i].Tick), song.EventSeconds[i], 12);
    }

    // ---- Playing ----

    [Fact]
    public void Notes_play_at_their_time_and_follow_the_tempo_map()
    {
        var synth = new FakeSynth();
        var engine = Engine(MidiFileReader.Read(Song()), synth);
        engine.Play();
        Render(engine, 15);

        var guitar = synth.NoteOns(0).Select(n => n.Sample).ToList();
        double[] expected = [0, 2, 4, 8, 12, 15]; // bar starts in seconds
        Assert.Equal(expected.Length, guitar.Count);
        for (var i = 0; i < expected.Length; i++)
            Assert.InRange(guitar[i], expected[i] * Rate - MidiPlayerEngine.BlockSize, expected[i] * Rate + MidiPlayerEngine.BlockSize);
        Assert.Contains(synth.Sent, s => s is { Channel: 0, Command: 0xC0, Data1: 30 }); // program change sent
    }

    [Fact]
    public void Half_speed_doubles_the_time_without_touching_pitch()
    {
        var synth = new FakeSynth();
        var engine = Engine(MidiFileReader.Read(Song()), synth, new MidiPlayerSettings(Speed: 0.5));
        engine.Play();
        Render(engine, 9);

        var guitar = synth.NoteOns(0).ToList();
        Assert.InRange(guitar[2].Sample, 8.0 * Rate - 64, 8.0 * Rate + 64); // bar 3 at 4 s → 8 s
        Assert.All(guitar, n => Assert.Equal(64, n.Note));
    }

    [Fact]
    public void Muted_tracks_stay_silent_and_solo_mutes_the_rest()
    {
        var song = MidiFileReader.Read(Song());

        var muted = new FakeSynth();
        var engine = Engine(song, muted, new MidiPlayerSettings(Muted: 0b01)); // Lead muted
        engine.Play();
        Render(engine, 3);
        Assert.Empty(muted.NoteOns(0));
        Assert.Equal(2, muted.NoteOns(9).Count());

        var solo = new FakeSynth();
        engine = Engine(song, solo, new MidiPlayerSettings(Soloed: 0b01)); // Lead soloed → drums silent
        engine.Play();
        Render(engine, 3);
        Assert.Empty(solo.NoteOns(9));
        Assert.Equal(2, solo.NoteOns(0).Count());
    }

    [Fact]
    public void Muting_mid_note_releases_the_held_note()
    {
        var synth = new FakeSynth();
        var engine = Engine(MidiFileReader.Read(Song()), synth);
        engine.Play();
        Render(engine, 0.1);                       // Lead's first note is sounding
        engine.Settings = new MidiPlayerSettings(Muted: 0b01);
        Render(engine, 0.05);

        Assert.Contains(synth.Sent, s => s is { Channel: 0, Command: 0x80, Data1: 64 } && s.Sample < 0.2 * Rate);
    }

    [Fact]
    public void Seeking_restores_instruments_without_replaying_old_notes()
    {
        var synth = new FakeSynth();
        var engine = Engine(MidiFileReader.Read(Song()), synth);
        engine.Seek(5.0);
        engine.Play();
        Render(engine, 0.1);

        var afterReset = synth.Sent.Where(s => s.Sample >= synth.Resets[^1]).ToList();
        Assert.Contains(afterReset, s => s is { Command: 0xC0, Data1: 30 });   // program chased
        Assert.Contains(afterReset, s => s is { Command: 0xB0, Data1: 7 });    // volume chased
        Assert.DoesNotContain(afterReset, s => s.Command == 0x90);              // no old notes, and none due yet (next at 8 s)
        Assert.InRange(engine.Position, 5.0, 5.2);
    }

    [Fact]
    public void A_bar_loop_jumps_back_and_keeps_playing()
    {
        var song = MidiFileReader.Read(Song());
        var synth = new FakeSynth();
        var engine = Engine(song, synth, new MidiPlayerSettings(LoopEnabled: true, LoopFromBar: 2, LoopToBar: 2)); // bar 2 = 2–4 s
        engine.Seek(song.BarStartSeconds(2));
        engine.Play();
        Render(engine, 6.5);

        var guitar = synth.NoteOns(0).Select(n => n.Sample / (double)Rate).ToList();
        Assert.Equal(4, guitar.Count);                       // bar 2's note at 0, 2, 4, 6 s of playback
        Assert.All(guitar.Zip(new[] { 0.0, 2, 4, 6 }), p => Assert.InRange(p.First, p.Second - 0.01, p.Second + 0.01));
        Assert.True(engine.IsPlaying);
        Assert.InRange(engine.Position, 2.0, 4.0);
    }

    [Fact]
    public void Count_in_clicks_one_bar_then_the_song_starts()
    {
        var synth = new FakeSynth();
        var engine = Engine(MidiFileReader.Read(Song()), synth, new MidiPlayerSettings(CountIn: true, Muted: 0b10)); // drums muted
        engine.Play();
        Render(engine, 0.1);
        Assert.True(engine.IsCountingIn);
        Render(engine, 2.2);

        var clicks = synth.NoteOns(9).ToList();
        Assert.Equal([MidiPlayerEngine.CountInAccentNote, MidiPlayerEngine.CountInNote, MidiPlayerEngine.CountInNote, MidiPlayerEngine.CountInNote],
            clicks.Select(c => c.Note));
        Assert.All(clicks.Select((c, i) => (c.Sample, i)), c => Assert.InRange(c.Sample, c.i * 0.5 * Rate - 64, c.i * 0.5 * Rate + 64)); // 120 BPM
        var first = synth.NoteOns(0).First().Sample;
        Assert.InRange(first, 2.0 * Rate - 64, 2.0 * Rate + 128);                // after 4 beats of 0.5 s
        Assert.False(engine.IsCountingIn);
    }

    [Fact]
    public void Count_in_before_every_loop_pass_when_asked()
    {
        var song = MidiFileReader.Read(Song());
        List<double> GuitarTimes(bool eachLoop, out List<double> accents)
        {
            var synth = new FakeSynth();
            var engine = Engine(song, synth, new MidiPlayerSettings(LoopEnabled: true, LoopFromBar: 2, LoopToBar: 2, CountIn: true,
                CountInEachLoop: eachLoop)); // bar 2 = 2 s; count-in = 4 beats of 0.5 s
            engine.Seek(song.BarStartSeconds(2));
            engine.Play();
            Render(engine, 7.5);
            accents = [.. synth.NoteOns(9).Where(n => n.Note == MidiPlayerEngine.CountInAccentNote).Select(n => n.Sample / (double)Rate)];
            return [.. synth.NoteOns(0).Select(n => n.Sample / (double)Rate)];
        }

        var each = GuitarTimes(eachLoop: true, out var eachAccents);
        Assert.Equal(2, each.Count);                                       // count-in, bar, count-in, bar
        Assert.All(each.Zip(EachLoopNotes), p => Assert.InRange(p.First, p.Second - 0.01, p.Second + 0.01));
        Assert.All(eachAccents.Zip(EachLoopAccents), p => Assert.InRange(p.First, p.Second - 0.01, p.Second + 0.01));
        Assert.Equal(2, eachAccents.Count);

        var once = GuitarTimes(eachLoop: false, out var onceAccents);
        Assert.Equal(3, once.Count);                                       // count-in once, then the bar at 2, 4, 6 s
        Assert.Single(onceAccents);
    }

    [Fact]
    public void Count_in_reports_the_beat_it_is_on()
    {
        var engine = Engine(MidiFileReader.Read(Song()), new FakeSynth(), new MidiPlayerSettings(CountIn: true));
        engine.Play();
        Render(engine, 0.1);
        Assert.Equal(1, engine.CountInBeat);
        Render(engine, 0.6);                                               // 0.7 s: beat 2 (0.5–1 s)
        Assert.Equal(2, engine.CountInBeat);
        Render(engine, 1.5);
        Assert.Equal(0, engine.CountInBeat);                               // the song is playing
    }

    [Fact]
    public void A_track_volume_scales_its_channel_volume_including_the_files_own_changes()
    {
        var synth = new FakeSynth();
        var engine = Engine(MidiFileReader.Read(Song()), synth, new MidiPlayerSettings(TrackVolumes: [0.5f, 1f]));
        engine.Play();
        Render(engine, 0.1);
        IEnumerable<(long Sample, int Value)> Volumes(int channel) =>
            synth.Sent.Where(s => s.Channel == channel && s is { Command: 0xB0, Data1: 7 }).Select(s => (s.Sample, s.Data2));

        Assert.NotEmpty(Volumes(0));
        Assert.All(Volumes(0), v => Assert.Equal(50, v.Value));            // the file's CC 7 = 100, at 50 %
        Assert.Empty(Volumes(9));                                          // drums untouched

        engine.Settings = new MidiPlayerSettings(TrackVolumes: [0.25f, 1f]);
        Render(engine, 0.05);
        Assert.Equal(25, Volumes(0).Last().Value);                         // follows the slider while playing

        engine.Seek(5.0);                                                  // chase replays the file's CC 7, scaled
        Render(engine, 0.05);
        Assert.Equal(25, Volumes(0).Last().Value);
    }

    [Fact]
    public void The_count_in_is_at_full_level_even_when_the_drum_track_is_turned_down()
    {
        var synth = new FakeSynth();
        var engine = Engine(MidiFileReader.Read(Song()), synth, new MidiPlayerSettings(CountIn: true, TrackVolumes: [1f, 0.2f]));
        engine.Play();
        Render(engine, 2.5);

        var drums = synth.Sent.Where(s => s.Channel == 9 && s is { Command: 0xB0, Data1: 7 }).ToList();
        Assert.Single(drums);
        Assert.Equal(20, drums[0].Data2);                                  // turned down once the song starts
        Assert.InRange(drums[0].Sample, 2.0 * Rate - 64, 2.0 * Rate + 128);
    }

    [Fact]
    public void Bar_and_beat_follow_the_time_signature()
    {
        var song = MidiFileReader.Read(Song());
        Assert.Equal(new BarBeat(1, 2, 4), song.BarBeatAt(0.6));           // 120 BPM: beats of 0.5 s
        Assert.Equal(new BarBeat(2, 1, 4), song.BarBeatAt(2.0));
        Assert.Equal(new BarBeat(5, 2, 3), song.BarBeatAt(13.5));          // 3/4 at 60 BPM from 12 s
        Assert.Equal(new BarBeat(1, 1, 4), song.BarBeatAt(-1));
    }

    [Fact]
    public void Pause_releases_notes_and_play_resumes_where_it_was()
    {
        var synth = new FakeSynth();
        var engine = Engine(MidiFileReader.Read(Song()), synth);
        engine.Play();
        Render(engine, 1.0);
        engine.Pause();
        Render(engine, 1.0);
        var paused = engine.Position;
        Assert.InRange(paused, 0.99, 1.01);
        Assert.Contains(synth.Sent, s => s is { Command: 0xB0, Data1: 123 });   // all notes off
        Assert.False(engine.IsPlaying);

        engine.Play();
        Render(engine, 1.1);
        Assert.InRange(synth.NoteOns(0).ElementAt(1).Sample, 3.0 * Rate - 64, 3.0 * Rate + 64); // bar 2 (2 s of song) after 1 s paused
    }

    [Fact]
    public void Playback_stops_at_the_end()
    {
        var song = MidiFileReader.Read(Song());
        var synth = new FakeSynth();
        var engine = Engine(song, synth);
        engine.Seek(song.LengthSeconds - 0.5);
        engine.Play();
        Render(engine, 1);
        Assert.False(engine.IsPlaying);

        engine.Play();                     // at the end: Play starts over
        Render(engine, 0.05);
        Assert.True(engine.IsPlaying);
        Assert.InRange(engine.Position, 0, 0.1);
    }

    // ---- Click ----

    /// <summary>Renders <paramref name="seconds"/> through a silent synth: the output is the click alone.</summary>
    private static float[] ClickOutput(MidiPlayerSettings settings, double seconds)
    {
        var engine = Engine(MidiFileReader.Read(Song()), new SilentSynth(), settings);
        engine.Play();
        var output = new float[(int)(seconds * Rate)];
        for (var done = 0; done < output.Length; done += 256) engine.Render(output.AsSpan(done, Math.Min(256, output.Length - done)));
        return output;
    }

    /// <summary>Each click: start (seconds) and peak. A click starts after 0.1 s of silence.</summary>
    private static List<(double Seconds, float Peak)> Clicks(float[] output)
    {
        var clicks = new List<(double, float)>();
        var quiet = Rate; // samples of silence so far (the start counts as silence)
        for (var i = 0; i < output.Length; i++)
        {
            if (output[i] == 0) { quiet = Math.Min(quiet + 1, Rate); continue; }
            if (quiet > Rate / 10) clicks.Add((Math.Max(0, i - 1) / (double)Rate, 0f)); // the attack's first sample is 0
            quiet = 0;
            clicks[^1] = (clicks[^1].Item1, Math.Max(clicks[^1].Item2, Math.Abs(output[i])));
        }
        return clicks;
    }

    [Fact]
    public void Click_follows_the_tempo_changes_and_time_signatures_with_each_bar_accented()
    {
        var clicks = Clicks(ClickOutput(new MidiPlayerSettings(Click: true), 18.5));

        // Song(): bars 1–2 at 120 BPM 4/4 (0.5 s beats), bars 3–4 at 60 BPM (1 s beats), bars 5–6 in 3/4 at 60 BPM.
        double[] expected = [0, 0.5, 1, 1.5, 2, 2.5, 3, 3.5, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17];
        Assert.Equal(expected.Length, clicks.Count);
        for (var i = 0; i < expected.Length; i++) Assert.Equal(expected[i], clicks[i].Seconds, 0.0001); // within 5 samples

        double[] downbeats = [0, 2, 4, 8, 12, 15];
        var accent = clicks.Where(c => downbeats.Any(d => Math.Abs(d - c.Seconds) < 0.001)).Select(c => c.Peak).ToList();
        var other = clicks.Where(c => !downbeats.Any(d => Math.Abs(d - c.Seconds) < 0.001)).Select(c => c.Peak).ToList();
        Assert.Equal(downbeats.Length, accent.Count);
        Assert.True(accent.Min() > other.Max(), $"accents {accent.Min()} vs beats {other.Max()}");
    }

    [Fact]
    public void Click_follows_the_speed()
    {
        var clicks = Clicks(ClickOutput(new MidiPlayerSettings(Click: true, Speed: 0.5), 4.5));
        Assert.Equal([0.0, 1, 2, 3, 4], clicks.Select(c => Math.Round(c.Seconds, 3)));
    }

    [Fact]
    public void Click_restarts_on_the_loop_downbeat_after_the_count_in()
    {
        // Loop bar 2 (2–4 s at 120 BPM) with a count-in before every pass: the song reaches 4 s, counts in for 2 s, and
        // the loop's downbeat clicks at 6 s output time.
        var settings = new MidiPlayerSettings(Click: true, LoopEnabled: true, LoopFromBar: 2, LoopToBar: 2, CountIn: true, CountInEachLoop: true);
        var clicks = Clicks(ClickOutput(settings, 8.6));
        // The first count-in (0–2 s) goes through the synth, so the click starts with the song at 2 s.
        Assert.Equal([2.0, 2.5, 3, 3.5, 4, 4.5, 5, 5.5, 8, 8.5], clicks.Select(c => Math.Round(c.Seconds, 3)));
    }

    [Fact]
    public void Click_volume_is_its_own_and_off_is_silent()
    {
        Assert.All(ClickOutput(new MidiPlayerSettings(Click: false), 2), s => Assert.Equal(0f, s));
        var loud = Clicks(ClickOutput(new MidiPlayerSettings(Click: true, ClickVolume: 0.6f, Volume: 0f), 1)); // song volume 0
        var quiet = Clicks(ClickOutput(new MidiPlayerSettings(Click: true, ClickVolume: 0.3f), 1));
        Assert.Equal(2, loud.Count);
        Assert.Equal(0.5, quiet[1].Peak / loud[1].Peak, 0.01);
    }

    [Fact]
    public void Render_does_not_allocate()
    {
        // A synth that records nothing (FakeSynth's growing lists would be the only allocations).
        var engine = Engine(MidiFileReader.Read(Song()), new SilentSynth(), new MidiPlayerSettings(LoopEnabled: true, LoopFromBar: 5, LoopToBar: 6, CountIn: true,
            CountInEachLoop: true, TrackVolumes: [0.5f, 0.3f], Click: true)); // incl. the last bar, loop count-ins, scaled volumes, the click
        engine.Play();
        var buffer = new float[256];
        Allocations.AssertNone(() => engine.Render(buffer));
    }

    [Fact]
    public void A_play_counts_as_taken_only_once_the_audio_thread_has_run()
    {
        // Until the stream calls back, the state is from before the Play: the window must not read it as "ended".
        var engine = Engine(MidiFileReader.Read(Song()), new SilentSynth());
        Assert.Equal(0, engine.PlaysTaken);
        engine.Play();
        Assert.Equal((0, false), (engine.PlaysTaken, engine.IsPlaying)); // no callback yet
        Render(engine, 0.01);
        Assert.Equal((1, true), (engine.PlaysTaken, engine.IsPlaying));

        engine.Play(); // already playing: still counted, so the window doesn't wait forever
        Render(engine, 0.01);
        Assert.Equal((2, true), (engine.PlaysTaken, engine.IsPlaying));

        engine.Pause();
        Render(engine, 0.01);
        Assert.Equal((2, false), (engine.PlaysTaken, engine.IsPlaying));
    }

    [Fact]
    public void Settings_are_normalised()
    {
        var s = new MidiPlayerSettings(Speed: 9, LoopFromBar: 0, LoopToBar: -3, Volume: 4, ClickVolume: -1).Normalized();
        Assert.Equal((MidiPlayerSettings.MaxSpeed, 1, 1, MidiPlayerSettings.MaxVolume, 0f), (s.Speed, s.LoopFromBar, s.LoopToBar, s.Volume, s.ClickVolume));
        Assert.True(new MidiPlayerSettings(Muted: 0b10).IsSilenced(1));
        Assert.False(new MidiPlayerSettings(Muted: 0b10, Soloed: 0b10).IsSilenced(1));   // solo wins
    }

    [Fact]
    public void The_soft_limiter_is_linear_below_the_knee_and_never_exceeds_full_scale()
    {
        Assert.Equal(0.5f, MidiPlayerEngine.SoftLimit(0.5f));
        Assert.Equal(-0.7f, MidiPlayerEngine.SoftLimit(-0.7f));
        float[] loud = [0.8f, 1f, 2f, 10f, 1000f];
        Assert.All(loud, x => Assert.InRange(MidiPlayerEngine.SoftLimit(x), 0.7f, 1f));
        Assert.Equal(loud.Select(MidiPlayerEngine.SoftLimit).Order(), loud.Select(MidiPlayerEngine.SoftLimit)); // monotonic
        Assert.Equal(-MidiPlayerEngine.SoftLimit(3f), MidiPlayerEngine.SoftLimit(-3f));
    }

    // ---- The real SoundFont ----

    [Fact]
    public void The_bundled_soundfont_plays_a_note_in_tune()
    {
        var path = FindSoundFont();
        var synth = new SoundFontSynth(path, Rate);
        var song = MidiFileReader.Read(new Smf(Q, 0).Track((0, Smf.Program(0, 24)), (0, Smf.On(0, 57)), (4 * Q, Smf.Off(0, 57))).Build()); // A3 nylon guitar
        var engine = new MidiPlayerEngine(Rate, synth);
        engine.Load(song);
        engine.Play();

        var audio = new float[Rate];
        for (var i = 0; i < audio.Length; i += 256) engine.Render(audio.AsSpan(i, Math.Min(256, audio.Length - i)));

        Assert.True(audio.Max(Math.Abs) > 0.1f, "too quiet"); // one note at 100 %: clearly audible (was 0.02 before the gain change)
        var yin = new YinPitchDetector(Rate);
        var (note, cents) = Pitch.Nearest(yin.Detect(audio.AsSpan(Rate / 4, yin.RequiredSamples)).Hz);
        Assert.Equal(57, note);
        Assert.InRange(cents, -10, 10);
    }

    [Fact]
    public void Song_gain_brings_a_lone_riff_and_a_full_band_to_about_the_same_level()
    {
        var path = FindSoundFont();
        // A one-instrument riff (8ths on one guitar) and a band (the same riff + bass + drums + a second guitar).
        var riff = new List<(long, byte[])> { (0, Smf.Program(0, 30)) };
        for (var i = 0; i < 32; i++) { riff.Add((i == 0 ? 0 : Q / 2, Smf.On(0, 52))); riff.Add((Q / 2, Smf.Off(0, 52))); }
        var lone = MidiFileReader.Read(new Smf(Q, 0).Track([.. riff]).Build());
        var bandSong = new Smf(Q);
        bandSong.Track([.. riff]);
        foreach (var (ch, program, note) in new[] { (1, 30, 59), (2, 33, 40) })
        {
            var t = new List<(long, byte[])> { (0, Smf.Program(ch, program)) };
            for (var i = 0; i < 32; i++) { t.Add((i == 0 ? 0 : Q / 2, Smf.On(ch, note))); t.Add((Q / 2, Smf.Off(ch, note))); }
            bandSong.Track([.. t]);
        }
        var drums = new List<(long, byte[])>();
        for (var i = 0; i < 32; i++) { drums.Add((i == 0 ? 0 : Q / 2, Smf.On(9, i % 2 == 0 ? 36 : 38))); drums.Add((Q / 2, Smf.Off(9, i % 2 == 0 ? 36 : 38))); }
        bandSong.Track([.. drums]);
        var band = MidiFileReader.Read(bandSong.Build());

        double LoudestDb(MidiSong song, float gain)
        {
            var engine = new MidiPlayerEngine(Rate, new SoundFontSynth(path, Rate)) { Settings = new MidiPlayerSettings(SongGain: gain) };
            engine.Load(song);
            engine.Play();
            var audio = new float[Rate * 8];
            for (var i = 0; i < audio.Length; i += 1024) engine.Render(audio.AsSpan(i, Math.Min(1024, audio.Length - i)));
            var loudest = 0.0;
            for (var s = 0; s + Rate <= audio.Length; s += Rate)
                loudest = Math.Max(loudest, Math.Sqrt(audio.AsSpan(s, Rate).ToArray().Average(x => (double)x * x)));
            return 20 * Math.Log10(loudest);
        }

        var loneGain = MidiLevel.SongGain(lone, new SoundFontSynth(path, Rate), Rate)!.Value;
        var bandGain = MidiLevel.SongGain(band, new SoundFontSynth(path, Rate), Rate)!.Value;
        Assert.True(loneGain > bandGain, $"the lone riff gets more gain ({loneGain}) than the band ({bandGain})");
        var before = LoudestDb(band, 1) - LoudestDb(lone, 1);
        var after = LoudestDb(band, bandGain) - LoudestDb(lone, loneGain);
        Assert.True(before > 4, $"the band is clearly louder uncorrected ({before:0.0} dB)");
        Assert.InRange(after, -2.0, 2.0); // within 2 dB once corrected (the soft limiter shaves the loudest)
        Assert.InRange(LoudestDb(lone, loneGain), MidiLevel.TargetDb - 2, MidiLevel.TargetDb + 1);
    }

    [Fact]
    public void Song_gain_is_bounded_ignores_silence_and_stops_when_cancelled()
    {
        Assert.Equal(1f, MidiLevel.GainFor(0));                                  // nothing playing: leave it
        Assert.Equal(MidiLevel.MaxGain, MidiLevel.GainFor(Math.Pow(10, -60 / 20.0))); // very quiet: at most +18 dB
        Assert.Equal(MidiLevel.MinGain, MidiLevel.GainFor(1));                    // already hot: at most −6 dB
        Assert.Equal(1f, MidiLevel.GainFor(Math.Pow(10, MidiLevel.TargetDb / 20)), 3);

        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        Assert.Null(MidiLevel.SongGain(MidiFileReader.Read(Song()), new FakeSynth(), Rate, cancel.Token));
        Assert.Equal(1f, MidiLevel.SongGain(MidiFileReader.Read(Song()), new SilentSynth(), Rate));  // silent synth: no change
        Assert.Equal(MidiLevel.MaxGain, new MidiPlayerSettings(SongGain: 100).Normalized().SongGain);
        Assert.Equal(1f, new MidiPlayerSettings(SongGain: float.NaN).Normalized().SongGain);
    }

    [Fact]
    public void Song_gain_scales_the_output_and_glides_to_a_new_value()
    {
        var synth = new ConstantSynth(0.05f);                                     // L + R = 0.1, well under the limiter
        var engine = new MidiPlayerEngine(Rate, synth) { Settings = new MidiPlayerSettings() };
        var buffer = new float[256];
        engine.Render(buffer);
        Assert.Equal(0.1f * MidiPlayerEngine.MixGain, buffer[^1], 4);
        engine.Settings = new MidiPlayerSettings(SongGain: 2f);
        engine.Render(buffer);
        Assert.True(buffer[0] < 0.2f * MidiPlayerEngine.MixGain * 0.99f, "no jump: the first sample is still on the way");
        Assert.Equal(0.2f * MidiPlayerEngine.MixGain, buffer[^1], 4);              // there by the end of the block
        for (var i = 1; i < buffer.Length; i++) Assert.True(buffer[i] >= buffer[i - 1]);
    }

    private sealed class ConstantSynth(float value) : IMidiSynth
    {
        public void Send(int channel, int command, int data1, int data2) { }
        public void Render(Span<float> left, Span<float> right) { left.Fill(value); right.Fill(value); }
        public void Reset() { }
    }

    private static string FindSoundFont()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "src", "GuitarPractice.App", "Assets", "SoundFont", "GeneralUser-GS.sf2");
            if (File.Exists(candidate)) return candidate;
        }
        throw new FileNotFoundException("GeneralUser-GS.sf2 not found above the test directory");
    }
}
