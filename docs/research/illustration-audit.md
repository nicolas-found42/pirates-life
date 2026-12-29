# Scene illustration regression checks

Issue #58 · RUN-01, RUN-02, RUN-03, RUN-06.

Nakbe, the city detail and discovery screens, and the encyclopedia entry all use `game/art/scenes/expedition.jpg`. The asset belongs in the package. At runtime, the two decorative image readers use `Art.Illustration` and skip the picture if it is absent. The sheet still constructs its text and controls. Strict loaders remain available for required rendering assets.

## Package check

The Checks workflow runs `python3 tools/check-scene-art.py`. The checker reads scene picture references from game and simulation source and verifies each destination against the case-sensitive set of nonempty scene files. It covers the current finite set of computed nationality plates as well as literal paths. It reports the calling file and line for an unresolved reference and requires enumerating new computed scene variants. It checks paths and packaging. Runtime capture is the image decoding check.

The checkout passed with 15 distinct references. In a separate temporary copy, removing `expedition.jpg` failed at the village and encyclopedia call sites. Restoring it and adding a previously unknown scene reference also failed at the new call site. With the restored asset present and the synthetic reference removed, the package check passes.

## Isolated runtime check

I cloned the built audit snapshot into a separate temporary game tree, then moved only its copy of `expedition.jpg` out of the scene directory. The package checker found four unresolved call sites. The original checkout and its illustration stayed in place.

Using the seed-7 diagnostic village save, I opened Nakbe, selected the chief’s Lost City clue and read the confirmation that Cíbola had one of four pieces. The purse fell from 700 to 550 pesos. Escape returned to sea. In the same asset-free game tree I opened Pirate-o-pedia → Game Terms → The Four Lost Cities. The article showed its body text and related buttons for Kalinago, Miskitu and Pirate Hideout. Escape restored the Game Terms category. Both embedded macOS captures completed with no error or exception reported.

The picture-free check exercises the actual UI and the settlement clue action. The package check fails the same artificial omission before a build ships.

I also opened The Four Lost Cities with the packaged artwork in a separate unmodified clone. All three links opened their respective articles and returned to The Four Lost Cities with Escape. A final Escape returned to the Game Terms index. The capture output reports five frames and no exceptions or resource errors.
