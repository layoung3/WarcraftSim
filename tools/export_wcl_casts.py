"""Export one public Warcraft Logs fight and player for the Mage cast analyzer."""
import argparse
import base64
import getpass
import warnings
from urllib.error import HTTPError
import json
import os
import re
import sys
from urllib.request import Request, build_opener, HTTPRedirectHandler


class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, *args):
        return None


def post(path, auth, payload, mime):
    request = Request("https://www.warcraftlogs.com/" + path, data=payload,
                      headers={"Authorization": auth, "Content-Type": mime})
    with build_opener(NoRedirect).open(request, timeout=30) as response:
        return json.load(response)


def credential(key, label):
    if os.getenv(key):
        return os.environ[key]
    if not sys.stdin.isatty():
        sys.exit(f"Set {key} or use an interactive terminal.")
    with warnings.catch_warnings():
        warnings.simplefilter("error", getpass.GetPassWarning)
        try:
            value = getpass.getpass(f"Warcraft Logs {label} (hidden): ").strip()
        except getpass.GetPassWarning:
            sys.exit("Cannot hide input. Use an interactive terminal.")
    if not value:
        sys.exit(f"Missing {label}.")
    return value


def client(check=False, *, root=False):
    pair = credential("WCL_CLIENT_ID", "Client ID") + ":" + credential("WCL_CLIENT_SECRET", "Client Secret")
    auth = "Basic " + base64.b64encode(pair.encode()).decode()
    token = post("oauth/token", auth, b"grant_type=client_credentials",
                 "application/x-www-form-urlencoded")["access_token"]

    if check:
        response = post("api/v2/client", "Bearer " + token,
                        b'{"query":"{rateLimitData{limitPerHour}}"}', "application/json")
        if response.get("errors") or not isinstance(response["data"]["rateLimitData"]["limitPerHour"], (int, float)):
            raise ValueError("API check failed.")
        return

    def query(fields):
        selection = fields if root else "reportData{" + fields + "}"
        body = json.dumps({"query": "{" + selection + "}"}).encode()
        response = post("api/v2/client", "Bearer " + token, body, "application/json")
        if response.get("errors"):
            raise ValueError("Warcraft Logs rejected the query. Check the report and its visibility.")
        return response["data"] if root else response["data"]["reportData"]["report"]
    return query


def export(query, code, fight, source):
    if not re.fullmatch("[a-zA-Z0-9]{16}", code) or min(fight, source) < 1:
        raise ValueError("Expected a public report code and positive fight and player IDs.")
    report = f'report(code:"{code}")'
    fights = query(report + "{fights(fightIDs:[" + str(fight) + "]){id startTime endTime}}")["fights"]
    row = next((item for item in fights if item["id"] == fight), None)
    if row is None:
        raise ValueError("Fight not found.")
    return casts(query, code, row, source)


def casts(query, code, row, source):
    fight = row["id"]
    report = f'report(code:"{code}")'
    start, end = row["startTime"], row["endTime"]
    cursor = start
    events = []
    while cursor <= end:
        page = query(report + "{events(dataType:Casts,fightIDs:[" + str(fight) +
                     f"],sourceID:{source},startTime:{cursor},endTime:{end},limit:10000)" +
                     "{data nextPageTimestamp}}")["events"]
        events.extend(e for e in page["data"] if e.get("type") == "cast" and e.get("sourceID") == source)
        following = page.get("nextPageTimestamp")
        if following is None:
            break
        if following <= cursor:
            raise ValueError("Pagination stalled. No partial export was written.")
        cursor = following
    if not events:
        raise ValueError("No casts found for that source in this fight.")
    return {"label": f"{code} fight {fight}", "sourceID": source, "startTime": start, "endTime": end, "events": events}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="Verify OAuth and API access without exporting.")
    parser.add_argument("code", nargs="?")
    parser.add_argument("fight", type=int, nargs="?")
    parser.add_argument("source", type=int, nargs="?")
    args = parser.parse_args()
    try:
        if args.check:
            if args.code is not None:
                parser.error("Use --check alone.")
            client(check=True)
            print("Warcraft Logs OAuth and public API access verified.")
        elif args.source is None:
            parser.error("Supply a report code, fight ID and source ID, or use --check.")
        else:
            print(json.dumps(export(client(), args.code, args.fight, args.source)))
    except HTTPError as error:
        sys.exit(f"Warcraft Logs returned HTTP {error.code}. Check credentials, rate limits and access.")
    except (KeyboardInterrupt, EOFError):
        sys.exit("Cancelled.")
    except (KeyError, TypeError, ValueError, OSError) as error:
        sys.exit(f"Request failed ({type(error).__name__}). Check API credentials, rate limits and report access.")
