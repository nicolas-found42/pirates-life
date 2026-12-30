# Five port links in the English PC encyclopedia

[Issue #160](https://github.com/nicolas-found42/pirates-life/issues/160) · SYT-027

All five illustrated pages opened before the captain had retired. Four links occupy a single period at the end of a trade note. The fifth covers the first six letters of “Eastern.” The [earlier index trial](equipment-audit.md#original-practice-and-hidden-references) missed the pages because the book deliberately leaves their headings out of A–Z.

## 1. Reproduce each opening

Use English Windows GOG 1.0.2.0 (30927). At sea, press F8. From a port use Check Status and open the book. Select a source article by name in A–Z, starting with a fresh selection each time. Press Right the indicated number of times, then Enter. Return to the index with the skull and crossed swords at the foot of the page. Read each result from its heading, illustration and body.

| Source article | Right presses | Selected text | Opened page | English lines, source → link → destination |
| --- | ---: | --- | --- | --- |
| Campeche | 4 | Period after “here” in Trade Notes | Dread Pirate Chris | 64 → 71 → 7 |
| Florida Keys | 6 | Period after “sell” in Trade Notes | Frank the Green Monkey | 148 → 155 → 11 |
| Maracaibo | 5 | Period after “you” in Trade Notes | Dead Money | 232 → 239 → 15 |
| San Juan | 4 | Period after “enforced” in Trade Notes | The Sprinkler | 412 → 419 → 19 |
| St. Eustatius | 3 | “Easter” in “Eastern Caribbean” | There Are No Easter Eggs | 484 → 489 → 23 |

**Control.** Select Barque in the index and click Broad Beam Reach under Best Points of Sailing. Points of Sailing opens with a wind diagram (881 → 890 → 32). This tests an ordinary indexed target using the same article navigation. The completed profile also opened Map to Campeche from the location link, a second example of a page omitted from A–Z.

### Why A–Z misses these entries

Line numbers refer to the English `opedia_enu.txt` member of `lang0.FPK` and the matching PC listing. The executable and archive are pinned in [pc.json](../../compliance/reference/pc.json). Addresses use image base `0x400000`.

- The pause menu registers the book at `0x4b19e0`. Case 8 invokes `0x4c9930`. The index input routine at `0x4cad00` handles individual letters, title selection and confirmation (listing lines 20980–21130).
- Registration at `0x4c3a50` strips the first percent sign and associates the lowercased remainder with the article offset (427623–427681). The resulting keys include `dead money%` and `points of sailing`. The A–Z builder at `0x4ca490` skips keys beginning or ending in a percent sign (339525–339617). Of 305 headings, 20 mark groups, 49 are reachable only by key under this filter and 236 qualify for A–Z. This count alone says nothing about which links a player can activate.
- The article event handler at `0x4c79c0` passes link activation to `0x4c5c50` (339129–339211). The reader at `0x4c3eb0` tries the target with a trailing percent sign first, then the plain name at `0x4c3f9f` and `0x4c3fb1` (20012–20051). This explains why an ordinary port page can reach a hidden heading.

## 2. Restart and completed career

The tests used private Wine profiles at 1600 × 1200 with the ordinary game clock. Synthetic mouse input selected index entries and the control. Keyboard input activated the five small links. No debug navigation, article edits or direct loads of article IDs were used.

| Profile and entry | Linked bonus articles | Barque control | Index and typing |
| --- | --- | --- | --- |
| Fresh English Apprentice, Incognito, Nevis arrival on 2 January 1660, 40 crew and 600 gold. Cast off and use F8. | All five | Diagram opened | No bonus headings in D, F or T |
| F9 → Quit Game → Yes, relaunch the same profile, load that Nevis arrival and return to sea | All five again | Diagram opened | Same omissions |
| Separate profile, divide in San Jose as a Journeyman and confirm retirement. The age-18 Pickpocket ending awarded ten gold and zero acres. From title, load the Antigua Apprentice checkpoint on that profile and use Check Status. | All five again | Diagram opened | Same omissions |

Typing the letters of “Dead Money” made alphabet selections in all three runs. No search field appeared. The tested result is repeatable access by link. It supplies no evidence of an earned or saved unlock. The completed-profile test used a second career after retirement.

We compared the input sequence and opened frames for all 18 results with the archive positions. We excluded a mistaken St. Kitts selection and repeated with St. Eustatius. The first Chris frame was verified visually and hashed afterward when its OCR check failed. The two repeats had independent capture receipts. Direct pointer selection of the periods, hardware controllers, other languages, builds and ending ranks remain untested. For another edition, check its link order first and repeat the three profile states.

## 3. What the current book teaches

The five pages recount a fictional encounter, a company mascot story, a card joke, a dance anecdote and a joke about secrets, in table order. None gives a missing action, prerequisite, reward or timing rule. Keep the current book focused on playable guidance. Record **five optional content differences** for the missing routes. There is no new career gate or unlock to implement for this research issue.

On the Account at `c80f572` has 207 generated articles in 13 categories. Before starting a career the title book exposed 53 ports, including all five sources. Each port opened its nation and primary export. St. Eustatius also opened Cloth and tools and Divide the Plunder, which explains the company share. None of the five extras appeared as a title or a related link. At Campeche in a seed-7 career the book added local prices and linked to Spain's current relations.

From the title choose **Pirate-o-pedia → Ship Classes → Barque → Points of sail**. The diagram and text explain beam reach. Open Sloop, then press Escape to return to the guide. The same guide opened directly through Seamanship and from the career book. We inspected full frames from muted, windowless sessions with synthetic focus and activation.

### Repeat the checks

- `tools/compliance revalidate` on a prepared private host checks the English file, index comparisons, dispatch instructions, headings, artwork references, anchor text, link order and resolved keys. The command does not play the PC game. The profile trials above provide the runtime evidence.
- `tools/compliance check --issue 160` separates five index comparisons from five linked-title comparisons. It checks the ordinary links on each source port and the Barque control in the compiled book, then follows the sailing guide through Sloop and back in the rendered game. The report retains partial coverage because the historical PC runs and judgments about the text require human review.
- `python3 -m unittest discover -s tools/compliance_lib -p test_book.py` exercises incorrect anchors, unresolved targets, dropped links and a failed return. Deleting an outgoing link can leave every remaining destination valid. That is why the ordinary links have their own checks.
