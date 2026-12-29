namespace OnTheAccount.Sim;

public sealed record LegendChapter(string Lead, string Find);

public sealed record SeaLegend(
    string Title,
    bool SeaFirst,
    LegendChapter[] Chapters,
    string Question,
    string[] Answers,
    int Answer,
    string Resolution);

public static class SeaLegends
{
    public static IReadOnlyList<SeaLegend> All { get; } =
    [
        new(
            "The Bell Beneath the Tide",
            false,
            [
                new("A widow hears the watch change over a shoal where her husband drowned. She kept a chart of the watch post where she sat with her lantern that night.",
                    "At the widow's watch post, rings of salt on the stones mark the highest tide. Every story in her book puts the ringing within an hour of that mark. A rubbing of a shipwright's stamp points to the wreck of the bell tender."),
                new("Sound the shoal where the tender carried its last load of brass. The shipwright's stamp is a swallow with a split tail.",
                    "You bring up the tender's bell frame. The bell itself is split through and its clapper is wedged fast. A second brass object, a flared pipe elbow, bears the same swallow. Its flange fits four empty bolt holes sketched on a delivery slip."),
                new("Find the shore works on the delivery slip and look for the four bolts. Someone paid as much for that elbow as for the bell.",
                    "A pipe runs down into the rock from a boarded vent. The register says a rising swell used to blow through it and warn boats away from the reef. An apprentice recorded each warning. Most are one long note. The entry from the night of the wreck says three short."),
                new("Find the pipe's seaward end. The apprentice's drawing gives the bearings from its mouth to a channel marker.",
                    "Through your sounding line comes a vibration that rises with each swell. When a diver plugs the pipe mouth with a wad of sailcloth, the note dies. It comes back as soon as the cloth pulls loose. A square nail in the vent matches a handful on the ledge above it."),
                new("Return to the high ledge with the nails. It overlooks the vent and the tender's last anchorage.",
                    "In a shelter above the vent, you find the apprentice's mallet and the slip on which he practised his watch calls. Three short notes meant the watch was his. The widow says she heard those three notes again last winter, after the roof of the shelter caved in."),
            ],
            "Which observation best explains the long note that returns with the swell?",
            ["The apprentice practised three short notes", "The note stopped when the diver plugged the pipe", "The bell frame bore the shipwright's stamp"],
            1,
            "The rising swell drives air through the old warning pipe. You show the widow how to hear it from the bench above the tide. At the turning of the watch she sets a cup beside yours and leaves it full."
        ),
        new(
            "The Lantern with Two Names",
            true,
            [
                new("A pilot swears a lantern led him past a schooner that had sunk the week before. His first mate sketched the light's pattern from the deck.",
                    "One red pane and two clear panes lie in the wreck beneath the mizzen. The maker scratched a hare into the lamp collar. The pilot's sketch shows that same pattern out at sea after he watched the schooner go down."),
                new("Follow the hare stamp to a lamp fitter's shed. The pilot kept a repair bill with her mark on it.",
                    "The fitter's daughter brings two invoices down from a beam. Each is for a lamp with one red pane and two clear, paid on the same day. One went to a schooner called Lark. The other went to a customs cutter whose name has been scraped away."),
                new("The older invoice lists a ballast trial. Search the anchorage where the unnamed cutter did its last turn.",
                    "A yawl lies overturned by an old mooring. Its copper plate matches the customs cutter's inventory number. One of the spare panes in its locker has the fitter's hare. A linen tag gives the address of the man who signed the cutter out."),
                new("Find the keeper named on the linen tag. Someone has been paying him to maintain a boat he never puts on the books.",
                    "The keeper shows you a yard sketch. He was paid to rig the cutter with a schooner's spare topmast and sail her after dark. His wages book puts her out on the very night the pilot saw the red light. The final pay packet is still wedged under a floorboard."),
                new("The pilot gave his lookout's last bearing from the wreck light. See what the cutter left along that course.",
                    "You draw up a piece of the cutter's stern from a mud bank. Beneath the black paint are fresh chisel cuts spelling Lark. The keel lies above the guns in the silt. The pilot's mate signs your account, then adds one line. She still remembers seeing both lights at once."),
            ],
            "Which find ties a second vessel to the pilot's sighting that night?",
            ["The keeper's wages book records the disguised cutter sailing that night", "One lamp collar carried a hare", "The pilot's mate remembers two lights"],
            0,
            "A second vessel carried the same light under the same name. The pilot adds the cutter to his reckoning. His mate leaves her two lights where she put them."
        ),
        new(
            "The Well That Answered the Sea",
            false,
            [
                new("A gardener says a dry well once answered a storm with a voice. She offers a glass float she picked up from the stones around its lip.",
                    "The stones at the rim are dry. A length of fresh seaweed hangs from an iron rung below them. The gardener's float has a notch used by a survey crew. She marks their last anchorage on your chart."),
                new("Find the survey crew's boat. They took an unusually long sounding line and never brought it back.",
                    "A tangle of lead line winds into a fissure under the hull. The line is marked for the depth of the well. The surveyor tied off a tin sample case before leaving. The scribble inside mentions a second entrance above the breakers."),
                new("Walk the ridge to the second entrance. The surveyor drew a fan of black rock beside it.",
                    "A crack drops away below the rock. Halfway down, a flare of white salt curves high across one wall. You can feel sea air coming through. A survey page records a powerful surge below when a swell entered the lower fissure."),
                new("Return to the lower fissure on the rising tide. This time take a length of white cord.",
                    "A diver knots the white cord through a float with two marks you cut yourself. She sets it free deep inside the fissure. The next swell draws it out of sight. Your shore party sounds the signal to come and see."),
                new("Go back to the well while the sea is still up. Follow the gardener's lantern along the ridge.",
                    "From the rim you see both cuts on the float and your white cord still attached. Each breaker raises it a little. As the swell eases, it sinks below the rungs. The gardener tells you the voice spoke her childhood name. There are three generations here who say they heard their own."),
            ],
            "Which find shows water can carry something from the sea to the well?",
            ["The sample case was pinned below the wreck", "The gardener heard a name on the night of a storm", "A marked float released underwater surfaced inside the well"],
            2,
            "A heavy swell can force seawater through the hidden passage and up the well shaft. You fit a safety rail around the rim. The gardener keeps leaving her lantern there when anyone in the family is away at sea."
        ),
        new(
            "The Wake Across the Sand",
            true,
            [
                new("A boatman followed a wake that shone blue on a moonless night. At dawn he found the shore empty and his boat pointed over a wreck.",
                    "From the wreck you bring up a hull tally wrapped in blue cloth. The tally names a cargo of lime and two casks of lamp oil. The cloth gives off a little light when you shake water from it in the dark."),
                new("Walk to the old lime yard. Find the owner of the tally before she leaves with the next tide.",
                    "The yard keeper shows you a pair of sealed oil casks the tide gave back. She used the blue cloth to plug gaps in the hatches. The oil in her lamp burns yellow. Her son says the blue light followed every splash of his bare feet."),
                new("Go out after dark and take two buckets. Fill one beside the wreck and the other out beyond the tidal reach.",
                    "A dipper stirred in the wreck bucket leaves a trail of bright blue points. The glow dies as the water settles. A rope dragged under the boat makes the same light in the water below you. The bucket from farther out stays dark."),
                new("Follow the yard keeper's son along the sand at low tide. He can still find the track he ran that night.",
                    "On the far side of a sandbar, a pool narrows to a path no wider than an oar. A little wave runs through it and leaves the sand sparkling in the dark. From the boatman's anchorage, the channel lines up exactly with the beach."),
                new("Go out again with the boatman on a moonless ebb. Ask him to point out where the light left him behind.",
                    "The channel gleams as the last of the tide rushes out over its stones. You could follow it clear to the wreck. The boatman nods and hands you his oar. Before he takes a pull, a second wake crosses the mouth of the first and goes out to sea."),
            ],
            "Which observation best supports the idea that moving water made the blue light?",
            ["The moon was hidden that night", "Stirring one bucket made a blue trail that faded as the water settled", "The wreck carried two casks of lamp oil"],
            1,
            "Water from the shallows lights up when the tide or an oar stirs it. You stay where you are until dawn. The boatman keeps an oar over the side so anyone passing has a light to steer by."
        ),
    ];
}
