# Iteration 3236 · Iron Sockets

Date 2027-01-01

## Implementation
The Magnet Reel kit includes portable Iron Sockets. A socket guides nearby portable pucks toward its dock when a reel is placed beside it. Water releases a docked puck for reuse. The powered indicator and rotating contacts show the result. Socket removal clears its puck associations.

## Verification
An isolated Unity Play Mode circuit passed locked-state checks, docking, water release, redocking, saved puck position and powered socket reconstruction. The probe stages kit objects and invokes the water handler directly. It does not establish a physical water ray or human feel.

WebGL built with zero errors and two warnings. Browser input gathered Coil and Iron and measured the pair, but failed to acquire assembly focus consistently. Socket placement and Continue remain unverified in the browser. The route is in tools/playtests/rainbow-portable-socket-reload.cjs.

Scores unchanged at 579/12 = 48.25, with Game Length 10/100.
