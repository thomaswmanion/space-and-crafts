# Iteration 3082 — Reachable relay

Project-local date 2026-12-31. Overall 546/12 = 45.50 (46 rounded). Game length 10/100.

## Implementation

In Arrival, the exposed relay moves beyond the solid chassis and displays a cyan link to its chest anchor. It follows the animated parent and retracts when closed. Existing hit timing and descending-stomp requirements remain in place.

## Verification

- Release WebGL built with zero errors or warnings.
- A browser keyboard route landed three hits, rescued the King and unlocked the hub in 265 seconds with no reported JavaScript errors. This is automated timing, not first-playthrough duration. [Route](Iteration3082-StoryRoute.json) · [Relay](Iteration3082-Relay.png) · [Rescue](Iteration3082-Rescue.png).
- The first isolated Rattle-to-hub run stopped at the phase-three attack-pattern gate. A retest reached rescue and reload, then failed because no playable route destination existed. Outbound travel and return remain unverified.
- The test-only probe now reports sampled impact counts on pattern failure. The browser result does not establish human control feel or visual quality.

## Remaining

Review relay presentation and combat feel in player-led play. Complete Rainbow acceptance and eventually verify outbound and return travel to playable destinations. Nine kingdoms remain unfinished.
