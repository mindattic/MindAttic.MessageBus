---
layer: spec
status: living
---
# MindAttic.MessageBus — Product specification

> The complete product, written down before it is built (owner, 2026-11-30, MAT-T360). Every epic, feature and
> story the finished product will have is listed here, built or not. The ticket tree mirrors this file one to one:
> every ID below is a ticket. Nothing gets built unless it is here, and anything taken out of here is closed wont-do
> in the tree. `docs/RELEASE.md` says which part of this the current milestone delivers. The architecture behind every
> line is `docs/design/messagebus.md` (accepted 2026-10-27).

## 1. Product definition
**In the ecosystem** (`docs/ECOSYSTEM.md` at the workspace root): Platform: owns **app-to-app messages on one machine** (one local bus).

MessageBus is the one way MindAttic apps send each other messages on one machine: a NATS + JetStream server, one
Protocol Buffers contracts package, one client library, an outbox and the `mbus` CLI. It replaces named-pipe AppBus,
shared-database polling and hand-built sockets. Finished (MS-113), it gives pub/sub, request/reply, durable events and
a transactional outbox between apps on one machine. Machine-to-machine connectivity belongs to MindAttic.Helm's mesh
and rendezvous; the bus may ride over Helm's mesh later.

## 2. Scope boundary
### 2.1 In the product
- MessageBus server: pinned nats-server + JetStream as the Windows service `MindAttic.MessageBus`, loopback TLS,
  credentials from day one.
- `mbus` CLI: install, status, uninstall, credentials, diagnostics.
- `MindAttic.MessageBus.Contracts`: `.proto` contracts, envelope headers, subject builders.
- `MindAttic.MessageBus.Client`: publish/subscribe with durable consumers, request/reply services, key-value state.
- Outbox: a database change and its event saved together.
- Consumers: Orchestrator.Desktop and Tickets.Desktop (AppBus), KdpPublish and Prose (published books).

### 2.2 Never in the product
- **Replacing an app's database or git.** The database is the record; a message is the news (RLY-LAW-2).
- **Exactly-once delivery.** Delivery is at least once and handlers are idempotent.
- **Running anyone's code.** MessageBus carries messages; apps decide what to do with them.
- **Redis + gRPC as the bus.** Rejected in design §2; a gRPC endpoint is added only for an outside system that can't
  use a NATS client.
- **Cross-machine messaging.** Hub and leaf links, device credentials and hub-and-spoke Orchestrator are handled by Helm's mesh
  (M.ORCH-T5153), not this repo (M.RLY-T180).
- **Browser or phone clients.** No consumer needs one; NATS WebSocket keeps the door open if that changes.
- **Open-ended bug hunts as tickets** (old M.RLY-T78). A real bug gets its own fix ticket.

## 3. Users and roles
- **The owner** installs and operates MessageBus, issues credentials and signs off releases.
- **An app author** (any MindAttic repo) publishes events and serves commands through the client, never NATS itself.
- **Consuming apps**: Orchestrator.Desktop, Tickets.Desktop, KdpPublish, Prose Hub/Writer, the Orchestrator daemon.

## 4. Requirements
Status is **built** (closed ticket, with evidence) or **MS-n**: the milestone in §7 that delivers it. Every unbuilt
story is approved and prioritised in build order; the planner splits a story into tasks when the queue reaches it.
In MS-8 the leaves are already `level:task` tickets.

### E0. Architecture design — M.RLY-T96 — built
#### F0.1 Accepted design — M.RLY-T97 — built
- **S0.1.1 MessageBus design** — M.RLY-T1 — built
  As the owner, I have one accepted architecture for cross-app messaging, so every later piece builds on one plan.
  Acceptance: Given `docs/design/messagebus.md`, then it covers server, subjects, envelope, security, delivery rules,
  versioning and the outbox.
  Evidence: ba9744e, 3891ecd (M.RLY-T31).

