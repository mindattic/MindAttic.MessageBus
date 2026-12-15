# MindAttic.MessageBus: design

Status: accepted direction (owner, 2026-10-27); partly built (solution, `mbus install`, Contracts, Client). Ticket
M.RLY-T1. Renamed from MindAttic.MessageBus and cut to one machine on 2026-12-15 (M.RLY-T180). The bus may ride over
MindAttic.Helm's mesh later.

## 1. What MessageBus is

MessageBus is the one way MindAttic apps send each other messages on one machine. It is:

- **a message server** that runs in the background on the machine: NATS with JetStream;
- **a contracts package** (`MindAttic.MessageBus.Contracts`) that defines every message;
- **a client package** (`MindAttic.MessageBus.Client`) that every app uses, so no app touches NATS directly;
- **an outbox package** (the outbox) so a database change and its message can never come apart;
- **a CLI** (`mbus`) to install, inspect and operate it.

It replaces today's ad hoc paths: AppBus over the Orchestrator daemon's named pipes, apps polling shared databases to
notice changes.

## 2. Why NATS (and not Redis + gRPC)

| Need | NATS + JetStream | Redis + gRPC |
|---|---|---|
| Runs natively on Windows as a service | Yes, one small binary | Redis is not supported on Windows (Docker, WSL or Memurai) |
| Fan-out events, durable queues, per-app read position, replay | Built in (streams, durable consumers) | Redis Streams covers part; acks, retries and dead letters are ours to write |
| Request/reply (commands) | Built in, with service discovery and stats | gRPC, a second system |
| Shared state with compare-and-set | Built in (Key-Value buckets with revisions) | Redis keys; CAS by hand |
| Auth | Per-app credentials, per-subject permissions, accounts as hard isolation | Redis ACLs plus our own gateway auth |
| Moving parts | One server per machine | Redis + a gateway we write and run |

gRPC's useful idea is kept: message payloads are **Protocol Buffers** with generated C# types. A gRPC endpoint can be
added later only for an outside system that can't use a NATS client.

## 3. Topology

- **One MessageBus server per machine.** Apps only ever connect to `localhost`. Nothing leaves the machine.
- **Machine-to-machine is not this repo's job.** Hub and leaf links, JetStream domains, device credentials and auth
  callout were dropped on 2026-12-15 (M.RLY-T180). Connectivity between machines is MindAttic.Helm's mesh and
  rendezvous (epic M.ORCH-T5153; `src/MindAttic.Helm.Rendezvous` and `docs/electron/mesh-transport.md` in the
  MindAttic.Helm repo). The bus may ride over Helm's mesh later; nothing here depends on it.

## 4. Subjects

Accounts give isolation between organisations, so subjects carry no org. The scheme is:

```
<app>.<noun>.<event>[.<key>]        events      prose.book.published.<slug>
<app>.cmd.<verb>                    commands    orch.cmd.open-ticket, tix.cmd.claim
term.<device>.<session>.<channel>   terminals   term.d7f3.s42.out | .in | .ctl
```

- Lowercase, dot-separated, `-` inside a token. No personal data or secrets in a subject (subjects show up in logs and
  monitoring).
