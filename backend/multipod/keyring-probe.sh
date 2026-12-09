#!/usr/bin/env sh
# Can every Web.Bff pod read the cookies every other pod writes? (shared Data Protection ring, plan §8, phase C6)
# For each pod A: GET /bff/auth/login on A (A protects the sign-in cookie with its current key); then POST
# /bff/auth/token with that cookie to every pod B. B answers "Invalid callback" when it could read the cookie (it got
# as far as checking the callback) and "No sign-in in progress" when it could not. Identity is never called.
# Runs curl from the .NET SDK image on the compose network (pods are not published). Usage, from backend/:
#   sh multipod/keyring-probe.sh
set -u
project=company-multipod
pods=$(docker ps --filter "label=com.docker.compose.project=$project" --filter "label=com.docker.compose.service=web-bff" \
         --format '{{.Names}}' | sort)
targets=""
for p in $pods; do
  ip=$(docker inspect -f "{{with index .NetworkSettings.Networks \"$project\"}}{{.IPAddress}}{{end}}" "$p")
  targets="$targets ${p#${project}-}=$ip"
done
docker run --rm --network $project mcr.microsoft.com/dotnet/sdk:10.0 sh -c '
  for a in '"$targets"'; do
    an=${a%%=*}; aip=${a#*=}
    cookie=$(curl -s -o /dev/null -D - "http://$aip:8080/bff/auth/login?state=probe" | tr -d "\r" \
             | sed -n "s/^[Ss]et-[Cc]ookie: \(company.signin=[^;]*\).*/\1/p")
    [ -n "$cookie" ] || { echo "$an: no sign-in cookie"; continue; }
    line="cookie from $an:"
    for b in '"$targets"'; do
      bn=${b%%=*}; bip=${b#*=}
      body=$(curl -s -H "Cookie: $cookie" -H "Content-Type: application/json" \
             -d "{\"code\":\"x\",\"state\":\"probe\"}" "http://$bip:8080/bff/auth/token")
      case "$body" in
        *"Invalid callback"*) r=read ;;
        *"No sign-in in progress"*) r=UNREADABLE ;;
        *) r="other: $(echo "$body" | cut -c1-60)" ;;
      esac
      line="$line  $bn=$r"
    done
    echo "$line"
  done'
