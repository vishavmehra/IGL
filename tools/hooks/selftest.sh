#!/usr/bin/env bash
# Self-test of the pre-commit hook, in a throwaway repository. Run: bash tools/hooks/selftest.sh
here=$(cd "$(dirname "$0")" && pwd)
root=$(cd "$here/../.." && pwd)
tmp=$(mktemp -d) || exit 1
trap 'rm -rf "$tmp"' EXIT
cd "$tmp" && git init -q . || exit 1
failed=0
check() { # expected exit code, label, file name, content
  git rm -rqf --cached . >/dev/null 2>&1
  printf '%s\n' "$4" > "$3"
  git add -f -- "$3"
  bash "$here/pre-commit" >/dev/null; got=$?
  if [ "$got" = "$1" ]; then echo "PASS  $2"; else echo "FAIL  $2 (exit $got)"; failed=1; fi
}
# Built in two pieces, so this file does not trip the hook itself.
fake='0123456789abcdefghijABCDEFGHIJ0123'
check 1 "fake key assigned to a name is blocked" settings.txt "NEBIUS_API_KEY=$fake"
check 1 "fake key with a known prefix is blocked" notes.txt "use sk-ant-$fake here"
check 1 "fake quoted token in code is blocked" tool.py "token = \"$fake\""
check 1 "fake private key is blocked" id.pem "-----BEGIN RSA ""PRIVATE KEY-----"
check 1 ".env is blocked" .env "A=b"
check 0 "ordinary code passes" code.cs 'var key = Strings.UiInitialsHelpSaveKeys; // task-1234567890123456789012345'
cp "$root/.env.example" example
check 0 ".env.example passes" .env.example "$(cat example)"
exit $failed
