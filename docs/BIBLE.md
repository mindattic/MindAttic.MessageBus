---
layer: bible
status: living
---
# MindAttic.MessageBus — Project Bible

> Single source of truth for what MessageBus IS, is NOT, and the rules that keep it coherent.
> README says how to build and run it; this says how to think about it. The finish line lives in
> `docs/RELEASE.md`. The full architecture is `docs/design/messagebus.md`.

## 1. The one sentence {#RLY-§1}
MessageBus is the one way MindAttic apps send each other messages: a local NATS + JetStream server, one contracts
package and one client library.

## 2. The product promise {#RLY-§2}
- An app publishes an event or calls a command through `MindAttic.MessageBus.Client` and never touches NATS directly.
- Every message is a versioned Protocol Buffers contract with the same envelope headers, so routing, de-duplication
  and tracing never need to open the payload.
- MessageBus is secure on one machine too: loopback only, TLS, credentials required from the first connection.
- Nothing depends on MessageBus to keep working: an app whose MessageBus link is down keeps doing its own job.

## 3. What it is NOT {#RLY-§3}
- Not a database. The database is the record; a message is the news.
- Not exactly-once delivery. Delivery is at least once; handlers are idempotent.
- Not a multi-machine network. Machine-to-machine connectivity belongs to MindAttic.Helm's mesh and rendezvous
  (M.ORCH-T5153); the bus may ride over Helm's mesh later (M.RLY-T180, 2026-12-15).
- Not a code runner: MessageBus carries messages; apps decide what to do with them.

## 4. Architecture canon {#RLY-§4}
- Apps (Orchestrator.Desktop, Tickets.Desktop, ...) use `MindAttic.MessageBus.Client` and connect to `localhost` over
  TLS with a per-app credential from MindAttic.Vault.
- One MessageBus server per machine: nats-server + JetStream as the Windows service `MindAttic.MessageBus`, store under
  `%ProgramData%\MindAttic\MessageBus`.
- The `mbus` CLI installs and operates it (`mbus install` today; status, creds, tail, streams, dead-letters planned).

### 4.1 Projects
| Project | Role |
|---|---|
| `MindAttic.MessageBus.Cli` (`mbus`) | `mbus install` builds the pinned nats-server service today; status, credentials, diagnostics are planned |
| `MindAttic.MessageBus.Contracts` | `.proto` contracts with generated C# types, envelope header names, subject builders |
| `MindAttic.MessageBus.Client` | Publish/subscribe (durable consumers, ack after handler), request/reply, DI via `AddMindAtticMessageBus()` |

### 4.2 Domain model (the nouns)
- **Subject**: `<app>.<noun>.<event>[.<key>]` for events, `<app>.cmd.<verb>` for commands. Lowercase, dot-separated,
  no personal data or secrets. App tokens: `orch`, `tix`, `messagebus` (more as apps join).
- **Stream**: one JetStream stream per app (`TIX` = `tix.>`); each subscribing app has its own durable consumer.
- **Envelope**: headers `Nats-Msg-Id` (UUIDv7), `MessageBus-Type`, `MessageBus-Version`, `MessageBus-Source`, `MessageBus-Correlation`,
  `MessageBus-Sent`.
- **Credential**: one NATS user per app per machine, with the subjects it may publish and subscribe to.

### 4.3 Key operations (the verbs)
- **Event**: "this happened", JetStream, at least once, replayable (`tix.ticket.changed.<id>`).
- **Command**: "please do this", core NATS request/reply with a timeout (`orch.cmd.show-worker`, `tix.cmd.open-ticket`).

## 5. The Laws {#RLY-§5}
Inherits `MindAttic.HouseRules.md` by reference.
1. **Apps only talk to their own machine's server, through the client library.** {#RLY-LAW-1}
2. **The database is the record; a message is the news.** MessageBus never replaces a table. {#RLY-LAW-2}
3. **Handlers are idempotent.** Ack only after the handler succeeds; skip an already-processed `Nats-Msg-Id`. {#RLY-LAW-3}
4. **Commands time out loudly** in plain words ("Tickets Desktop didn't answer") and never silently retry an unsafe
   command. {#RLY-LAW-4}
5. **Poison messages go to a dead-letter stream** after a set number of failed deliveries, with the reason. {#RLY-LAW-5}
6. **Contracts change by adding fields.** A breaking change is a new `MessageBus-Version`; consumers skip types and
   versions they don't know, and count them. {#RLY-LAW-6}
7. **Credentials and TLS from day one, loopback included; secrets live in MindAttic.Vault.** {#RLY-LAW-7}
8. **Nothing depends on MessageBus to keep working.** The named-pipe AppBus stays as a fallback. {#RLY-LAW-8}
9. **The nats-server version is pinned** in the repo, verified by SHA-256, and upgraded deliberately. {#RLY-LAW-9}

## 6. Verified state {#RLY-§6}
Partly built: `MindAttic.MessageBus.slnx` with the `mbus install` command, the Contracts and Client projects and an
NUnit test project; Vault bucket `MessageBus`, service `MindAttic.MessageBus`, dead-letter stream `MESSAGEBUS_DEAD`.
Not built yet: the other `mbus` commands, the outbox, the Orchestrator and Tickets adoption. Design accepted
2026-10-27 (commit ba9744e). The bus it replaces is live today in
`MindAttic.Orchestrator` (`Core/Status/AppBus.cs`, `AppBusHub.cs`) and `MindAttic.Tickets`
(`Desktop/Bus/AppBus.cs`, `AppBusClient.cs`).

## 7. Active frontier {#RLY-§7}
`docs/RELEASE.md`: milestone MS-8, "MessageBus 1.0: Orchestrator and Tickets talk over a local MessageBus", epics
M.RLY-T80 (server and CLI), M.RLY-T81 (contracts and client), M.RLY-T82 (AppBus on MessageBus).

## 8. Quality bar {#RLY-§8}
A feature is done when it builds clean, has NUnit tests (integration tests run against a throwaway nats-server, never
the installed service), follows the Laws above, and its README/BIBLE lines match the code.

## 9. Glossary {#RLY-§9}
- **NATS**: the message server. **JetStream**: its persistence layer (streams, durable consumers).
- **Durable consumer**: a named read position in a stream that survives restarts.
- **AppBus**: today's named-pipe bus between Orchestrator.Desktop and Tickets.Desktop.
- **Helm mesh**: MindAttic.Helm's machine-to-machine transport; out of scope here, the bus may ride over it later.