### E1. A local message bus runs — M.RLY-T80 — MS-8
A pinned, credentialed, loopback NATS + JetStream service installed and operated by the `mbus` CLI.

#### F1.1 Install and run server — M.RLY-T83 — MS-8
- **S1.1.1 Solution scaffold** — M.RLY-T91 — MS-8
  As the owner, `MindAttic.MessageBus.slnx` holds the `mbus` CLI (net10.0, Spectre.Console.Cli), an NUnit test project and
  `run.ps1` that deploys to `<Release folder>\MindAttic.MessageBus`. Acceptance: Given a clean clone, when I build, then
  `mbus --help` runs.
- **S1.1.2 Pinned server download** — M.RLY-T39 — MS-8
  As the owner, `mbus install` downloads the pinned nats-server, verifies its SHA-256 and installs an auto-start
  Windows service. Acceptance: Given a tampered download, then install refuses it.
- **S1.1.3 Server config and TLS** — M.RLY-T40 — MS-8
  As the owner, install generates a loopback-only, TLS config with the JetStream store under
  `%ProgramData%\MindAttic\MessageBus`, a local CA and bootstrap credentials; re-running is safe.
- **S1.1.4 Status and uninstall** — M.RLY-T41 — MS-8
  As the owner, `mbus status` shows running, version, JetStream usage and connections; `mbus uninstall` keeps data
  unless `--purge`. Acceptance: unauthenticated and non-TLS connections are refused.

#### F1.2 Per-app credentials — M.RLY-T84 — MS-8
- **S1.2.1 creds issue and list** — M.RLY-T69 — MS-8
  As the owner, `mbus creds issue <app>` writes a per-app credential with its subject permissions (orch, tix, prose,
  kdp, messagebus-admin) into MindAttic.Vault and `mbus creds list` shows them. Acceptance: an app can't publish outside
  its permissions.

#### F1.3 Diagnostics CLI — M.RLY-T85 — MS-8
- **S1.3.1 MessageBus CLI monitoring** — M.RLY-T47 — MS-8
  As the owner, `mbus tail <subject>`, `mbus streams` (sizes, consumer lag) and `mbus dead-letters [--replay]` read
  the localhost monitoring endpoint.

### E2. Apps exchange typed messages — M.RLY-T81 — MS-8
#### F2.1 Contracts package — M.RLY-T86 — MS-8
- **S2.1.1 Envelope and headers** — M.RLY-T51 — MS-8
  As an app author, `MessageBusHeaders` and `MessageBusEnvelope` read and write the six envelope headers, and a consumer skips an
  unknown type or newer version and counts it. Packaged to the workspace NuGet feed.
- **S2.1.2 Proto definitions** — M.RLY-T49 — MS-8
  As an app author, per-app `.proto` files (orch, tix, messagebus) generate C# types for ticket changed, open-ticket and
  show-worker. Acceptance: round-trip tests pass.
- **S2.1.3 Subjects class** — M.RLY-T50 — MS-8
  As an app author, subject builders and validators enforce `<app>.<noun>.<event>[.<key>]`, `<app>.cmd.<verb>` and
  `term.<device>.<session>.<channel>`, rejecting bad tokens and email-like values.

#### F2.2 Client library — M.RLY-T87 — MS-8
- **S2.2.1 Client connection and DI** — M.RLY-T42 — MS-8
  As an app author, `AddMindAtticMessageBus(appName)` connects with the app's Vault credential, reconnects with backoff and
  never blocks the app when MessageBus is down.
- **S2.2.2 Publish and subscribe** — M.RLY-T67 — MS-8
  As an app author, `PublishAsync` sends with envelope headers and `SubscribeAsync` uses a durable consumer that acks
  after the handler, redelivers a bounded number of times, then dead-letters; a `messagebus_processed` helper makes
  handlers idempotent.
