"""Offline coverage for the public Mage leaderboard importer."""
import unittest
from unittest.mock import Mock

from forever_wcl import collect, match


class RankedCasts(unittest.TestCase):
    def setUp(self):
        self.candidate = dict(name="Example", server={"id": 14}, spec="Fire",
                              report={"code": "abcd1234EFGH5678", "fightID": 9})
        self.candidate["class"] = "Mage"
        self.player = dict(self.candidate, id=12000, amount=901, rankPercent=99)
        self.fight = dict(fightID=9, encounter={"id": 3337}, kill=1, size=20, difficulty=3, partition=1,
                          roles={"dps": {"characters": [self.player]}})
        self.report = dict(rankings={"data": [self.fight]},
                           fights=[dict(id=9, encounterID=3337, kill=True, startTime=20, endTime=300)],
                           masterData=dict(actors=[dict(name="Example", id=7, subType="Mage")],
                                           abilities=[dict(gameID=10199, name="Fire Blast")]))

    def test_actor_not_character_id(self):
        encounter = dict(zone={"id": 3002}, name="Bandalar", characterRankings={"rankings": [self.candidate]})
        event = dict(type="cast", timestamp=280, sourceID=7, abilityGameID=10199)
        query = Mock(side_effect=[{"worldData": {"encounter": encounter}},
                                  {"reportData": {"report": self.report}},
                                  {"reportData": {"report": {"events": {"data": [event]}}}}])
        parse, = collect(query, 3337, "Fire", 1)
        self.assertEqual((7, 99, 901, 300), tuple(parse[k] for k in ("sourceID", "rankPercent", "dps", "endTime")))
        self.assertEqual("Fire Blast", parse["events"][0]["abilityName"])
        self.assertIn("sourceID:7,", query.call_args.args[0])

    def test_rejects_wrong_rank_spec_server_fight_or_actor(self):
        for change in [dict(rankPercent=98.99), dict(spec="Frost"), dict(server={"id": 15})]:
            with self.subTest(change=change):
                self.fight["roles"]["dps"]["characters"] = [dict(self.player, **change)]
                self.assertIsNone(match(self.report, self.candidate, 3337, "Fire"))
        self.fight["roles"]["dps"]["characters"] = [self.player]
        self.assertIsNone(match(self.report, self.candidate, 3342, "Fire"))
        self.report["masterData"]["actors"].append(dict(name="Example", id=8, subType="Mage"))
        self.assertIsNone(match(self.report, self.candidate, 3337, "Fire"))


if __name__ == "__main__":
    unittest.main()
