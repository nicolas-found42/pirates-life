"""SYT-048. Check economic and reporting controls without assuming a PC gold trigger."""

import json
import shutil

from rendered import observation

LATEST = "Tom Blackwood - latest"
DATED = "Tom Blackwood - 4 March 1690"
GOVERNOR = "Control Courier brought new governor"
SEEDLINGS = "Control Courier brought sugar seedlings — local sugar production expands"
LOST = "The new governor was lost aboard Control Courier. The sitting officeholder remains."
EVENTS = {"neutral": "", "governor": GOVERNOR, "seedling": SEEDLINGS, "loss": ""}
ENTRIES = {
    "governor": "The Control Courier brought new governor to Havana.",
    "seedling": "The Control Courier landed sugar seedlings at Havana, boosting local crops and prosperity.",
}
WEALTH = {"neutral": 6600, "governor": 6850, "seedling": 6820, "loss": 6600}
ORDINARY = {"stock": 124.83, "buy": 33.50, "sell": 29.34}
EXPANDED = {"stock": 130.83, "buy": 32.57, "sell": 28.53}
DAY_THREE = {"Provisions": 12, "Sugar": 33, "Tobacco": 43, "Cloth": 64, "Luxuries": 170,
             "Hides": 19, "Logwood": 26, "Cocoa": 61, "Munitions": 128}
DAY_FIVE = dict(DAY_THREE, Sugar=34, Tobacco=42, Cloth=65, Luxuries=172)


def visible(frame):
    return [item["text"] for item in frame["labels"] if item["inView"]]


def courier(lines):
    return [line for line in lines if "Control Courier" in line]


def log_matches(lines, entry):
    if "Log" not in lines or "You anchor at Havana." not in lines:
        return False
    if not entry:
        return not courier(lines)
    return courier(lines) == [entry] and ("4 Mar 1690", entry) in zip(lines, lines[1:])


def visit(case, frames):
    title, port, merchant, governor, first, repeat = frames[:6]
    source = "seedling" if case == "reload" else case
    event = EVENTS[source]
    news = [event + "."] if event else []
    entry = ENTRIES.get(source)
    quote = EXPANDED if source == "seedling" else ORDINARY
    trade = visible(merchant)
    office = visible(governor)
    slots = [b["text"] for b in title["buttons"] if b["inView"] and b["enabled"]
             and b["text"].startswith("Continue\n")]
    production = ["Expanded sugar plantations (+0.45 t/day)."] if source == "seedling" else []
    price = f"Next full ton · Buy {quote['buy']:.2f} · Sell {quote['sell']:.2f} pesos"
    return {
        "slot": slots == ["Continue\n" + (DATED if case == "reload" else LATEST)],
        "port": "Havana  ·  4 March 1690" in visible(port) and courier(visible(port)) == news,
        "merchant": "Sugar" in trade and "The merchant" in trade and "4 March 1690" in trade
                    and [s for s in trade if "· Merchant " in s] == ["Your purse 700 · Merchant 6,600 pesos · 35.1 t free"],
        "stock": [s for s in trade if s.startswith("In your hold ")]
                 == [f"In your hold 0 t · At the merchant {quote['stock']:.2f} t"],
        "quote": [s for s in trade if s.startswith("Next full ton")] == [price],
        "governor": ("Governor Álvarez" if source == "governor" else "El alcalde") in office
                    and "4 March 1690" in office and courier(office) == news,
        "wealth": [s for s in office if "Wealth " in s] == [f"11,300 people   ·   Wealth {WEALTH[source]:,} pesos"],
        "production": [s for s in office if s.startswith("Expanded sugar plantations")] == production,
        "journal": log_matches(visible(first), entry),
        "repeat": log_matches(visible(repeat), entry),
    }


def saved_state(path):
    state = json.loads(path.read_text(encoding="utf-8"))
    return (state["world"]["day"], state["world"]["tick"], *(state["career"][key] for key in
            ("ports", "log", "inPort", "calendar", "company", "notebook")))


def visual(root, output, capture):
    seed = output / "content-runtime.seedling.career"
    dated = output / "market-seedling-saves" / (DATED + ".career")
    for case in ("neutral", "governor", "seedling", "reload"):
        name = "market-" + case
        saves = output / (name + "-saves")
        saves.mkdir()
        latest = saves / (LATEST + ".career")
        if case == "reload":
            shutil.copyfile(dated, saves / dated.name)
        else:
            shutil.copyfile(output / f"content-runtime.{case}.career", latest)
        keys = (
            "focus.Continue@.70,Enter@1.05,focus.Merchant@1.75,Enter@2.1,focus.Sugar@2.7,Enter@3.05,"
            "Escape@3.9,focus.Governor@4.4,Enter@4.75,Escape@5.55,Escape@6.1,"
            "focus.Ship%E2%80%99s%20log@6.65,Enter@7,Escape@7.85,focus.Ship%E2%80%99s%20log@8.4,Enter@8.75"
        )
        times = ".50,1.55,3.55,5.15,7.5,9.25"
        if case == "seedling":
            keys += ",Escape@9.65,focus.Save@10.10,Enter@10.45"
            times += ",11.05"
        frames, _ = capture(root, output, name, times, keys, (f"--saves={saves}",))
        actual = visit(case, frames)
        expected = dict.fromkeys(("slot", "port", "merchant", "stock", "quote", "governor", "wealth",
                                  "production", "journal", "repeat"), True)
        if case == "seedling":
            actual["save"] = f"Saved as {DATED}." in visible(frames[6]) and saved_state(seed) == saved_state(dated)
            expected["save"] = True
        if case == "reload":
            actual["loaded"] = (dated.read_bytes() == (saves / dated.name).read_bytes()
                                and saved_state(seed) == saved_state(dated) == saved_state(latest)
                                and saved_state(latest)[0] == 3.5)
            expected["loaded"] = True
        yield observation(
            f"SYT-048.ui.{case}.report", actual, expected,
            f"Havana {case}, 4 March 1690. Compare Merchant sugar and purse, Governor wealth and news, "
            "and two log reads. Seedlings uses Save and the next process continues that dated slot.",
        )


