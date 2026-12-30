#!/usr/bin/env python3
"""Development-only JWT minting, for machines without the .NET SDK (`dotnet user-jwts` replacement).

Usage:
  python3 backend/scripts/dev-jwt.py init                 # create a random 32-byte HS256 signing key
  python3 backend/scripts/dev-jwt.py token dev-teller Teller [hours]

The key is written to the API's user-secrets folder (outside the repo), in the same shape `dotnet user-jwts`
uses, so the API picks it up in Development. These are DEVELOPMENT keys only: production must use the bank's
OIDC identity provider (Authentication:Schemes:Bearer:Authority), never a shared symmetric key.
"""
import base64
import hashlib
import hmac
import json
import os
import secrets
import sys
import time
from pathlib import Path

SECRETS_DIR = Path(os.environ.get(
    "API_USER_SECRETS_DIR",
    Path.home() / ".microsoft/usersecrets/banking-platform-api-6c1f0f3e"))
SECRETS_FILE = SECRETS_DIR / "secrets.json"
KEYS = "Authentication:Schemes:Bearer:SigningKeys"
ISSUER = "dotnet-user-jwts"
AUDIENCES = ["http://localhost:5080", "https://localhost:7080"]


def b64url(data: bytes) -> str:
    return base64.urlsafe_b64encode(data).rstrip(b"=").decode()


def init() -> None:
    SECRETS_DIR.mkdir(parents=True, exist_ok=True)
    data = json.loads(SECRETS_FILE.read_text()) if SECRETS_FILE.exists() else {}
    data[KEYS] = [{
        "Id": secrets.token_hex(4),
        "Issuer": ISSUER,
        "Value": base64.b64encode(secrets.token_bytes(32)).decode(),
        "Length": 32,
    }]
    SECRETS_FILE.write_text(json.dumps(data, indent=2))
    os.chmod(SECRETS_FILE, 0o600)
    print(f"New random signing key written to {SECRETS_FILE}")


def token(name: str, role: str, hours: float = 8) -> str:
    key = json.loads(SECRETS_FILE.read_text())[KEYS][0]
    now = int(time.time())
    header = {"alg": "HS256", "typ": "JWT"}
    payload = {"unique_name": name, "sub": name, "jti": secrets.token_hex(4), "role": role,
               "aud": AUDIENCES, "nbf": now, "iat": now, "exp": now + int(hours * 3600), "iss": key["Issuer"]}
    signing_input = f"{b64url(json.dumps(header).encode())}.{b64url(json.dumps(payload).encode())}"
    sig = hmac.new(base64.b64decode(key["Value"]), signing_input.encode(), hashlib.sha256).digest()
    return f"{signing_input}.{b64url(sig)}"


if __name__ == "__main__":
    if len(sys.argv) >= 2 and sys.argv[1] == "init":
        init()
    elif len(sys.argv) >= 4 and sys.argv[1] == "token":
        print(token(sys.argv[2], sys.argv[3], float(sys.argv[4]) if len(sys.argv) > 4 else 8))
    else:
        sys.exit(__doc__)
