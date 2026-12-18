import base64
import getpass
import warnings
from urllib.error import HTTPError
import json
import os
import sys
from urllib.request import Request, build_opener, HTTPRedirectHandler


class DatabaseLimit(Exception):
    pass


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


def client():
    pair = credential("WCL_CLIENT_ID", "Client ID") + ":" + credential("WCL_CLIENT_SECRET", "Client Secret")
    auth = "Basic " + base64.b64encode(pair.encode()).decode()
    token = post("oauth/token", auth, b"grant_type=client_credentials",
                 "application/x-www-form-urlencoded")["access_token"]


    def query(fields):
        selection = fields
        body = json.dumps({"query": "{" + selection + "}"}).encode()
        response = post("api/v2/client", "Bearer " + token, body, "application/json")
        if response.get("errors"):
            if any("no database points remaining" in e["message"].lower() for e in response["errors"]):
                raise DatabaseLimit()
            raise ValueError("Warcraft Logs rejected the query. Check the report and its visibility.")
        return response["data"]
    return query

