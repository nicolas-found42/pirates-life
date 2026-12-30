# Can a second player join on Windows?

[Issue #162](https://github.com/nicolas-found42/pirates-life/issues/162) · SYT-031

**Platform remnant in the English GOG Windows release 1.0.2.0 (30927).** Two virtual controllers delivered distinct, overlapping input to Windows under Wine. We saw no response to either pad in the stock title, sailing or naval battle. The one captain remained playable by keyboard through disconnect, reconnect and save re-entry. The reconnect routine requires a second assignment and the shipping dispatcher skips the only direct call we found.

## 1. Follow the entry path

Use the [pinned installed executable, mapped image and listing](../../compliance/reference/pc.json). The executable is PE32 with image base `0x400000`. The audit address `0x70cae4` points to Xbox Live Options. The Player 2 Start and reconnect strings are at `0x7103fc` and `0x710420`, referenced at `0x4f0a10` and `0x4f09d7`.

| Step | Evidence in this release |
| --- | --- |
| Title | The seven entries at `0x7253c0` select Play, Load, Options, website, Hall of Champions, credits and Quit. The observed menu agreed. Fencing, naval and dance practice cases 1, 3 and 4 are absent. We could not enter standalone practice through the ordinary title. We did not force a simulator. |
| Initialization | `0x4aca7f` calls `0x4f02c0`. The loop clears four 100-byte records at `0x8ca338`. The test at `0x4f02db` uses `(1 << index) & 1`, so only record zero becomes active. |
| Device changes | The update calls `0x4f0320` at `0x4aca92`. Zeroing EAX and immediately branching on zero skips removal from `0x4f0338` to `0x4f03a8`. A second such branch skips arrival to `0x4f03e3`. Only active records reach the generic poll. |
| Reconnect | The skipped call at `0x4f0391` is the only direct relative call or jump candidate to `0x4f0560`. The helper checks for an existing second assignment at `0x8cabac`. The Start branch compares two input timestamps and allows continuation. It creates no actor. A direct reference scan cannot exclude every indirect write. |
| Polling | All three direct references to the WinMM `joyGetPosEx` import at `0x6c0434` pass ID 0. The generic poll at `0x4f0bd5` needs a zero at `0x7264c8`. The sailing and battle calls at `0x468221` and `0x47763f` need the analog setting at `0x85a15c`, cleared during title setup. |

Read-only samples during the trials showed `0xa7` at the generic guard, zero at the analog setting, zero in both assignment fields and active flags 1 and 0 in the first two controller records. A record marked active did not establish that the game consumed joystick data.

## 2. Repeat the Windows trials

Use a disposable English profile at the stock clock. The two CX24 Wine virtual desktops ran separately with muted output and hidden 1600 × 1200 rendering. A process-local SDL adapter supplied virtual joysticks to the Wine bus. An independent Win32 observer in the same environment enumerated DirectInput identities and polled WinMM **before** pressing buttons. Sampling only after a hold could return neutral values. Count a device only on a successful read. Sixteen advertised slots yielded at most two live devices.

1. On the title, attach A alone (USB ID `1209:0162`), then B alone (`1209:0262`). Each became WinMM ID 0. For each, hold button 7 (mask `0x40`), X/Y 11768/59768 and POV up (0). Release to neutral. Play remained selected before, during and after.
2. Attach A then B. Hold the previous pattern on A and button 3 (mask `0x04`), X/Y 57268/6268 and POV down (18000) on B. These buttons exercise the two mapped continuation candidates. In the title sample A rose at observer tick 241, B at 284, A released at 807 and B at 846. The two controls overlapped. Remove B, exercise A again, reattach B and repeat. Play remained selected in all five title trials. There was no join or reconnect prompt.
3. Load the west-a benchmark save in slot 1, with Incognito, Journeyman, sailing west near Guadeloupe on January 11, 1660 (tick 2119). Repeat the pair, remove B and hold A. Press F4, return and quicksave with Shift+S. Restore B, repeat the pair and save again. Bearing remained 270° while the ship moved. F4 opened the captain’s log. Restart with A alone and load slot 4. The preview showed San Juan. It and the first loaded frame agreed on January 24, 1660. The save was at tick 4481, position 380.538958/107.125. The same captain returned with 40 crew. The clock continued to advance.
4. In a separate profile load the Yorkshire fixture in slot 5, with Incognito, Apprentice, near Montserrat on January 22, 1660 (tick 4183). Press A on the keyboard and select the English Large Merchantman Yorkshire. With both pads held the Revenge retained eight loaded guns. Keyboard Space discharged them to zero. Remove B and exercise A, then restore B and repeat. The Revenge and Yorkshire remained engaged. No prompt, handover or second independently controlled actor appeared.

The following are the first fields of the DirectInput instance IDs. The suffix observed by the probe was `-7734-11d2`. The WinMM indices were reused when B returned.

| Sample | A, WinMM 0 | B, WinMM 1 unless alone |
| --- | --- | --- |
| Each alone at index 0 | `9e573edf` | `9e573ede` |
| Title pair | `9e573edd` | `9e573edc` |
| Title after B returned | `9e573edd` | `9e573ed3` |
| Sailing after B returned | `9e573edd` | `9e573ed2` |
| Battle before and after B returned | `9e573edf` | `9e573ede` then `9e573edd` |

Both profiles were removed. Reference integrity checks passed. Across 7,837 samples the focus monitor recorded no Wine foreground events. The observer establishes delivery at the Windows APIs. Keyboard actions separately establish that the running scenes accepted input.

## 3. Check the current single-captain design

[On the Account](../design/game-design.md) is single-player. Its [action bindings](../../game/scripts/Controls.cs) accept multiple device IDs. Keep the shared controls and the standalone trials.

- With synthetic Godot button events, IDs 17 and 29 moved the same title focus. In **Try a ship**, the right shoulder on 17 advanced ship 4 to 5 and the left shoulder on 29 returned to 4. Exit with Start and reopen with 29 to get ship 4 again. Both IDs could enter Boarding in turn from the prototypes list.
- In a seed 3 career at Tortuga the two IDs changed sail on Good Intent. Simultaneous chase and details inputs changed the same camera. After a synthetic disconnect of 29, 17 could still reef. After reconnect, 29 could set full sail. Shift+S saved Tom Blackwood on March 6, 1690. Reefing and quick-loading restored full sail. After a cold restart 17 chose Continue and 29 reefed that flagship. The one quicksave remained byte-identical.
- The repeatable seed 7 control starts outside Tortuga. Run `tools/compliance check --issue 162`. Compare the independent Godot event trace with the seven frames. Expect full, reduced, changing and full sail, then reduced while 29 is absent, changing after its return and full again. The first of the two checks detects collapsed device IDs even if the pictures match. The second detects a missing order even if the event log is correct. Run `python3 -m unittest discover -s tools/compliance_lib -p test_controller.py` for deliberate failures.
- `tools/compliance revalidate` checks the pinned originals, title table, initialization, skips, assignment guard, polling gates, WinMM import and ID arguments. It does not replay either Windows session. The historical comparison remains unverified in the audit inventory. The [new finding](../../compliance/reference/content-reachability.json) records the platform result separately. Automated coverage stays partial.

Device IDs 17 and 29 are injected events. The connection signals did not change the OS device list. No events were sent from 29 during the gap. To extend the result, pair two physical WinMM controllers on native Windows, confirm each driver mapping in isolation, repeat the overlapping holds and physically unplug B while A remains active. Repeat the OS disconnect separately in Godot. XInput-only hardware, other Windows editions and console builds need their own tests.
