# Naval combat and ship equipment

## What we observed in the GOG release

On 29 December 2026 the shipwright in Antigua listed Triple Hammocks for 500 gold and described the extra crew capacity. The Revenge already carried chain and grape shot. The merchant showed cannon as a separate row, with 8 aboard, 0 in stock and a displayed quote of 1 gold. We made no purchase in that visit.

The 85-second recording `stage11-antigua-shipwright-and-merchant.mkv` and still `stage11-antigua-cannon-merchant.png` document both menus at 3024 × 1964. The first attempt to leave port stalled on the menu. The clip named `stage11-antigua-departure.mkv` records that stall. The input journal, recording times, stream properties, hashes and guest diagnostics are in the local telemetry directory.

## Evidence for the rules

| Observation | Where to check it in the supplied PC material |
|---|---|
| A crew hit can leave a swimmer, and some hits scatter barrels. Contact removes the object and adds one sailor or 50 gold. | Battle logic in the decompilation, lines 10378–10390, 10478–10489 and 10906–10933. Encyclopedia lines 1871 and 2319. |
| A broadside starts with a projectile. Other guns follow in groups while the reload clock runs independently. | Battle logic, lines 10556–10604 and 174074–174106. |
| The distance required to break off changes with time of day and ticks since firing. | Battle logic, lines 11290, 173950, 418296–418320 and 418655. Encyclopedia line 2313. |
| Extra crew travel below decks. Shot, powder, copper, cotton, bronze and hammocks have distinct uses. | Encyclopedia lines 576–625 and 1873. |
| Merchants quote cannon separately. | Encyclopedia lines 1963, 2096, 2124 and 2167. |
| White clouds offer wind. Black clouds threaten the ship. Landmark rocks can cause damage. | Encyclopedia lines 2229–2235 and PC readme line 707. |
| Ships lose their rig when dismasted. | PC readme line 206 and 18 dismasting animation tracks in the asset index. |
| National and service lists determine ship names. | The English ship name table at offset 361312 in the language archive contains 618 rows across 15 lists, including repeats. |

## Decisions for On the Account

The rolling broadside uses one shot every two simulation ticks after the opening gun. The reference varies the size of each follow-up group. The firing ship keeps her side and ammunition for that volley. Each muzzle uses the current hull position. Aim can fall on the bow or stern when the middle has moved out of traverse.

We use a separate seeded stream for wreckage. Eligible enemy casualties get a one-in-three roll for a survivor. Eligible hull hits get an even chance of a barrel. A ring and hat mark a swimmer. We allow half a second before pickup and 45 seconds before the item expires. The radius for escaping falls by up to 40% over a minute of silence. The full separation delay and fort range still apply.

The opening Tortuga sloop has round shot. Its owner can afford both special shots at the first yard. Copper adds 22% turning, cotton 13% sailing speed and powder 15% range alongside the existing damage effect. Bronze widens aim assistance by 25% and reduces spread by 20%. Each reserve occupies half a ton, up to half the hold. These percentages, prices, distances and timing are campaign tuning.

The game uses 298 names across the nine flag and service combinations it generates. Officers, rivals and ships already in a saved career retain their identities. The encyclopedia mentions occasional whole ships for sale. The Antigua visit showed no such offer, so that remains an unconfirmed port lead.

See the [Stage 11 playtest](../playtests/stage-11.md) for the player checks and simulation fixtures.