- **S2.2.3 Request and serve** — M.RLY-T68 — MS-8
  As an app author, `RequestAsync` times out with a plain-words failure and `ServeAsync` registers a NATS service with
  stats. Acceptance: works again after a server restart.

### E3. Orchestrator and Tickets talk over MessageBus — M.RLY-T82 — MS-8
#### F3.1 Orchestrator side — M.RLY-T88 — MS-8
- **S3.1.1 Orchestrator on MessageBus** — M.RLY-T44 — MS-8
  As the owner, Orchestrator publishes `tix.ticket.changed.<id>` and serves `orch.cmd.show-worker` over MessageBus, with the
  named-pipe AppBus kept as a fallback behind a setting.

#### F3.2 Tickets.Desktop side — M.RLY-T89 — MS-8
- **S3.2.1 Tickets Desktop on MessageBus** — M.RLY-T45 — MS-8
  As the owner, Tickets.Desktop hears ticket changes, serves `tix.cmd.open-ticket` and sends `orch.cmd.show-worker`
  over MessageBus, with the pipe fallback.

#### F3.3 MessageBus standard and docs (polish and release 1.0) — M.RLY-T90 — MS-8
- **S3.3.1 Standard and tests** — M.RLY-T71 — MS-8
  As an app author, the standard "new cross-app messages go through MessageBus" is documented, with tests on both sides
  against a throwaway server.
- **S3.3.2 Ship MessageBus 1.0** — M.RLY-T92 — MS-8
  As the owner, Contracts and Client 1.0.0 are on the workspace feed, `mbus.exe` is deployed and installed on the main
  PC, and docs/BIBLE verified state is current. Acceptance: MS-8's sign-off check.

### E4. Producers never lose messages — M.RLY-T98 — MS-113
#### F4.1 Outbox package — M.RLY-T99 — MS-113
- **S4.1.1 Transactional outbox** — M.RLY-T100 — MS-113
  As an app author, a database change and its event are saved in one EF Core transaction and a dispatcher publishes it
  with `Nats-Msg-Id` = the row id, so a crash can neither lose nor double it.
#### F4.2 KdpPublish announces books — M.RLY-T101 — MS-113
- **S4.2.1 Book published event** — M.RLY-T102 — MS-113
  As KdpPublish, I announce `prose.book.published` (slug, ASIN, Amazon URL, KDP title id) through the outbox in the
  transaction that writes the ASIN.
- **S4.2.2 Prose refreshes on publish** — M.RLY-T103 — MS-113
  As the owner, Prose Hub and Writer show a new book's ASIN and link as soon as the event arrives.
#### F4.3 Key-value state — M.RLY-T104 — MS-113
- **S4.3.1 Key-value buckets** — M.RLY-T105 — MS-113
  As an app author, I get, put, delete and watch KV keys with revision-conditional updates.
#### F4.4 Orchestrator MessageBus page — M.RLY-T106 — MS-113
- **S4.4.1 MessageBus health page** — M.RLY-T107 — MS-113
  As the owner, Orchestrator.Desktop shows server, streams, consumer lag, dead letters and a plain-words health line.
#### F4.5 Polish and release 1.1 — M.RLY-T108 — MS-113
- **S4.5.1 Ship MessageBus 1.1** — M.RLY-T109 — MS-113
  As the owner, Contracts, Client and Outbox 1.1.0 are published, `mbus.exe` redeployed, docs current, and I sign
  off a book publish reaching Prose over MessageBus.

### Moved out (2026-12-15, M.RLY-T180)
Former epics E5-E10 are no longer in this product: E5 machines link through a hub (M.RLY-T110), E6 device identity and
security (M.RLY-T118), E7 one Orchestrator spans machines (M.RLY-T129), E8 org presence and terminals (M.RLY-T140),
E9 tickets and policy across machines (M.RLY-T149), E10 the hub is operable (M.RLY-T163), with their features and
stories, and milestones MS-114 and MS-115. Machine-to-machine connectivity now belongs to MindAttic.Helm's mesh and
rendezvous: epic M.ORCH-T5153, `src/MindAttic.Helm.Rendezvous` and `docs/electron/mesh-transport.md` in the
MindAttic.Helm repo. The bus may ride over Helm's mesh later.

