import json
from pathlib import Path
import re
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

import collect
import refresh
import spec_leads


class RefreshTests(unittest.TestCase):
    def test_unranked(self):
        self.assertIsNone(collect.percentile({'rankPercent': '-'}))
        self.assertIsNone(collect.percentile({}))
        self.assertEqual(collect.percentile({'rankPercent': '98'}), 98)

    def test_pagination_resume_and_deduplication(self):
        calls = set()

        def query(fields):
            cls, spec = re.findall('"([A-Za-z]+)"', fields)
            page = int(re.search(r'page:(\d+)', fields)[1])
            self.assertNotIn(fields, calls)
            calls.add(fields)
            row = dict(startTime=collect.PRE_START, duration=1000,
                       report=dict(code='A'*16), spec=spec, **{'class': cls})
            return {'worldData': {'encounter': {'characterRankings': {
                'rankings': [row], 'hasMorePages': page == 1}}}}

        with TemporaryDirectory() as root:
            cache = Path(root)
            end = collect.POST_START + 10000
            self.assertFalse(spec_leads.scan(cache, end, query, 20, 32))
            self.assertEqual(len(calls), 32)
            self.assertTrue(spec_leads.scan(cache, end, query, 20))
            self.assertEqual(len(calls), 880)
            self.assertEqual(json.loads(next(cache.rglob('reports.json')).read_text()), ['A'*16])

    def test_publish_on_pause_and_final_download(self):
        with TemporaryDirectory() as root, patch('refresh.client'), patch('refresh.scan', return_value=True), \
                patch('refresh.time.sleep'), patch('refresh.subprocess.run') as publish, \
                patch('refresh.newest', side_effect=[1, 1, 2]), \
                patch('refresh.collect.download', side_effect=[collect.Quota(60), collect.Quota(60), []]):
            cache = Path(root)
            collect.save(cache / 'progress-123.json', {'depth': 20})
            refresh.run(cache, 123, Path('/example'))
            self.assertEqual(publish.call_count, 2)
            self.assertTrue(json.loads((cache / 'progress-123.json').read_text())['finished'])


if __name__ == '__main__':
    unittest.main()
