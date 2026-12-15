# MindAttic.MessageBus

The message exchange for MindAttic apps on one machine. (Renamed from MindAttic.Relay, M.RLY-T180.)

MessageBus runs a NATS server with JetStream in the background on the machine. Apps send and receive messages
through one client library and one set of shared message definitions, instead of named pipes, shared-database
polling or one-off sockets: pub/sub, request/reply, durable events and an outbox.

Scope is one machine. Machine-to-machine connectivity belongs to MindAttic.Helm's mesh and rendezvous (M.ORCH-T5153);
the bus may ride over Helm's mesh later.

**Status:** design accepted. Built so far: the solution, the `mbus install` command, the contracts package and the
client library. Read [docs/design/messagebus.md](design/messagebus.md) for the architecture, and
`docs/USER_STORIES.md` (generated from the ticket database, code `M.RLY`) for the work queue.

## Scope

[docs/SPEC.md](SPEC.md) is the complete product: every epic, feature and story, from the single-machine bus (MS-8)
to durable producers and the outbox (MS-113, the finished product), each with its ticket.
[docs/RELEASE.md](RELEASE.md) is the current finish line, MS-8 "MessageBus 1.0 single-machine bus".

Cross-machine plans (MessageBus 2.0 across machines, MessageBus 3.0 hub-and-spoke Orchestrator) were dropped from this
repo on 2026-12-15 (M.RLY-T180).

## Pieces

| Package / tool | What it is |
|---|---|
| MessageBus server | NATS + JetStream, installed and run as the Windows service `MindAttic.MessageBus` |
| `MindAttic.MessageBus.Contracts` | Protocol Buffers definitions of every message, with generated C# types |
| `MindAttic.MessageBus.Client` | The one client every app uses: publish, subscribe, request/reply (`AddMindAtticMessageBus()`) |
| Outbox (MS-113, not built) | Saves a database change and its message together, then sends the message |
| `mbus` CLI | `mbus install` today; status, credentials, tail a subject, dead letters are planned |

## First users

1. Orchestrator.Desktop and Tickets.Desktop (today's AppBus over named pipes).
2. KdpPublish announcing a published book and its ASIN (MS-113).
