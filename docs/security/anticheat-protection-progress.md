# Anti-cheat protection coverage and completion tracker

Branch: `security/evidence-dossier-trust-model` (PR #11)
Scope: anti-cheat only. Authentication, Firebase, account identity, inventory, and database schema are out of scope.

## What “100%” means

This document provides **100% coverage of the planned protection-barrier inventory**: every protection area, its current state, and its acceptance criteria is listed. It does **not** claim that implementation or production readiness is 100%. A barrier becomes complete only when its code, negative/false-positive tests, integration checks, and operational review pass.

## Protection barrier register

| ID | Protection barrier | Current state | Acceptance criteria |
|---|---|---|---|
| B01 | Server-authoritative position and movement | Partial: v7 control-input path and shared server motor exist; horizontal speed invariant is connected | Client cannot set authoritative position/velocity; test walk, sprint/boost if present, knockback, jump, ramps, stairs, ladders, climb volumes, respawn, and packet loss |
| B02 | Vertical movement / flight / jump validation | Partial: physics simulation is authoritative; room-level jump/step regression added | Cover legal jumps, elevated map geometry, climb zones, falling, knockback, collision recovery, and impossible state transitions without client-speed heuristics |
| B03 | Server-authoritative hit registration | Partial: server raycast, hitboxes, rewind history and occlusion evidence exist | Verify all weapon classes, body zones, rotated/non-uniform hitboxes, rewind limits, spawn protection, and map collision parity |
| B04 | Wall / obstruction abuse | Advisory only: repeated occluded-shot evidence is recorded but does not reduce trust | Correlate with independently verified visibility/knowledge evidence; blind fire and legitimate map knowledge must not cause penalties |
| B05 | Aim / Silent Aim | Not implemented as a strong detector | Use only server-verifiable trajectory/target/visibility evidence; never infer cheating from raw turn speed or sensitivity; high-sensitivity flicks must pass |
| B06 | Input protocol integrity | Improved: strict v7 packet size, bounded queue/rate, finite-value checks, stale-sequence rejection, and a 4096-frame forward-jump guard; a rejected jump does not advance the session sequence | Test malformed, duplicate, stale, reordered, burst, truncated, non-finite, out-of-range and sequence-jump frames; malformed input is diagnostic, not strong proof |
| B07 | Network abuse / rate limits | Improved: packet ceiling, per-tick queue limits, valid-activity accounting, and aggregated malformed/unknown packet evidence exist | Test packet floods, jitter, loss, reordering, reconnects, malformed payloads, and server load; distinguish abuse from ordinary poor connectivity |
| B08 | Device / Root / Emulator / runtime integrity | Advisory only: client heuristics exist | Add platform-supported attestation only if owner supplies supported integration; never permanently penalize on root/emulator heuristics alone |
| B09 | Client integrity / tamper telemetry | Advisory only: ACTk/client events are untrusted; diagnostic payloads are capped at 1024 encoded bytes and trailing data is rejected | Validate schema, size, rate and freshness; treat as investigation signals only because clients can be modified or spoofed |
| B10 | Evidence dossier | Improved: bounded 64-entry session ring, bounded dedup index, monotonic event ids, detector version and match context | Add deterministic event IDs, detector version, match/tick context, provenance, expiry and export/owner review; preserve memory bounds |
| B11 | Trust score / evidence aggregation | Partial: movement and repeated server-protocol anomalies can emit strong live evidence; client/device and ordinary rejected-input telemetry remain advisory | Calibrate penalties against test fixtures; ensure duplicate signals do not stack; test reset, ordering, cap, and independent-category requirements |
| B12 | Permanent-action decision boundary | Eligibility logic is reachable through movement plus repeated protocol-anomaly evidence; durable account persistence and enforcement remain owner-managed and unimplemented in this scope | Owner-approved durable account storage, audit trail, appeal/review path and enforcement integration required before any permanent action |
| B13 | False-positive protection | Partial: network noise and client telemetry are non-penalizing; jump/step regression added | Add clean-player fixtures for sensitivity, high ping, jitter, packet loss, unusual but legal movement, blind fire, developer devices and custom ROMs |
| B14 | Integration / regression testing | Partial: server CI and regression suite exist | CI must pass on latest branch head; add detector-to-dossier-to-trust end-to-end tests and negative cases for every strong signal |
| B15 | Android / Unity / real-match validation | Not run / external validation required | Build in the project's actual Unity version; test clean physical devices, developer devices, emulators, scene transitions, pause/resume and real multiplayer matches |
| B16 | Monitoring / incident review | Not implemented as an operational workflow | Provide bounded structured logs, detector counters, reason codes, privacy limits, alert thresholds and owner review procedure |

## Current verified checkpoint

- Server security workflow for commit `e995cbaff0cff8ecbd357a062e7742adec03ee61`: build succeeded and server regression suite succeeded.
- Workflow run `48344473723` completed successfully for commit `bf8fc0b9d407be83603d439bccaac69853643eb3`; this predates the later packet-validation and regression-test changes, so the current branch head still requires a fresh CI run.
- The added room-level vertical movement test is present in `server.tests/MovementTests.cs`.
- A second room-level regression now exercises full-scale diagonal input and a continuously held jump through the real input-queue and server-motor path; it asserts bounded horizontal speed, finite vertical state, no repeated jump launch, and unchanged trust.
- Network idle activity is now refreshed only by recognized packets with complete payloads; fixed-size packet lengths are checked before dispatch, and a regression sends unknown and truncated input packets to verify they cannot keep an idle player connected.
- Evidence profile currently starts at 100 trust, retains up to 64 evidence records per session, caps duplicate keys at 256, and stamps retained events with a monotonic id, detector version and match id where available.
- Client diagnostic packets are capped at 1024 encoded bytes and must contain exactly one complete string; oversized or trailing-data diagnostics are ignored.
- Five unknown packet ids or malformed fixed-size payloads within ten seconds produce one server protocol evidence event; a ten-second cooldown prevents packet-by-packet trust penalties. One isolated malformed packet does not reduce trust.
- Permanent-action eligibility currently requires trust 0, at least five strong server-side signals, and at least two independent signal categories. The live strong categories in this scope are server movement and aggregated repeated protocol anomalies. The profile does not persist accounts or apply bans.
- The profile and dossier are session-local. No cross-session persistence is claimed.
- PR #11 remains open; this branch has not been merged into `main`.

## Work order

1. Close B01-B03 using server-authoritative physics and collision tests.
2. Build B05 only from defensible server evidence; keep sensitivity-independent and avoid turn-speed thresholds.
3. Continue B06-B07 with adversarial protocol/network tests; B06 now rejects implausible sequence jumps without advancing the accepted sequence.
4. Improve B10-B11 with deterministic evidence provenance and end-to-end tests.
5. Keep B04, B08 and B09 advisory until independently corroborated.
6. Define B12 with the repository owner; do not implement database or account enforcement without their approval.
7. Complete B13-B16 with CI, Unity builds, physical-device tests, real matches and operational review.

## Progress reporting rules

- **Coverage inventory:** 100% — all identified barrier categories and acceptance criteria are registered here.
- **Implementation:** report only from code that exists on the branch.
- **Automated validation:** report only from completed CI runs for the exact commit.
- **Device / match validation:** remain “not tested” until actual test evidence is recorded.
- Never translate checklist coverage into a claim of 100% anti-cheat effectiveness or production readiness.
