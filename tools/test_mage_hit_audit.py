import unittest

from mage_hit_audit import hits


class MageHitAudit(unittest.TestCase):
    def test_player_intersection_excludes_neighbors_periodics_and_misses(self):
        player = dict(source=4, fight=9)
        hit = dict(type="damage", sourceID=4, fight=9, abilityGameID=18809,
                   targetID=8, amount=1200, hitType=1)
        power = dict(hit, type="applybuff", targetID=4, abilityGameID=12042)
        fury = dict(power, abilityGameID=20572)
        events = [dict(hit, fight=10), dict(hit, sourceID=5), hit, power, fury,
                  dict(hit, tick=True), dict(hit, amount=0), dict(hit, hitType=2),
                  dict(power, type="removebuff"), dict(hit, abilityGameID=10274)]
        self.assertEqual(list(hits(events, player)), [
            (("pyroblast", "off", "hit"), 1200),
            (("pyroblast", "arcane-power+cp173-orc-blood-fury", "crit"), 1200),
            (("arcane-missiles", "cp173-orc-blood-fury", "hit"), 1200)])

    def test_simulated_impact_after_buff_expires(self):
        pulse = dict(type=6, sourceActorKey="mage", abilityKey="arcane-missiles",
                     isChannelTick=True, amount=400, isCritical=False)
        power = dict(pulse, type=9, abilityKey="arcane-power")
        events = [power, pulse, dict(power, type=10), pulse, dict(pulse, isPeriodic=True)]
        self.assertEqual([key[1] for key, _ in hits(events)], ["arcane-power", "off"])
