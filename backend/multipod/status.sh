#!/usr/bin/env sh
# Readiness of every pod of docker-compose.multipod.yml, asked from inside the nginx container (the .NET images have
# no curl). Usage, from backend/:   sh multipod/status.sh
set -u
project=company-multipod
for name in $(docker ps -a --filter "label=com.docker.compose.project=$project" --format '{{.Names}}' | sort); do
  case "$name" in *certs-init*|*nginx*) continue ;; esac
  state=$(docker inspect -f '{{.State.Status}}' "$name")
  ip=$(docker inspect -f "{{with index .NetworkSettings.Networks \"$project\"}}{{.IPAddress}}{{end}}" "$name")
  ready="-"
  if [ "$state" = "running" ] && [ -n "$ip" ]; then
    ready=$(docker exec ${project}-nginx-1 sh -c \
      "wget -q -T 3 -O /dev/null http://$ip:8080/health/ready && echo ready || echo NOT-READY" 2>/dev/null)
  fi
  printf '%-38s %-8s %-15s %s\n' "$name" "$state" "${ip:--}" "$ready"
done
