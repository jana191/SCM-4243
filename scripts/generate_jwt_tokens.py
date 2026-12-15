#!/usr/bin/env python3
import base64, hashlib, hmac, json, os, time
from pathlib import Path

root = Path(__file__).resolve().parent.parent
key_file = Path(os.environ.get("JWT_KEY_FILE", Path.home() / ".scm-4243-jwt-key"))
key = base64.b64decode(key_file.read_text().strip())
if len(key) < 32:
    raise SystemExit("JWT signing key must contain at least 32 bytes.")

cfg = json.loads((root / "RentalService" / "appsettings.json").read_text())
issuer, audience = cfg["Jwt"]["Issuer"], cfg["Jwt"]["Audience"]
out_dir = root / "RentalService" / ".local-tokens"
out_dir.mkdir(exist_ok=True)

def b64u(b):
    return base64.urlsafe_b64encode(b).rstrip(b"=").decode()

def make_token(name, role):
    now = int(time.time())
    header = {"alg": "HS256", "typ": "JWT"}
    payload = {
        "iss": issuer, "aud": audience, "sub": name,
        "iat": now, "nbf": now, "exp": now + 3600,
        "http://schemas.microsoft.com/ws/2008/06/identity/claims/role": role,
        "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name": name,
    }
    unsigned = b64u(json.dumps(header, separators=(",", ":")).encode()) + "." + \
               b64u(json.dumps(payload, separators=(",", ":")).encode())
    sig = hmac.new(key, unsigned.encode(), hashlib.sha256).digest()
    return unsigned + "." + b64u(sig)

for name, role, file in [("demo-admin", "Admin", "admin.jwt"), ("demo-user", "User", "user.jwt")]:
    (out_dir / file).write_text(make_token(name, role))

print("Admin and User tokens generated in RentalService/.local-tokens/ (valid 60 minutes).")
