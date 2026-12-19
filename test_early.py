import unittest
from pathlib import Path
from tempfile import TemporaryDirectory

from collect import PRE_START, DAY, save
from early import STOP, dates, discover_dates, prioritize


class DateDiscoveryTests(unittest.TestCase):
    def test_page_checkpoint_and_overlap(self):
        def query(q):
            calls.append(q)
            rows = [dict(code=c*16, startTime=t, endTime=u, zone={'id': z}) for c,t,u,z in [
                ('A', PRE_START-9000, PRE_START+9000, 3002),
                ('B', STOP, STOP+9000, 3002),
                ('C', PRE_START-9000, PRE_START, 3002),
                ('D', PRE_START, PRE_START+5000, 500)]]
            return {'reportData': {'reports': {
                'data': rows if 'guildID' in q else [], 'has_more_pages': 'page:1)' in q}}}
        with TemporaryDirectory() as temp:
            calls = []
            cache = Path(temp)
            save(cache/'early-guilds.json', [11])
            self.assertFalse(discover_dates(query, cache, budget=5))
            self.assertEqual(len(calls), 5)
            self.assertTrue(discover_dates(query, cache))
            self.assertEqual(len(calls), 6)
            self.assertEqual(dates(cache), {'A'*16: PRE_START})

    def test_daily_order_and_fallback(self):
        with TemporaryDirectory() as temp:
            cache = Path(temp)
            (cache/'full').mkdir()
            (cache/'full'/'A.json').touch()
            wanted = dict.fromkeys('XABCDE', set())
            direct = dict(A=PRE_START, B=PRE_START, C=PRE_START, D=PRE_START+DAY, E=STOP-1)
            result = prioritize(cache, STOP, wanted, direct)
            self.assertEqual(list(result), list('BDECXA'))
            self.assertEqual(result, wanted)
