"""The shipyard's order book. Each line gives the name, length on deck and total number of guns."""
CLASSES = {
    "pinnace": [("war_canoe", 18, 8), ("pinnace", 20, 10), ("mail_runner", 22, 12)],
    "sloop": [("sloop", 24, 12), ("sloop_of_war", 26, 16), ("royal_sloop", 28, 20)],
    "brig": [("brigantine", 34, 20), ("brig", 36, 24), ("brig_of_war", 39, 32)],
    "barque": [("coastal_barque", 30, 12), ("barque", 32, 16), ("ocean_barque", 34, 16)],
    "fluyt": [("fluyt", 36, 8), ("large_fluyt", 39, 12), ("west_indiaman", 42, 16)],
    "merchant": [("merchantman", 42, 16), ("large_merchantman", 45, 20), ("east_indiaman", 48, 20)],
    "frigate": [("frigate", 44, 32), ("large_frigate", 47, 40), ("ship_of_the_line", 52, 48)],
    "war": [("fast_galleon", 42, 24), ("war_galleon", 45, 32), ("flag_galleon", 49, 40)],
    "treasure": [("trade_galleon", 46, 20), ("royal_galleon", 50, 32), ("treasure_galleon", 54, 40)],
}
SHIPS = {name: (family, tier, length, guns)
         for family, group in CLASSES.items() for tier, (name, length, guns) in enumerate(group)}
WRECKS = ("wreck_1", "wreck_2", "wreck_3")

if __name__ == "__main__":
    print(*SHIPS, *WRECKS, sep="\n")
