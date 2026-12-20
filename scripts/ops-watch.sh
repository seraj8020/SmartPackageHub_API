#!/bin/sh
# Alerts when the API health endpoint stays down. Runs outside the API process.
set -eu

url="${API_HEALTH_URL:-http://api:8080/healthz}"
threshold="${HEALTH_FAIL_THRESHOLD:-3}"
interval="${HEALTH_POLL_SECONDS:-30}"
fails=0
alerted=0

while true; do
  if curl -fsS --max-time 5 "$url" >/dev/null; then
    if [ "$alerted" -eq 1 ]; then
      echo "OPS RECOVERY: ${url} is healthy again"
      alerted=0
    fi
    fails=0
  else
    fails=$((fails + 1))
    echo "healthz failed (${fails}/${threshold})"
    if [ "$fails" -ge "$threshold" ] && [ "$alerted" -eq 0 ]; then
      echo "OPS ALERT: API healthz failed ${fails} times"
      if [ -n "${OPS_ALERT_WEBHOOK:-}" ]; then
        curl -fsS --max-time 10 \
          -H "Content-Type: application/json" \
          -d '{"jobName":"healthz","summary":"API healthz failed"}' \
          "$OPS_ALERT_WEBHOOK" || echo "OPS ALERT webhook failed"
      fi
      alerted=1
    fi
  fi
  sleep "$interval"
done
