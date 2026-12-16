import unittest
from unittest.mock import patch
from export_wcl_casts import client, export


class ExportTest(unittest.TestCase):
    @patch.dict("os.environ", {}, clear=True)
    @patch("sys.stdin.isatty", return_value=True)
    @patch("getpass.getpass", side_effect=["example-id", "example-secret"])
    @patch("export_wcl_casts.post")
    def test_hidden_check(self, post, prompt, tty):
        post.side_effect = [{"access_token": "example-token"},
                            {"data": {"rateLimitData": {"limitPerHour": 100}}}]
        self.assertIsNone(client(check=True))
        self.assertEqual(prompt.call_count, 2)
        self.assertEqual(post.call_args.args[:2], ("api/v2/client", "Bearer example-token"))

    @patch.dict("os.environ", {}, clear=True)
    @patch("sys.stdin.isatty", return_value=False)
    def test_no_piped_secrets(self, tty):
        with self.assertRaises(SystemExit):
            client(check=True)

    def test_filters_and_pages(self):
        queries = []
        def query(field):
            queries.append(field)
            if "fights(" in field:
                return {"fights": [{"id": 1, "startTime": 100, "endTime": 500}]}
            t = 200 if "startTime:100" in field else 400
            return {"events": {"data": [{"sourceID": 1, "type": "begincast"},
                                        {"sourceID": 2, "type": "cast"},
                                        {"sourceID": 1, "type": "cast", "timestamp": t}],
                               "nextPageTimestamp": 300 if t == 200 else None}}
        result = export(query, "abcdefgh12345678", 1, 1)
        self.assertEqual([200, 400], [r["timestamp"] for r in result["events"]])
        self.assertIn("startTime:300", queries[-1])
        self.assertNotIn("rankPercent", result)

    def test_bad_code(self):
        with self.assertRaises(ValueError):
            export(None, "broken", 1, 1)


if __name__ == "__main__":
    unittest.main()
