"""Offline coverage for the public Mage leaderboard importer."""
import unittest
from unittest.mock import Mock

from forever_wcl import collect, match
from mage_benchmark_logs import innervate_times, qualify, summarize_events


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

    def test_other_caster_requires_verified_class_and_percentile(self):
        self.player.update({"class": "Warlock", "spec": "Destruction", "rankPercent": 95})
        self.report["masterData"]["actors"][0]["subType"] = "Warlock"
        def select():
            return match(self.report, self.candidate, 3337, "Destruction", 95, "Warlock")
        self.candidate.update({"class": "Warlock", "spec": "Destruction"})
        self.assertEqual(select()[:2], (7, 95))
        self.player["rankPercent"] = 94.99
        self.assertIsNone(select())
        self.player["rankPercent"] = 99
        self.report["masterData"]["actors"][0]["subType"] = "Mage"
        self.assertIsNone(select())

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


    def test_benchmark_requires_gear_and_exact_kill_with_95_floor(self):
        self.player.update(rankPercent=95)
        self.fight.update(duration=280)
        gear = [dict(id=226929+i, itemLevel=62) for i in range(17)]
        reference = {i["id"] for i in gear}
        self.report["events"] = dict(data=[dict(sourceID=7, fight=9, gear=gear)])

        def check():
            return qualify(self.report, self.candidate, 3337, "Fire", reference)

        self.assertEqual(check()["shared"], 16)
        self.assertIsNone(match(self.report, self.candidate, 3337, "Fire"))
        self.player.update(rankPercent=94.99)
        self.assertIsNone(check())
        self.player.update(rankPercent=95)
        self.fight.update(duration=279)
        self.assertIsNone(check())
        self.fight.update(duration=280)
        gear[0]["itemLevel"] = 101
        self.assertIsNone(check())
        gear[0]["itemLevel"] = 62
        reference.clear()
        self.assertIsNone(check())

    def test_only_incoming_innervate_applications_during_this_kill(self):
        row = dict(startMs=1000, source=7, fight=9, seconds=30)
        buff = dict(type="applybuff", timestamp=9701, sourceID=1, targetID=7, fight=9, abilityGameID=29166)
        events = [buff, dict(buff, sourceID=2, timestamp=5010), dict(buff, targetID=2),
                  dict(buff, type="cast"), dict(buff, type="removebuff"), dict(buff, fight=8),
                  dict(buff, timestamp=999), dict(buff, timestamp=31000), dict(buff, abilityGameID=12042)]
        self.assertEqual(innervate_times(row, events), [4.01, 8.701])

    def test_snapshot_separates_instances_and_ignores_foreign_casts(self):
        row = dict(startMs=50, source=7, fight=9)
        cast = dict(type="cast", timestamp=51, sourceID=7, fight=9, abilityGameID=10199,
                    classResources=[dict(type=0, amount=800, max=900)], spellPower=555)
        hit = dict(cast, type="damage", targetID=11, amount=240)
        result = summarize_events(row, [dict(cast, fight=8), dict(cast, sourceID=1), cast,
                                        hit, dict(hit, targetInstance=2, amount=80)])
        self.assertEqual(result["casts"], [[1, 10199, 800, 900, 555]])
        self.assertEqual(result["secondaryShare"], 25)
        self.assertEqual(result["damage"], {10199: 320})


if __name__ == "__main__":
    unittest.main()
