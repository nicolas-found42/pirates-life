# Stage 10 playtest

## Two conversations at The Turned Turtle

Begin in Tortuga with seed 7. Open **The Turned Turtle → Ask the bartender**. Look for current work, an introduction to Mara Vale and a warrant for Theo Brandt. Ask where to fit strong frames. The recommendation should open the chart at Port-de-Paix. A closed harbour should lose priority to another open yard that can do the work.

Go back and choose **Talk to the barmaid**. A fresh career starts with ships in harbour. Wait for the morning boats twice, checking the date each time. Waiting advances the ordinary calendar, including mission deadlines. On 3 March 1690 the inbound French barque La Sirène 68 carries Luz Ortiz, a navigator, and about 30 tons of cloth and tools. Other seeds and later dates give different leads.

Select the skilled passenger. The chart should focus on that passage and the date of the sighting. The circle marks where the ship was reported, even after she sails farther. Save, reopen and compare the report with the log. The chart should drop it if the ship reaches port or is lost. If a captain gives their word to escort a reported ship, she also stops appearing as a target.

## Meet the barque

Sign 35 sailors before sailing. Leave Tortuga and steer towards the inbound ship. Close the gap and engage. Board and take the ship intact. On the prize screen, invite Luz to join before deciding the fate of the ship. Check the officer list, sailing benefit, personal goal and purse. The navigator signs for free and stays after you release the ship. A different prize cannot supply her.

Repeat with a navigator already serving, including one commanding a prize. Repeat with six other trades filled. Both should prevent a signing. A merchant or fisherman can hear tavern reports while under cover, but cannot spend the night waiting for arrivals.

## Compare the new trades

| Experiment | Expected result |
|---|---|
| Keep crew size and stores fixed and sign a cooper. | The forecast lengthens. Measure consumption over five days to check the forecast. |
| Sail with a cook, then exhaust provisions. | The cook appears among morale influences when fed at sea. Hunger removes the benefit. |
| Damage hull and sails and take only a carpenter. | The hull improves at sea. The sails need a sailmaker. |
| Add a sailmaker and repeat. | Both repairs can run together up to 90%. A yard can finish the job. |
| Give a specialist command of a prize. | The captain still fills a place. The flagship loses the benefit until the officer returns. |

### Automated evidence

`PassengerTests.A_ship_behind_the_headland_is_passed_over_for_a_voyage_we_can_actually_intercept` starts at the anchorage, uses the helm, engages, boards and signs the reported officer. The separate save and wrong-prize tests position vessels for particular encounters. `BarmaidTests`, `BartenderTests`, `SpecialistTests`, `OfficerTests` and `FugitiveTests` cover freshness, cover, port changes, hiring, goals and effects.

[Reference observations and campaign tuning](../research/2004-tavern-and-specialists.md)
