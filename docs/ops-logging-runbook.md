# Production logging and troubleshooting

The API writes structured logs to the console and to Seq. OpenTelemetry traces go to the same Seq instance. Seq is not published on a public port.

## Open Seq on a VM

```bash
ssh -L 8081:127.0.0.1:8081 USER@VM
```

Then open http://localhost:8081.

## Investigate one failed request

1. Note the time, screen, society, and person or package.
2. Copy `X-Correlation-Id` from the API response. Unhandled errors also return that value as `traceId`.
3. In Seq, search `CorrelationId = '<id>'` or the trace id.
4. If Seq has no events, run `docker logs sph-api --since 30m` and search for the same id or `Unhandled exception`.
5. Confirm `GET /healthz`. If it fails, check `docker logs sph-ops-watch` for `OPS ALERT`.

## What alerts

- `sph-ops-watch` logs `OPS ALERT` when `/healthz` fails three times. It also POSTs `OpsJobAlerts__AlertWebhookUrl` when that value is set.
- The API emails or webhooks `OpsJobAlerts` when health checks stay unhealthy, or when at least 10 HTTP 5xx responses occur within 5 minutes.
- Background job failures still use the same ops email and webhook.
