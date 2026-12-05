namespace GuitarPractice.Infrastructure;

/// <summary>
/// Plain-language explanations of the built-in exercises (what it is, why, how to start), for players who don't know
/// the terms yet. Kept in code, not in the database: the seeded Notes stay as the user's own practice notes (editable),
/// these can be reworded in any release without a migration, and they apply only to built-in IDs (category * 100 + n,
/// see <c>BuiltInData</c>). A test checks that every built-in has one.
/// </summary>
public static class ExerciseDescriptions
{
    /// <summary>The explanation for a built-in subcategory, or null (user-created items, songs).</summary>
    public static string? For(int subcategoryId) => All.GetValueOrDefault(subcategoryId);

    internal static readonly IReadOnlyDictionary<int, string> All = new Dictionary<int, string>
    {
        // ---- Warmup ----
        [101] = "A finger warm-up, not a tune. Put one finger on each of four frets in a row (first finger on fret 1, " +
                "second on fret 2, and so on), play them in order on every string, then come back down. Pick " +
                "down-up-down-up and keep every note the same volume and length.",
        [102] = "The 1-2-3-4 warm-up with the fingers in a different order, such as 1-3-2-4 or 1-4-2-3. There are 24 " +
                "orders; do two or three a day. Mixing the order trains fingers that don't like working together, " +
                "especially the third and fourth.",
        [103] = "Your fingers \"walk\" across the strings in pairs, like a spider: two stay on one string while the " +
                "other two move to the next. It builds finger independence. Keep the fingers you aren't using close to " +
                "the strings.",
        [104] = "Only your picking hand works here: pick open strings (nothing fretted) in steady rhythms, two, then " +
                "three, then four notes per click. It warms up the wrist and teaches even picking before the fretting " +
                "hand gets involved.",
        [105] = "Gentle reaches to loosen the fretting hand. Start high on the neck, where the frets are close " +
                "together, spread your fingers over a few frets, and move lower as the hand relaxes. Stretch, don't " +
                "strain: stop if anything hurts.",
        [106] = "Play a scale you know (the minor pentatonic is a good start) slowly up and down, in every place you " +
                "know it on the neck. The aim is clean notes, not speed: every note should ring clearly with no buzz.",

        // ---- Alternate picking ----
        [201] = "Alternate picking means always switching direction: down, up, down, up. Here you do it on one string, " +
                "four notes per click, then in short very fast bursts (tremolo picking). Keep the motion small and the " +
                "pick just touching the string.",
        [202] = "When alternate picking moves to another string, the pick goes either between the two strings " +
                "(\"inside\") or around the outside of them (\"outside\"). These short two-string patterns practise " +
                "each kind, so string changes stop tripping you up.",
        [203] = "Instead of running a scale straight up, play it in small repeating groups: three notes, then start " +
                "one note higher and play three again (1-2-3, 2-3-4, 3-4-5 …). Sequences make scales sound musical. " +
                "Lean on the first note of each group.",
        [204] = "The pentatonic scale (five notes, the backbone of rock and blues solos) has two notes on each string " +
                "in its usual shapes. With alternate picking every string change is then the same \"outside\" move, so " +
                "this is the place to make it smooth.",
        [205] = "\"3nps\" means three notes per string: scale shapes that put exactly three notes on every string, " +
                "which keeps fast runs even. Play the major or minor scale this way across the neck, picking down-up " +
                "the whole way.",
        [206] = "Play scale notes in groups of five, six or seven while the click keeps a steady beat, so the groups " +
                "don't line up with the beat. Accent the first note of each group. It builds control and makes your " +
                "lines less predictable.",
        [207] = "A pedal tone is one note you keep coming back to (often an open string) while the other notes move " +
                "around it, as in many metal and classical-style riffs. Alternate between the fixed note and the " +
                "moving line.",
        [208] = "Play a series of notes as fast as you can play them cleanly, then stop and relax. Short bursts above " +
                "your comfortable speed teach your hands what fast feels like without building tension. Rest between " +
                "bursts.",

        // ---- Economy picking ----
        [301] = "Economy picking is alternate picking with a shortcut: when you change strings, the pick keeps going " +
                "in the direction it's already moving instead of turning back, in a sweeping motion. Practise " +
                "three-notes-per-string scales this way.",
        [302] = "Short patterns on two neighbouring strings with an odd number of notes on each, so every string " +
                "change becomes one smooth pick stroke through both strings. The easiest way to get the feel of " +
                "economy picking.",
        [303] = "Groups of five pentatonic notes that make the pick change direction in different places. These " +
                "sequences typically involve playing the five notes in non-stepwise patterns, such as 1-2-3-5-4, " +
                "1-3-2-4-5, or 2-3-4-5-1.",
        [304] = "An arpeggio is a chord played one note at a time. Run arpeggios with one or two notes per string, " +
                "letting the pick glide in the direction of travel whenever it changes strings.",
        [305] = "Mix two techniques in one line: a swept arpeggio (one smooth stroke across the strings) and a picked " +
                "scale run. The aim is that the switch between them doesn't show in the timing or the sound.",

        // ---- Sweep picking ----
        [401] = "Sweep picking plays an arpeggio (a chord's notes one at a time) by dragging the pick across the " +
                "strings in one motion, like a slow strum where each note sounds on its own. Start with three-note " +
                "chord shapes on the top three strings, and keep the other strings quiet.",
        [402] = "Sweep arpeggios over four strings using 7th chords, which have four different notes and a richer " +
                "sound (major 7, minor 7, dominant 7 and half-diminished). Listen for each chord's character as you " +
                "sweep it.",
        [403] = "Bigger sweeps across five strings, starting from a note on the A string. At the top, add the last " +
                "note with a pull-off or a tap, then sweep back down.",
        [404] = "Full sweeps across all six strings from a note on the low E string. Each note must sound on its own: " +
                "if it sounds like a strummed chord, slow down and play each note cleanly.",
        [405] = "When two neighbouring notes of an arpeggio are on the same fret, one finger plays both by rolling " +
                "from one string to the next. Practise the roll so the two notes never ring together.",
        [406] = "Sweep an arpeggio up, then tap a higher note on the fretboard with a finger of your picking hand. It " +
                "reaches further up than the fretting hand can.",
        [407] = "Play a different arpeggio for each chord of a progression (a series of chords, such as Am-F-C-G), " +
                "changing in time with the click. This is how sweep picking is used in real music.",

        // ---- Legato ----
        [501] = "Legato means smooth: you pick only the first note and sound the rest by hammering a finger down " +
                "(hammer-on) or pulling it off the string (pull-off). Run three-notes-per-string scales this way and " +
                "make the unpicked notes as loud as the picked one.",
        [502] = "A trill is two notes alternated as fast as possible with hammer-ons and pull-offs. Keep one going for " +
                "a minute with each pair of fingers. It builds fretting-hand strength and stamina, especially in the " +
                "weaker fingers.",
        [503] = "Start a note on a new string by hammering a finger onto it, without picking at all. It takes a firm, " +
                "accurate finger and is a big part of smooth legato lines.",
        [504] = "Scale sequences (small repeating groups of notes) played mostly with hammer-ons and pull-offs, " +
                "sliding one finger to move to a new position on the neck.",
        [505] = "Licks that pull off from a fretted note to the open string. Pull the finger slightly down as it " +
                "leaves, almost plucking the string, so the open note is loud.",
        [506] = "Slide one finger along a string to move to another part of the neck while the note keeps sounding. " +
                "Practise moving between scale positions this way without breaking the rhythm.",
        [507] = "Tapping uses a finger of your picking hand to hammer notes onto the fretboard. Start with the basic " +
                "three-note cell (tap, pull-off, hammer-on), then move the tapped note around to make arpeggios.",

        // ---- Bending & vibrato ----
        [601] = "A bend pushes the string up or down to raise the note's pitch. Bend by a half step (one fret's " +
                "worth), a whole step (two frets) and a step and a half (three frets), and check that you land " +
                "exactly on pitch with the Tuner's Bend mode.",
        [602] = "Bend the string up before you pick it, then pick and let it down smoothly to the normal note. It " +
                "gives a \"crying\" sound, and only works if the silent bend lands on pitch.",
        [603] = "Play two notes on neighbouring strings and bend the lower one until it matches the other. While they " +
                "differ you hear a wobble (beating); when it stops, you're in tune.",
        [604] = "Vibrato is a steady wobble in the pitch of a held note, made by rocking or slightly bending the " +
                "string; it makes notes sing. Practise narrow and wide (1/2 step, whole step), slow and fast vibrato " +
                "(quarter, eighth, sixteenth note), in time with the click.",
        [605] = "Bend a note up, hold it there, and add vibrato. A signature sound of rock and blues lead guitar.",
        [606] = "Learn classic blues and rock licks built around bends. Focus on reaching the right pitch at the top " +
                "of every bend: an out-of-tune bend is the most noticeable mistake in a solo.",

        // ---- Rhythm ----
        [701] = "Play a steady stream of notes with downstrokes only, as in many metal and punk riffs. Build up how " +
                "long you can keep it going before your arm tenses up.",
        [702] = "Palm muting means resting the edge of your picking hand on the strings next to the bridge for a " +
                "tight, chunky sound. Play fast even notes and \"gallop\" rhythms (da-da-DUM) with a steady mute and " +
                "clear accents.",
        [703] = "Keep your strumming hand moving down and up in a steady rhythm all the time, and choose which strokes " +
                "actually hit the strings. Start on muted strings to focus on the rhythm, then add chords.",
        [704] = "Syncopation puts accents between the beats. Set the metronome to click only on beats 2 and 4 (where " +
                "a drummer's snare usually goes) and practise placing accents and chord changes off the beat.",
        [705] = "Switch every bar between one, two, three and four notes per click without speeding up or slowing " +
                "down. It builds a steady inner clock.",
        [706] = "Most songs count in fours; odd meters have an odd number of beats in a bar. Count out loud first, " +
                "then play riffs and strumming in them until the uneven groove feels natural.",
        [707] = "Pick two chords and switch between them for one minute, counting your clean changes. Try to beat " +
                "your best next time. The quickest way to stop pausing between chords.",
        [708] = "End a chord exactly on the beat by easing your fretting fingers off or laying your hand across the " +
                "strings, and keep strings you aren't playing quiet with both hands. Tight stops make rhythm playing " +
                "sound professional.",
        [709] = "Play riffs along with a drum beat and line your notes up with the kick and snare drums. Record " +
                "yourself and listen back for notes that land early or late.",
        [710] = "Chords are several notes played together. Start with the open chords (shapes near the nut that use " +
                "open strings): E, A, D, G, C, Em, Am and Dm. Play each one a string at a time to check every note " +
                "rings, then strum it.",
        [711] = "Strumming is brushing the pick across the strings in rhythm. Start with one down strum per click, " +
                "then down-up (two per click). Keep the hand moving down and up all the time, even on strums you skip.",
        [712] = "A power chord is two or three notes (the root, the fifth and maybe the octave) on the low strings: " +
                "the sound of most rock riffs. One shape works anywhere on the neck; slide it to another fret and " +
                "it's a new chord.",

        // ---- Theory ----
        [801] = "Learn the name of every note on the neck. Take one string a day and say each note as you play it, " +
                "then pick one note (say C) and find it everywhere. Knowing the note names makes the rest of theory " +
                "easier.",
        [802] = "An interval is the distance between two notes, like a third or a fifth, and each has its own sound. " +
                "Learn the shape each one makes on the fretboard, on one string and across strings, so you can find " +
                "it from any starting note.",
        [803] = "The major scale (do-re-mi) is the basis of most Western music. A mode is the same set of notes " +
                "started from a different note, which changes the mood (Dorian, Mixolydian …). Play each from one " +
                "starting note and listen to what makes it different.",
        [804] = "A way to map the whole neck: the open C, A, G, E and D chord shapes can be moved up the neck, and " +
                "the five shapes link together to play one chord everywhere. Connect them for one chord, then try " +
                "another key.",
        [805] = "Which notes and chords belong to a key. Build a chord on each note of the major scale and you get " +
                "the key's seven chords (in C major: C, Dm, Em, F, G, Am and Bdim). Play them in several places on " +
                "the neck.",
        [806] = "How chords are built from intervals, and how adding notes makes richer chords: sus, add9, 9th, 11th " +
                "and 13th chords. Build them from their formula instead of memorising shapes.",
        [807] = "A chart of how the twelve keys relate: how many sharps or flats each has, which minor key shares its " +
                "notes, and which keys are close neighbours. Useful for working out songs and writing your own.",
        [808] = "Read rhythms written in music notation (note lengths, rests, ties, dotted notes, triplets) and play " +
                "them in time. The Rhythm Trainer can play rhythms for you and score your playing.",
        [809] = "Tab (tablature) is how most guitar music is written online: six lines are the six strings, thinnest " +
                "at the top, and each number is the fret to play. Learn it first, plus the marks for bends (b), " +
                "slides (/), hammer-ons (h) and pull-offs (p).",
        [810] = "A scale is a set of notes that sound good together. The minor pentatonic has five notes; its first " +
                "shape (box 1) spans four or five frets, two notes per string. Most rock and blues solos come from " +
                "it. Learn it up and down with alternate picking.",

        // ---- Ear training ----
        [901] = "Learn to name the distance between two notes just by hearing them, one after the other or together. " +
                "Sing the interval before you check. The Ear Trainer can quiz you.",
        [902] = "Learn to tell by ear whether a chord is major (bright), minor (sad), diminished, augmented or a 7th " +
                "chord. The Ear Trainer can quiz you.",
        [903] = "Recognise common chord sequences by ear, such as I-IV-V (countless rock and blues songs) or ii-V-I " +
                "(jazz). Following the bass notes helps.",
        [904] = "Sing a note or a short phrase, then find it on the guitar; then do it the other way round. It " +
                "connects what you hear in your head with your fingers.",
        [905] = "Listen to a short phrase once and play it straight back. It trains you to pick music up by ear. The " +
                "Ear Trainer's melody mode plays short phrases for this.",
        [906] = "Put on a song and find its key: the \"home\" note where the music feels at rest. Try to get it within " +
                "the first chorus.",
        [907] = "Work out a short riff or solo by ear and write it down, then compare it with a tab to see how close " +
                "you got. Start with something slow and short.",

        // ---- Improvisation ----
        [1001] = "Make up a solo over a backing track (a recording of a band without the lead part). Record it and " +
                 "listen back: you'll hear things you missed while playing.",
        [1002] = "Each chord is made of a few notes, its chord tones. Aim to land on one of them every time the chord " +
                 "changes, so your solo follows the music instead of just running a scale.",
        [1003] = "Take one short idea (a motif) and change it: a different rhythm, higher or lower, a few notes " +
                 "swapped. Many great solos are one idea developed like this.",
        [1004] = "Play short phrases like a conversation: say something, then leave a gap about as long as the " +
                 "phrase. Space makes a solo sound musical instead of busy.",
        [1005] = "Solo with only two to four notes. With fewer notes to choose from, you have to get creative with " +
                 "rhythm, bends and dynamics.",
        [1006] = "Improvise over a drone (one note held underneath you) using different modes, to hear the mood each " +
                 "one creates over the same root.",
        [1007] = "Learn a lick (a short ready-made phrase), then play it in other keys and change its rhythm until it " +
                 "feels like your own and comes out naturally when you solo.",
        [1008] = "Repeat one phrase many ways: louder and softer, picked harder or lighter, with or without vibrato, " +
                 "slides and bends. How you play the notes matters as much as which notes you play.",

        // ---- Composition ----
        [1101] = "A riff is a short repeated phrase that a song is built around. Write and record multiple takes, " +
                 "then keep the best one.",
        [1102] = "Write chord sequences in one key, then borrow a chord from the minor key with the same root (in C " +
                 "major, try B♭ or Fm) for a surprising colour.",
        [1103] = "Write a melody someone could sing over a chord progression, then play it on guitar. Keep it simple " +
                 "enough to remember.",
        [1104] = "Put riffs and progressions together into a song structure (verse, chorus, bridge) and record a rough " +
                 "version to hear how it flows.",
        [1105] = "Write a solo out instead of improvising it, with a beginning, a build-up and a high point, then an " +
                 "ending and then record it.",
        [1106] = "Give yourself a rule, such as an odd meter, one scale, a set tempo or a mood, and write within it. " +
                 "Limits make it easier to start.",
        [1107] = "Record a rough version of a song and balance the parts. Listen again the next day with fresh ears " +
                 "and note what to change.",
    };
}