## 5. Non-functional requirements
- **Platform:** Windows 11, .NET 10; nats-server pinned by version and SHA-256 (RLY-LAW-9).
- **Security:** TLS on every listener, loopback included; credentials required from the first connection; secrets in
  MindAttic.Vault, never on disk in the repo; monitoring endpoint on localhost only; compression off on terminal links.
- **Delivery:** events at least once, ordered per subject, replayable; handlers idempotent; commands time out loudly;
  poison messages dead-lettered (design §8).
- **Resilience:** nothing depends on MessageBus to keep working; the named-pipe AppBus stays as a fallback.
- **Versioning:** contracts change by adding fields; a breaking change is a new `MessageBus-Version`.
- **Tests:** NUnit; integration tests run against a throwaway nats-server, never the installed service.

## 6. Interfaces and dependencies
**Platform repos used, by concern:** credentials (per-app MessageBus credentials are stored in the Vault roaming bucket "MessageBus"): MindAttic.Vault; its consumers: MindAttic.Orchestrator, MindAttic.Tickets, KdpPublish; logging: MindAttic.Log.

- **Uses:** NATS.Net, Grpc.Tools / Google.Protobuf, Spectre.Console.Cli, MindAttic.Vault (credentials).
- **Used by:** MindAttic.Orchestrator (daemon and Desktop), MindAttic.Tickets (Desktop and CLI), KdpPublish, Prose.
  The live named-pipe bus it replaces: `MindAttic.Orchestrator.Core/Status/AppBus.cs`, `AppBusHub.cs` and
  `MindAttic.Tickets.Desktop/Bus/AppBus.cs`, `AppBusClient.cs`.
- **Contract:** subjects (design §4), envelope headers (§6), delivery rules (§8), versioning (§9).

## 7. Release sequence
1. **MS-8 — MessageBus 1.0 single-machine bus** (active, `docs/RELEASE.md`): E1, E2, E3. Ends with F3.3.
2. **MS-113 — MessageBus 1.1 durable producers**: E4. Ends with F4.5. The finished product.

Queue priorities descend across the whole sequence: E1 1000, E2 900, E3 800, E4 700; each feature takes its epic's band plus 90, 80 ...

## 8. Change log
| Date | Change to scope | Ticket |
|---|---|---|
| 2026-11-30 | Specification written from README, BIBLE, design, code and the ticket history. The multi-machine and hub-and-spoke work the reset deferred (old M.RLY-T7..T30, T43, T46, T48, T52..T76) is now planned as MS-113..MS-115 under new story tickets that cite the old IDs. The hub-and-spoke stories change Orchestrator and Tickets code; they live here because design §10 moved that plan into Relay. | MAT-T372 |
| 2026-11-30 | MAT-T462 single-source pass: 8 renamed (epics as outcomes); 3 requires added chaining the milestones (MS-113 waits on MS-8 T90, MS-114 on MS-113 polish T108, MS-115 on MS-114 polish T127). Note: features F3.1/F3.2 and F4.2 change Orchestrator, Tickets.Desktop and KdpPublish code; by the one-owner law those adoptions belong to the consumer repos and should move there when worked | MAT-T464 |
| 2026-12-15 | Renamed MindAttic.Relay to MindAttic.MessageBus and cut scope to one machine: epics E5-E10 (M.RLY-T110, T118, T129, T140, T149, T163 and children) and milestones MS-114/MS-115 dropped; cross-machine work moved to Helm's mesh (M.ORCH-T5153). MS-113 is now the finished product. | M.RLY-T180 |