def local_report(sample, prices):
    local, report = sample["local"], sample["report"]
    return (
        report["origin"] == "havana" and report["source"] == "Your own visit"
        and report["day"] == int(sample["day"]) and not report["approximate"]
        and report["wealth"] == int(local["wealth"]) and report["population"] == local["population"]
        and report["governor"] == local["governor"] and report["event"] == local["tidings"]
        and report["prices"] == prices and prices.keys() == local["quotes"].keys()
    )


def simulation(branches):
    neutral = branches["neutral"]
    baseline = neutral["start"]["local"]
    # Day 5 resolves the overdue governor. Daily consumption and spending can
    # now move quotes and purse independently of the original cargo transfer.
    settled = {"neutral": (6600, 6600), "governor": (6847.51, 6604.12),
               "seedling": (6817.81, 6603.62), "loss": (5943.30, 6594.53)}
    for case, event in EVENTS.items():
        branch = branches[case]
        start, first, late = (branch[k] for k in ("start", "first", "afterDue"))
        port = first["local"]
        later = late["local"]
        due = [5] if case == "loss" else []
        message = ENTRIES.get(case)
        journal = [{"kind": "Port" if case == "governor" else "Trade", "day": 3.5,
                    "text": message}] if message else []
        expected_quote = EXPANDED if case == "seedling" else ORDINARY
        late_quote = ({"stock": 131.23, "buy": 32.51, "sell": 28.48} if case == "seedling"
                      else {"stock": 124.09, "buy": 33.61, "sell": 29.44})
        late_prices = dict(DAY_FIVE, Sugar=33) if case == "seedling" else DAY_FIVE
        expected_governor = "Governor Álvarez" if case == "governor" else "El alcalde"
        after_wealth, after_purse = settled[case]
        yield observation(
            f"SYT-048.content.{case}.market",
            {
                "approach": start["day"] == 3 and start["local"] == dict(baseline, due=due)
                            and not start["journal"] and not baseline["tidings"]
                            and baseline["wealth"] == baseline["purse"] == 6600
                            and baseline["quotes"]["Sugar"] == ORDINARY,
                "arrival": first["day"] == 3.5 and port["population"] == 11300
                           and port["deliveries"] == int(bool(event)) and port["governor"] == expected_governor
                           and port["wealth"] == WEALTH[case] and port["purse"] == 6600 and port["due"] == due,
                "trade": port["quotes"] == dict(baseline["quotes"], Sugar=expected_quote)
                         and port["sugarBonus"] == (0.45 if case == "seedling" else 0),
                "due": late["day"] == 5.5 and later["due"] == [] and later["governor"] == expected_governor
                       and later["population"] == 11300 and later["deliveries"] == int(bool(event))
                       and later["quotes"]["Sugar"] == late_quote and later["sugarBonus"] == port["sugarBonus"]
                       and later["wealth"] == after_wealth and later["purse"] == after_purse,
                "santiago": all(branch[k]["other"] == neutral[k]["other"] for k in ("start", "first", "afterDue"))
                            and first["other"]["population"] == 6650 and first["other"]["purse"] == 5000,
            },
            dict.fromkeys(("approach", "arrival", "trade", "due", "santiago"), True),
            f"Seed 21, Havana {case}. Fork the same courier approach. Compare day 3, day 3.5 and day 5.5 "
            "wealth and purse in pesos, sugar stock in tons, both quotes and unaffected Santiago.",
        )
        expiry = 63.5 if event else 0
        yield observation(
            f"SYT-048.content.{case}.news",
            {
                "headlines": port["tidings"] == event and port["tidingsUntil"] == expiry
                             and later["tidings"] == (LOST if case == "loss" else event)
                             and later["tidingsUntil"] == (65 if case == "loss" else expiry),
                "journal": first["journal"] == late["journal"] == journal,
                "report": local_report(start, DAY_THREE) and local_report(first, DAY_THREE)
                          and local_report(late, late_prices),
                "read": all(s["unchanged"] for s in branch.values()) and first == branch["repeat"],
                "reload": first == branch["reload"] and late == branch["loadedAfterDue"],
            },
            dict.fromkeys(("headlines", "journal", "report", "read", "reload"), True),
            f"Seed 21, Havana {case}. Compare dated reports, log and tidings before and after the deadline, "
            "read twice without mutating the save and advance both original and reloaded careers.",
        )
