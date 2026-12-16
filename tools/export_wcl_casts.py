"""Export one public Warcraft Logs fight and player for the Mage cast analyzer."""
import argparse
import base64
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


def client():
    pair = os.environ["WCL_CLIENT_ID"] + ":" + os.environ["WCL_CLIENT_SECRET"]
    auth = "Basic " + base64.b64encode(pair.encode()).decode()
    token = post("oauth/token", auth, b"grant_type=client_credentials",
                 "application/x-www-form-urlencoded")["access_token"]

    def query(fields):
        body = json.dumps({"query": "{reportData{" + fields + "}}"}).encode()
        response = post("api/v2/client", "Bearer " + token, body, "application/json")
        if response.get("errors"):
            raise ValueError("Warcraft Logs rejected the query. Check the report and its visibility.")
        return response["data"]["reportData"]["report"]
    return query


def export(query, code, fight, source):
    if not re.fullmatch("[a-zA-Z0-9]{16}", code) or min(fight, source) < 1:
        raise ValueError("Expected a public report code and positive fight and player IDs.")
    report = f'report(code:"{code}")'
    fights = query(report + "{fights(fightIDs:[" + str(fight) + "]){id startTime endTime}}")["fights"]
    row = next((item for item in fights if item["id"] == fight), None)
    if row is None:
        raise ValueError("Fight not found.")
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
    return {"label": f"{code} fight {fight}", "sourceID": source, "startTime": start, "events": events}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("code")
    parser.add_argument("fight", type=int)
    parser.add_argument("source", type=int)
    args = parser.parse_args()
    if not all(os.getenv(key) for key in ("WCL_CLIENT_ID", "WCL_CLIENT_SECRET")):
        sys.exit("Configure WCL_CLIENT_ID and WCL_CLIENT_SECRET in the local environment.")
    try:
        print(json.dumps(export(client(), args.code, args.fight, args.source)))
    except (KeyError, TypeError, ValueError, OSError) as error:
        sys.exit(f"Export failed ({type(error).__name__}). Check API credentials, rate limits and report access.")