- App tokens: `prose`, `kdp`, `orch`, `tix`, `launcher`, `messagebus` (MessageBus's own), more as apps join.
- Every subject an app may publish or subscribe to is listed in its permissions (section 7); an app can't publish
  outside its own `<app>.>` space except to command subjects it is allowed to call.

## 5. Four kinds of traffic

| Kind | Mechanism | Delivery | Examples |
|---|---|---|---|
| **Events**: "this happened" | JetStream streams, one per app (`PROSE` = `prose.>`, `TIX` = `tix.>`, ...). Each subscriber app has its own durable consumer | At least once, ordered per subject, replayable, kept for a retention window | `prose.book.published`, `tix.ticket.changed`, `orch.meter.reading` |
| **Commands**: "please do this" | Request/reply on core NATS, served as NATS services (discoverable, with stats) | At most once, with a timeout; the caller decides what a timeout means | `orch.cmd.open-ticket`, `orch.cmd.show-worker`, `tix.cmd.claim` |
| **State**: "what is true now" | JetStream Key-Value buckets; watchers see every change; updates can be conditional on the last revision | Latest value per key, history kept briefly | a per-app bucket such as `presence` (TTL) |
| **Byte streams**: terminal frames | Core NATS subjects, not stored; replay comes from TermHost's own ring by request | Live only | `term.<device>.<session>.out` |

## 6. The envelope

Every message carries NATS headers, so nothing has to open the payload to route, deduplicate or trace it:

| Header | Meaning |
|---|---|
| `Nats-Msg-Id` | Unique id (UUIDv7). JetStream drops a duplicate published within the stream's duplicate window |
| `MessageBus-Type` | Contract name, e.g. `prose.BookPublished` |
| `MessageBus-Version` | Contract major version (integer) |
| `MessageBus-Source` | Sending app and machine, e.g. `kdp@d7f3` |
| `MessageBus-Correlation` | Id that ties a chain of messages together (a request and everything it caused) |
| `MessageBus-Sent` | UTC timestamp, ISO 8601 |

The payload is the Protocol Buffers encoding of the contract. Contracts live in `MindAttic.MessageBus.Contracts` as `.proto`
files (package `mindattic.messagebus`, C# namespace `MindAttic.MessageBus.Contracts.Bus`) with generated C# types,
versioned with the package.

## 7. Security, from day one

- **Credentials everywhere, including on one machine.** NATS decentralized auth: an **operator** key (kept offline,
  backed up), an **account**, and one **user** per app. Each user has an NKey and a signed credential that lists
  exactly which subjects it may publish and subscribe to. `mbus install` bootstraps the operator, account and a
  `messagebus-admin` user; `mbus creds issue <app>` is planned for per-app users.
- **TLS on every listener**, loopback included: the server generates a local certificate authority at install.
- **Secrets stay in MindAttic.Vault** (DPAPI). Apps read their credential and the CA from the Vault roaming bucket
  `MessageBus` at start (`MessageBusVaultCredentials`).
- **The monitoring endpoint listens on localhost only.**

## 8. Delivery rules every app follows

1. **The database is the record; a message is the news.** MessageBus never replaces a table. KdpPublish still writes the
   ASIN to the Prose database; `prose.book.published` only announces it.
2. **At least once, so handlers are idempotent.** A consumer acks only after its handler succeeds, and skips a
   `Nats-Msg-Id` it has already processed (a small `messagebus_processed` table, kept longer than the stream's duplicate
   window). Exactly-once delivery is not a thing; nobody builds on it.
3. **Outbox for every event that follows a database write.** The app writes its change and an outbox row in one
   transaction; the outbox publishes the row with `Nats-Msg-Id` = the row's id and marks it sent. A crash
   between the two can no longer lose the event, and a retry can't double it.
4. **Commands time out loudly.** A command that gets no reply says so in plain words ("Tickets Desktop didn't answer").
   It never silently retries something that isn't safe to repeat.
5. **Poison messages go to a dead-letter stream** after a set number of failed deliveries, with the failure reason,
   and show up in monitoring.
6. **Nothing depends on MessageBus to keep working.** An app whose MessageBus connection is down keeps doing its own job; it
   only stops hearing about others.

## 9. Versioning

- Contracts change by adding fields (Protocol Buffers' rule). A breaking change is a new `MessageBus-Version`.
- Consumers skip a `MessageBus-Type` they don't know and a `MessageBus-Version` newer than they understand, and count it.
- The server version is pinned and upgraded deliberately.

## 10. Order of work

The epic is M.RLY-T2; approving it starts the work.

1. Foundation: run the server (M.RLY-T3), contracts (T4), client (T5), security (T6), outbox (T7).
2. First real users: AppBus between Orchestrator.Desktop and Tickets.Desktop (T8), then KdpPublish's
   `prose.book.published` (T9).

The cross-machine steps (leaf nodes, device credentials, the hub-and-spoke phases) are no longer part of this plan; see
section 3.

## 11. Non-goals

- Replacing any app's database, or git as the code integration point.
- Exactly-once delivery.
- Browser or phone clients at first (NATS speaks WebSocket, so this stays possible).
- Cross-machine messaging (Helm's mesh).
- Running anyone's code: MessageBus carries messages; the apps decide what to do with them.
