# Stage 6 playtest

The [design](../design/game-design.md) sets one milestone for story and courtship in §28. Finish the *Good Intent* three ways. The steps below include puzzle solutions. Make a separate copy of a previous career before saving over it. Stage 6 reads versions 1–5 and writes version 6.

## Start or skip the story

Start in Tortuga. Buy a ton of provisions and make sail without opening **Contacts and leads**. Save, reload and check that the account is still unopened. Return to port, choose **Contacts and leads → The Good Intent** and ask for the list. At sea, use **J** for the ship’s papers. Opening a lead on the chart selects the relevant harbour. Check the date and destination again if a Subscriber flees.

## Recover the five pages (§§8 and 19)

Take the first four in any order. Question each witness before pursuing their lead. Sworn proof costs 180 pesos, falls to 90 after catching a fugitive and is free with a trusted local contact. It guarantees a strong first move. On a prepared rematch follow that with an even move. If someone escapes twice their page is lost, the account records the missing name and you can keep sailing.

| Lead | Try this | Strong opening, then even move |
| --- | --- | --- |
| Ambrose Pellow | Ask in Tortuga. In Port Royal try the policy, then present the signed receipt for the return voyage. | Strike, bargain |
| Inés Valcárcel | Ask in Santiago de Cuba. At Havana check that the guns block you. Use **U** to survey and attack the battery. Return to the papers at the anchorage once the guns fall silent. | Bluff, strike |
| Lucien Desrosiers | Ask in Petit-Goâve. Request a pay ship at a French anchorage. Follow its reported course and make it strike. A sinking or missed sailing costs time. Try again after 14 days. | Bluff, bargain |
| Hendrika Vosmaer | Ask in Bonaire. Watch her counting house for two days in Curaçao or get an introduction through a confidant or a fugitive capture. | Bargain, bluff |
| Unreadable signature | Compare the four pages. Identify the master who drew the pay, then follow the tailor’s lead from Grand Bahama. | Bargain, strike |

After each win, decide whether to expose the Subscriber, take money for silence or settle the matter by force. Check the log for a hired ship, a change of address or an offer of sworn testimony. Follow the updated lead when it differs from the table. Save after the third verdict and check that the pages, the current trail and any active pursuit survive reloading.

## Choose an ending (§§19 and 22)

Save in an open port with five pages. Inspect each ending and back out of the confirmation before choosing. After each run reload the resulting save, read the epilogue, make sail and check that you cannot settle the account again.

| Choice | Check |
| --- | --- |
| Revenge | The black flag goes up and England treats the crew as hostile. |
| Blackmail | Take 750–1,500 pesos depending on prior deals. Try collecting in port on days 89 and 90 after the decision. Only the second attempt pays 250 pesos. A second claim that day fails. |
| Pardon | Each of the first three exposed Subscribers saves 250 pesos on the 750-peso petition. From 1 September 1717 the petition is free. Negative crown standings clear, your own colours return and the English pardon requires you to spare their ships. |

The story epilogue records an unfinished investigation too. Career retirement and the final score belong to Stage 8.

## Meet a contact (§18)

In Tortuga choose **Shore contacts**. Meet Mara Vale, protect her pilot’s name and give her the brass dividers. Deliver two tons of logwood to her printer in Petit-Goâve. Return to ask about courtship. Post a letter from Petit-Goâve and wait there until the reply is due. Visit Tortuga when the printing plate is broken. Help within the displayed deadline and check the options to remain friends, become partners or marry.

Try a second run where you miss the 120-day deadline or sell a confidence. Check what the contact remembers, whether they still offer help and how the watch reacts. A second marriage is unavailable even after a separation.

## Pursue a fugitive (§16)

Look for warrants in Tortuga, Baracoa and Nassau. Keep four hands free beyond the sailing crew. Hear all three witnesses, compare hiding places and exits, choose a witness and post two watches at different exits. Save before committing. On a successful search compare the bounty, a one-use provisions credit and recruitment as an officer. Check any restrictions on each choice.

Deliberately miss the escape route on a second run. Open the chart and select the named ship. The dashed line reports a voyage. A live marker should appear only within sight. Save during the chase, reload and capture the same vessel before it reaches shelter.

## Enter a hostile harbour (§16)

Approach a hostile port and press **Enter**. Compare day, night and both bribes with a free crossing. A merchant can buy up to three tons of provisions and visit the tavern. A fisherman reaches the tavern and local contacts. An envoy reaches the governor but risks the longest sentence. Check which story leads the disguise permits. Smuggling by boat is still available separately.

If caught, try running, paying ransom and serving the sentence on separate attempts. A failed run wounds you and leaves the other two options. Verify the elapsed time and purse on returning to the ship. A visit under cover must end before saving.

## Reproduce the checks

```sh
dotnet test --project tests/OnTheAccount.Tests --filter-class OnTheAccount.Tests.AccountVoyageTests --output Detailed
dotnet test --project tests/OnTheAccount.Tests
dotnet build game/OnTheAccount.csproj
tools/capture /tmp/lead --scene=career --seed=7 \
  --keys=pad.DpadDown@2.4,pad.DpadDown@2.7,pad.DpadDown@3,pad.DpadDown@3.3,pad.DpadDown@3.6,pad.DpadDown@3.9,pad.DpadDown@4.2,pad.DpadDown@4.5,pad.A@5,pad.A@5.7,pad.A@6.5,pad.A@7.3,pad.A@8 \
  --shots=2.15,4.8,5.5,7,8.6
tools/capture --stress --ships=20
```

The seed 23 voyage tests start with 12,000 extra pesos, move the flagship between harbours, set the battery to zero after testing its gate and arrange the pay ship’s surrender. They use the investigation commands, play the exchanges and reload after three verdicts and after settlement. A separate combat test engages a dismasted charter, waits for the surrender event and checks safe conduct after reload. The migration test opens a career saved by Stage 5 and compares two replays after 500 ticks. Captures inject inputs. Manual navigation, discovery, balance and physical controller comfort still need playtesting.
