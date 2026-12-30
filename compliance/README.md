# Checking a behavior

The [audit tracker](https://github.com/nicolas-found42/pirates-life/issues/157) owns 738 primary findings, 31 supporting observations and 440 numbered acceptance criteria. This inventory describes differences found at 86862d1. It is not a complete list of everything either game can do. The 21 earlier matches are kept separately in [inventory.json](inventory.json) with the evidence that established them.

Use Python 3.10 or later, Git and the .NET 10 SDK in [global.json](../global.json). Run from the repository root.

| Command | Result |
| --- | --- |
| `tools/compliance validate` | Check IDs, linked criteria, fixture hashes and suite inventories without starting a game |
| `tools/compliance acceptance` | Generate the per-criterion acceptance matrix (`--issue N`, `--require pr|closure`, `--trusted DIR`) |
| `tools/compliance pre-merge PR` | Verify live PR base, head, CI checks, reviews, and unresolved threads before merging |
| `tools/compliance check` | Run the portable deterministic suites (`--force-cold` bypasses caches and receipts) |
| `tools/compliance check NAV-002` | Run the owning suites, report the Sloop family |
| `tools/compliance replay NAV-002.data.sloop.guns` | Print the observed value, PC expectation, design and source for one assertion |
| `tools/compliance check --area naval` | Exercise an area, including any associated rendered or long cases |
| `tools/compliance check --issue 158` | Exercise San Timon in a real Godot session |
| `tools/compliance check --issue 159` | Test a dated convoy lead, its chart course and an eight-day-old report. See the [separate PC investigation](../docs/research/silver-train.md) |
| `tools/compliance check --issue 164` | Compare [first-career choices](../docs/research/signup.md), both embarkation routes, portrait continuity and difficulty effects |
| `tools/compliance check --rendered` | Exercise the live game on macOS or Linux with muted audio and private saves |
| `tools/compliance check --nightly` | Run portable checks and five bot careers through retirement |
| `tools/compliance check --all` | Run portable, long and rendered probes |
| `tools/compliance revalidate` | Independently verify original files, ship and town tables, journal records, book headings and five research questions |
| `tools/compliance stock` | Replay a pinned checkpoint in the offline PC game on a prepared host. See [stock replay](../docs/research/stock-replay.md) |
| `tools/compliance mutate` | Run disposable negative controls for production behavior and integrity checks |
| `tools/compliance watch` | Run on startup and when files change. Stop with Ctrl-C |
| `tools/compliance install` | Set `core.hooksPath` for this checkout after checking for conflicts |
| `tools/compliance staged` | Verify the staged tree including partial staging |
| `tools/compliance check --pre-push` | Check commits above the upstream and run the game rule suite at HEAD |
| `tools/compliance revisions BASE TIP` | Re-run each introduced commit in an isolated directory, with a report per SHA |
| `tools/compliance compare --baseline` | Repeat the portable run against the checked-in locks |
| `tools/compliance report --github` | Write the saved summary to the GitHub job summary |

Use `--fast` with a selector to restrict it to portable probes. A selector with no executable observation fails with an explicit evidence gap. For a clean checkout with Godot 4.8 .NET installed, run `tools/godot --headless --audio-driver Dummy --import` before a rendered check. The workshop, rehearsal, journal and action scenes use generated characters. Input injection does not exercise physical controller pairing. Mixer dispatch cannot establish speaker output.

### Rendered checks

On macOS, the game renders every frame with the embedded Metal driver. On Linux, set `GODOT` to the Godot 4.8 .NET executable. The [hosted workflow](../.github/workflows/compliance.yml) pins the editor download and lists the Ubuntu dependencies. Each Linux capture starts a private Xvfb display and verifies that Mesa llvmpipe rendered the frames using OpenGL. A missing driver, empty frame or engine error fails the run.

The Linux runner advances all gameplay ticks and input events at the same fixed 30 Hz as the Mac. To bound CPU cost it draws only the requested stills. Both paths run the same [UI checks](locks/rendered.json) and retain screenshots and [scene traces](../tools/compliance_lib/footage.py). Use a Mac for Metal appearance, motion or frame-rate checks. The Linux job verifies UI behavior and cannot establish those properties.

## Reading results

Open `TestResults/compliance/index.html` after a run or download the workflow artifact. The same folder holds a per-ID CSV, a separate outcome for every linked criterion in `criteria.csv`, all observations in JSON, a Markdown summary and the last 100 runs in this output directory. Rendered reports link each check to its own screenshots and frame-by-frame UI traces. Select an observation to read the command for replaying it. Separate concurrent jobs with `--output DIR`. The watcher narrows isolated probe edits to their portable suite. Shared data, game code, unknown paths and branch switches trigger every portable suite. The watcher writes to `TestResults/compliance/watch`. A successful gate only covers executed checks. Use the Unmeasured and Incomplete filters to see outstanding work.

1. **PC parity** compares typed observations against independently sourced expectations. A null expectation means no comparable PC observation. Seed data, current pesos, and live player outcomes are distinct. A matching atomic observation does not imply equivalence for an entire multi-part record.
2. **Design compliance** tests the specified On the Account invariant or retained behavior. A deliberate extension can pass this check and still differ from the PC. A recorded baseline does not settle an open design decision.
3. **Regression** compares the observed difference to the last reviewed value. New losses of parity, changed exceptions and design violations fail. Improvements require promotion so later commits cannot silently lose them. A source hash change flags a historical citation for review, even if the file contains unrelated edits. It cannot prove a behavior passed or failed.
4. **Execution scope** lists the measurements that actually ran. An unexecuted rule stays open. Each issue has an owner count and review eligibility in the JSON. Confirm all numbered criteria, review manual observations and resolve design questions on GitHub before closing anything. The tool does not edit the issue tracker.

Do not use the number of passing tests as a percentage of game parity. Hundreds of measurements concern ship fields and encyclopedia topics. Simulated world outcomes apply to the measured scenarios, seeds and bot policies. A named event or article alone cannot establish a reachable feature. See [PC evidence and remaining trials](../docs/research/compliance-pc.md).

## Keeping the gate active

Install the hooks after cloning. Pre-commit runs every portable suite against an isolated index snapshot. Local hook reports survive cleanup of the temporary game trees under `TestResults/compliance/staged` and `TestResults/compliance/commits/<SHA>`. Pre-push reads each updated ref, checks the introduced trees and runs the rule suite at each distinct tip. Full history is necessary. Feature pushes exclude commits already reachable from the destination’s tracked main branch, including after a rebase. If main is unavailable, an existing branch falls back to the full range from its previous tip. Use `COMPLIANCE_FORCE_COLD=1 git push` to replay that range without receipts or main exclusions. A cold new branch starts at the audit boundary. Main pushes always check the full introduced range. Fetch missing commits before retrying a shallow or rewritten history. To remove these hooks after a revert, run `git config --local --unset core.hooksPath` if its current value is `.githooks`.

[GitHub Actions](../.github/workflows/compliance.yml) repeats the checks on branch pushes, pull requests and merge groups. The PR run includes the integration tree. Rendered checks run on PRs, merge groups, scheduled and manual runs. The nightly job exercises long careers and mutation controls. PRs and merge groups repeat the mutation controls. The runner reports later revisions even if an earlier check failed. Failures in a commit prevent accepting the range even if a later commit would repair them. A branch rule requiring the checks must be configured on GitHub where supported. Local hooks can be bypassed.

Private PC revalidation requires the original files described in [pc.json](reference/pc.json), the English reference book, the audited tavern recording, FFmpeg and Tesseract. No original installation or secret is required for ordinary CI. The optional scheduled job needs a trusted runner labeled `ota-reference`, the repository variable `OTA_PRIVATE_REFERENCE=enabled` and the runner environment variable `OTA_REFERENCE_ROOT` pointing to the private collection outside the checkout. Use `OTA_PC_GOG_EXE` if the installed executable is elsewhere. Set `OTA_STOCK_REPLAY=enabled` as well for a host with the private replay environment and checkpoint. The private job is restricted to scheduled runs from the default branch. Never run untrusted changes on that host. A skipped job is not fresh PC evidence.

## Adding a behavior

1. Pick the primary record and related supporting IDs from [behaviors](behaviors/). Use the issue's scenario and acceptance cases in [issues.json](issues.json). For a new audit generation, review inventory counts and schema in [catalog.py](../tools/compliance_lib/catalog.py) and migrate IDs explicitly.
2. Establish a sourced expectation. Freeze the PC edition, preconditions, action, units, normalization, tolerance, sample policy and remaining uncertainty. Prefer observed transitions and actual outcomes. A proposed test or current program output alone is insufficient to define the PC result.
3. Add the scenario to its C# project or Python adapter. Return a stable ID such as `NAV-002.data.sloop.guns`, source, expected and actual values. Include design when checking a current invariant. Use null expected only with a non-null design. Mark complete only when every required claim is covered. When a record gains its first executable check, remove its ID from [outstanding.json](outstanding.json) and update the fixture lock in the same change. Every unmeasured record must have a specific evidence requirement as well as the issue’s individual steps and acceptance criteria. Keep observations with distinct units separate.
4. Run `tools/compliance candidate SUITE --output /tmp/ota-candidate` and inspect the emitted observations. Compare against the original and the old lock. Do the same with `candidate fixtures` for changed fixture files. These commands cannot write straight into the approved catalog.
5. For a newly achieved match, use `tools/compliance promote ID`. This recomputes measurements and removes only passing exceptions. For new coverage or changed expectations, copy the reviewed candidate lock into the corresponding [locks](locks/) file and stage it. A protected transition requires a decision in `compliance/decisions/<transition>.json`. The staged gate prints the transition digest and changed filenames. Supply the sorted filenames in `files`, the issue number in `issue` and a substantive `reason` and `evidence`. This records the rationale for code review. It does not grant independent approval. Previously executed assertion IDs cannot be silently deleted.
6. Show a passing control and a deliberately incorrect outcome that fails. Run `python3 -m unittest discover -s tools/compliance_lib`, repeat the relevant suites, then review the report and residual evidence. The source exports can be reconstructed separately with `python3 tools/compliance_lib/import_audit.py AUDIT_JSON ISSUE_EXPORT_DIR EMPTY_OUTPUT_DIR`. The export directory needs the validated issue-map CSV and readback Markdown and receipts.
