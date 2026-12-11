# VlalStrike anti-cheat review

Review scope: server networking, input queue, authoritative movement and combat, account/weapon state paths visible in the repository.

## Changes in this hardening branch

- Diagnostic packets are ignored before authentication and limited to one log entry per second per session.
- Per-peer traffic above 500 packets/second is disconnected instead of silently ignored while refreshing the idle timer.
- Input frames reject non-finite movement/angles and undefined button bits.
- Accepted yaw values are normalized to the range [0, 360).
- Regression coverage was updated for invalid button flags.
- Added a .NET 8 GitHub Actions workflow to build the server and run the existing server regression suite.

## Existing server-side protections confirmed

- Player movement is simulated server-side from input controls; legacy client position packets are ignored for the current protocol.
- Input queues enforce sequence ordering, queue capacity and a per-server-tick acceptance ceiling.
- Movement uses shared simulation and server collision geometry.
- Damage, fire interval, ammo, reload timing, weapon class and hit resolution are handled server-side.
- Lag compensation has a hard maximum rewind window.
- Server regression tests cover movement, input queue limits, legacy packet handling, ammo/reload, hit registration and geometry parity.

## Release blockers requiring product configuration or data migration

1. **Authentication is not Firebase ID token verification.** The current hello path accepts any 64-character hexadecimal string and hashes it into an account lookup/creation key. This is not proof of Firebase identity. Replace it with server-side Firebase ID token verification using the real Firebase project ID and expected issuer/audience.
2. **Weapon ownership is not enforced by the selection path.** The server checks that a weapon ID exists and belongs to the requested slot class, but it does not verify that the account owns that weapon.
3. **Skin ownership/catalog validation is missing from the selection path.** The supplied skin ID is range-clamped but is not checked against an authoritative owned-skin record.
4. **Weapon upgrade ownership/level is not connected to combat stats.** The generated server table contains upgrade tiers, but the live player state/selection path does not bind an account-owned upgrade level to the selected weapon's combat row.
5. **Account inventory migration is not complete.** The database has inventory primitives, but the client account model shown in the repository stores weapon purchase/upgrade/skin state locally. A server-authoritative rollout needs a trusted migration/entitlement source; do not blindly deny existing players before their ownership is imported.

## Validation status

- A GitHub Actions workflow was added to build the .NET 8 server and execute the existing regression suite.
- A workflow run completed successfully for the initial input-validation and CI changes.
- A subsequent run was started for the packet-flood disconnect change; verify its final result before release.
- This is a source review and automated regression run, not a penetration test or a guarantee that every cheat is prevented.

## Required before production handover

- Configure and test Firebase ID token verification.
- Define/import authoritative weapon, upgrade and skin ownership.
- Add integration tests for rejected unauthenticated/forged tokens and unowned inventory selections.
- Run a release build and a real-device multiplayer smoke test against the deployed server.
