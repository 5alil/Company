# Kafka users and ACLs (round-2 A-04)

`kafka-users.yaml` holds one Strimzi `KafkaUser` per service (SCRAM-SHA-512, `simple` authorization) for the cluster
`company-kafka`. Each user may write only the topics its service owns, read only the topics it consumes, and use only
its own consumer groups. Only `authz-api` may write `authz.effective-permissions.v1`, the topic every service trusts for
permissions.

| User | Writes | Reads |
|---|---|---|
| inventory-api | inventory.warehouses.v1, audit.entries.v1, authz.permission-manifests.v1, notification.realtime.v1, notification.realtime-topics.v1 | authz.effective-permissions.v1 |
| sales-api | audit.entries.v1, authz.permission-manifests.v1, notification.realtime.v1, notification.realtime-topics.v1, inventory.warehouses.v1.dlq | inventory.warehouses.v1, authz.effective-permissions.v1 |
| identity-api | identity.users.v1, identity.security-events.v1, audit.entries.v1, authz.permission-manifests.v1 | authz.effective-permissions.v1 |
| authz-api | authz.effective-permissions.v1, audit.entries.v1, authz.permission-manifests.v1, identity.users.v1.dlq, authz.permission-manifests.v1.dlq | identity.users.v1, authz.permission-manifests.v1, authz.effective-permissions.v1 |
| audit-api | authz.permission-manifests.v1, audit.entries.v1.dlq, identity.users.v1.dlq, identity.security-events.v1.dlq | audit.entries.v1, identity.users.v1, identity.security-events.v1, authz.effective-permissions.v1 |
| notification-api | (none) | notification.realtime.v1, notification.realtime-topics.v1, authz.effective-permissions.v1 |
| web-bff | (none) | authz.effective-permissions.v1 |

The YAML file is the source of truth; the table is a summary.

## Apply

```sh
kubectl apply -n kafka -f backend/deploy/kafka/kafka-users.yaml
```

Strimzi creates a Secret named after each user with the generated password (key `password`). Copy it into the
service's namespace, or use a replicator (for example reflector or external secrets). The Helm chart reads it as
`Kafka__SaslPassword` (`backend/deploy/helm/platform-service`).

## What the services need

| Setting | Value in Kubernetes |
|---|---|
| `Kafka__BootstrapServers` | the TLS listener, e.g. `company-kafka-kafka-bootstrap.kafka.svc:9093` |
| `Kafka__SecurityProtocol` | `SaslSsl` |
| `Kafka__SaslMechanism` | `ScramSha512` |
| `Kafka__SaslUsername` / `Kafka__SaslPassword` | the KafkaUser and its Secret |
| `Kafka__SslCaLocation` | Strimzi's cluster CA (`<cluster>-cluster-ca-cert`, key `ca.crt`) |

Outside `Development`, a service refuses to start with `Plaintext` or `SaslPlaintext` unless `Kafka__AllowPlaintext`
is `true`. Only the local many-pod compose stack (`docker-compose.multipod.yml`) sets that. Mutual TLS also works:
`SecurityProtocol: Ssl` with `SslCertificateLocation` and `SslKeyLocation`.

## Dead-letter topics (round-2 A-03)

Every consumed topic has a `<topic>.dlq` twin (1 partition, 14 days). A message that still fails after
`Kafka__ConsumerMaxAttempts` tries (default 10) goes there, with its headers plus `dlq-*` headers (consumer group,
error, attempts, source position, time). It is not dead-lettered while the service's database is down, so an outage
does not empty a topic into the DLQ. Create the `.dlq` topics with the cluster (Strimzi `KafkaTopic`, or as
`docker-compose.kafka.yml` does locally). Replay is manual for now.
