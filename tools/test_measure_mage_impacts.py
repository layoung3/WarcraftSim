import unittest
from unittest.mock import Mock

from measure_mage_impacts import damage, match, simulated, summarize


def event(time, kind="damage", **changes):
    return dict(dict(type=kind, timestamp=time, abilityGameID=10181,
                     sourceID=3, fight=12, targetID=9, targetInstance=2, amount=400), **changes)


def parse(*casts):
    return dict(reportCode="a1b2c3d4e5f6g7h8", fightID=12, sourceID=3,
                startTime=1000, endTime=9000, rankPercent=99.5,
                events=[event(time, "cast") for time in casts])


class ImpactTiming(unittest.TestCase):
    def test_exact_target_source_rank_and_fight(self):
        hits = [event(1050, tick=True), event(1050, sourceID=8), event(1050, fight=13),
                event(1050, targetInstance=3), event(1050, targetID=2), event(1050, abilityGameID=25304),
                event(2000), event(4000, amount=0), event(8100), event(9100)]
        self.assertEqual(list(match(parse(1000, 4000, 6000, 8900), hits, 2000)),
                         [(10181, 1000), (10181, None), (10181, None), (10181, None)])

    def test_overlaps_fail_closed_in_both_directions(self):
        self.assertEqual(list(match(parse(1000, 2200), [event(2300)], 2000)),
                         [(10181, None), (10181, None)])
        self.assertEqual(list(match(parse(1000), [event(1400), event(1500)], 2000)),
                         [(10181, None)])

    def test_damage_paging_and_stall(self):
        pages = [{"events": {"nextPageTimestamp": 5000, "data": [event(2200)]}},
                 {"events": {"nextPageTimestamp": None, "data": [event(5100)]}}]
        query = Mock(side_effect=pages)
        self.assertEqual([e["timestamp"] for e in damage(query, parse(1000))], [2200, 5100])
        self.assertIn("sourceID:3,startTime:5000", query.call_args.args[0])
        with self.assertRaises(ValueError):
            list(damage(Mock(return_value=pages[0]), parse(1000)))

    def test_sim_execution_and_duplicate_reports(self):
        cast = dict(sourceActorKey="mage", targetActorKey="target", abilityKey="frostbolt",
                    abilityExecutionId="x", type=4, timeSeconds=0)
        hit = dict(cast, type=6, amount=10, timeSeconds=.5)
        timeline = [cast, dict(hit, abilityExecutionId="other"), dict(hit, isPeriodic=True),
                    dict(hit, targetActorKey="add"), hit]
        sim = simulated({"rawServerResponse": {"sim": {"run": {"timeline": timeline}}}})
        p = parse(1000, 5000)
        fetch = Mock(return_value=[event(1000), event(6200)])
        result = summarize([p, p, dict(p, sourceID=9, rankPercent=98)], fetch, sim=sim)
        fetch.assert_called_once_with(p)
        self.assertEqual(result["playerFights"], 1)
        self.assertEqual(result["spells"], [dict(spell="frostbolt", spellID=10181, playerFights=1,
                         casts=2, matched=2, medianMs=600, p90Ms=1200, simHits=1,
                         simMedianMs=500, simMinusLogMs=-100)])


if __name__ == "__main__":
    unittest.main()
