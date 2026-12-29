# Stage 11 playtest

## Arm a sloop in Tortuga

Start on 1 March 1690 with seed 7. Check the shipyard before sailing. The opening sloop has round shot. Chain costs 69 pesos and grape costs 81. Fit chain first. On 2 March the chest should hold 631 pesos and the sloop should offer round and chain. Move the flag to an unfitted hull and back. The fittings belong to the ship.

For a separate check, start fresh and trade cannon. Sell one of the twelve guns to the merchant, save, reload and buy it back. The merchant starts with seven, pays 22 and asks 25. Expect twelve mounted, seven in stock, 697 in the chest and 2,503 at the counter after the round trip. Selling a gun and dividing shares should leave the mount empty.

## Fight and recover survivors

Bring a merchantman abeam and fire. Turn while changing ammunition. The remaining guns should fire from the moving side with the old load. The first gun starts the reload. The firing sequence uses two simulation ticks per following gun. This timing and the values below are tuning choices for this campaign.

Aim chain at a ship with very little canvas left. Watch the mast fall and the enemy strike. Close to take possession. Repair the sails and check that the rig returns. Order an unfitted prize to board a strong target. It should hold fire and explain why while waiting for a chance to board. An attack order still permits round shot.

Look for a ring and hat or a floating cask after a hit. Damage does not always leave wreckage. Cross a cask twice and check for one 50-peso gain. With a full deck, free half a ton of hold space and rescue a sailor. The new hand draws provisions and a share but does not add another fighting berth. Reserves can occupy up to half the hold. Check that untouched wreckage disappears after 45 seconds and at the end of the fight.

## Break off and sail the bank

Move beyond the enemy and keep the guns quiet for a minute. The range needed to disengage falls by up to 40 percent. Firing resets that advantage. A nearby fort still covers the water within range of its guns.

Cross Silver Bank in a shallow sloop. Compare open shallows with exposed rocks. A blow should cost hull once on contact. A pale squall should increase speed without inflicting storm damage. In a controlled run the ship struck a rock and retained 90 percent hull and all her sails.

## Evidence and limits

The Godot checks used simulated input and controlled encounters. The wreckage scene used a seeded broadside at 95 metres with spread removed. The dismasting comparison used a frigate with six percent sails and a scheduled repair. These checks verify the appearance and the transition. They do not estimate encounter frequency or difficulty for a new player.

Use the tests in `WreckageTests`, `GunneryTests`, `FleetBattleTests`, `ReserveCrewTests`, `FittingTests`, `CannonTradeTests`, `ShipNameTests` and `SeaHazardTests` to reproduce rule checks. See the [naval findings](../research/2004-naval-combat.md) for comparison with the PC release.
