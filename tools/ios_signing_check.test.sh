#!/usr/bin/env bash
# Tests for ios_signing_check.sh; every case builds fake certificates and profiles in a throwaway dir.
set -u
here=$(cd "$(dirname "$0")" && pwd)
C="$here/ios_signing_check.sh"
pass=0 fail=0
P7=fixture-pass-7f3a
dirs=()
trap 'for d in "${dirs[@]}"; do rm -rf "$d"; done' EXIT

ok()  { pass=$((pass+1)); }
bad() { fail=$((fail+1)); printf 'FAIL %s\n' "$1"; }
expect() { # expect <exit> <grep-pattern|-> <description> -- cmd...
  local want=$1 pat=$2 desc=$3; shift 4
  local out; out=$("$@" 2>&1); local got=$?
  LAST_OUT=$out
  if [ "$got" = "$want" ] && { [ "$pat" = - ] || grep -qE -e "$pat" <<<"$out"; }; then
    ok
  else
    bad "$desc"; printf '  exit %s (want %s)\n  %s\n' "$got" "$want" "${out//$'\n'/$'\n  '}"
  fi
}
expect_not() { if grep -qE -e "$1" <<<"$LAST_OUT"; then bad "$2"; else ok; fi; }

# mkcert <name> <subject>: key + self-signed cert in $T
mkcert() {
  openssl req -x509 -newkey rsa:2048 -nodes -keyout "$T/$1.key" -out "$T/$1.pem" -days 365 -subj "$2" 2>/dev/null
  openssl x509 -in "$T/$1.pem" -outform DER -out "$T/$1.der"
}
mkp12() { # mkp12 <cert-name> <password>
  openssl pkcs12 -export -inkey "$T/$1.key" -in "$T/$1.pem" -out "$T/$1.p12" -passout "pass:$2" \
    -keypbe PBE-SHA1-3DES -certpbe PBE-SHA1-3DES -macalg sha1 2>/dev/null
}
# mkprofile <cert-name> <out> [key=value overrides: team= appid= days= devices=1 gettask=1 devcert=<cert-name>]
mkprofile() {
  local cert=$1 out=$2; shift 2
  python3 -I - "$T" "$cert" "$out" "$@" <<'PY'
import plistlib, sys, datetime, subprocess
t, cert, out = sys.argv[1:4]
o = dict(a.split("=", 1) for a in sys.argv[4:])
exp = datetime.datetime.now(datetime.timezone.utc).replace(tzinfo=None) + datetime.timedelta(days=int(o.get("days", 365)))
p = {"TeamIdentifier": [o.get("team", "TEAMTEST01")], "Name": "demo profile", "UUID": "11111111-2222-3333-4444-555555555555",
     "ExpirationDate": exp,
     "Entitlements": {"application-identifier": o.get("appid", "TEAMTEST01.com.example.demo"), "get-task-allow": o.get("gettask") == "1"},
     "DeveloperCertificates": [open(f"{t}/{o.get('devcert', cert)}.der", "rb").read()]}
if o.get("devices"):
    p["ProvisionedDevices"] = ["00008030-000000000000002E"]
open(t + "/p.plist", "wb").write(plistlib.dumps(p))
subprocess.run(["openssl", "cms", "-sign", "-nodetach", "-outform", "DER", "-in", t + "/p.plist", "-signer", f"{t}/{cert}.pem",
                "-inkey", f"{t}/{cert}.key", "-out", out], check=True, stderr=subprocess.DEVNULL)
PY
}
check() { # check [pass]: run the checker on $T/good.p12 and $T/profile
  env -i PATH="$PATH" APPLE_TEAM_ID="${TEAM:-TEAMTEST01}" APPLE_DIST_P12_PASS="${1:-$P7}" IOS_BUNDLE_ID=com.example.demo \
    bash "$C" "$T/${P12:-good}.p12" "$T/profile"
}
fresh() { T=$(mktemp -d); dirs+=("$T"); P12=good; TEAM=TEAMTEST01; mkcert good "/CN=Apple Distribution: Test (TEAMTEST01)/OU=TEAMTEST01"; mkp12 good "$P7"; }

fresh; mkprofile good "$T/profile"
expect 0 "profile: demo profile 11111111-2222-3333-4444-555555555555" "good set passes and names the profile" -- check
expect_not "$P7" "the password never reaches the output"
expect 1 "FAIL" "wrong password" -- check wrong-pass

fresh; mkcert other "/CN=Apple Distribution: Test (TEAMTEST01)/OU=OTHERTEAM1"; mkp12 other "$P7"; P12=other; mkprofile other "$T/profile"
expect 1 "FAIL.*(OU|team)" "certificate of another team" -- check

fresh; mkprofile good "$T/profile" team=OTHERTEAM1
expect 1 "FAIL.*team" "profile of another team" -- check

fresh; mkprofile good "$T/profile" appid=TEAMTEST01.com.example.other
expect 1 "FAIL.*bundle" "profile for another bundle id" -- check

fresh; mkprofile good "$T/profile" days=-2
expect 1 "FAIL.*expire" "expired profile" -- check

fresh; mkprofile good "$T/profile" devices=1
expect 1 "FAIL.*ProvisionedDevices" "development-style profile with devices" -- check

fresh; mkprofile good "$T/profile" gettask=1
expect 1 "FAIL.*get-task-allow" "get-task-allow true" -- check

fresh; mkcert other "/CN=Apple Distribution: Test (TEAMTEST01)/OU=TEAMTEST01"; mkprofile good "$T/profile" devcert=other
expect 1 "FAIL.*certificate" "profile lists a different certificate" -- check

echo "$pass passed, $fail failed"
[ "$fail" = 0 ]
